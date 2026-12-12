using Microsoft.EntityFrameworkCore;
using StoreFront.API.Common;
using StoreFront.API.Data;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;
using StoreFront.API.Models;

namespace StoreFront.API.Services;

public class OrderService : IOrderService
{
    private readonly AppDbContext _dbContext;

    public OrderService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceResult<OrderReadDto>> CheckoutAsync(
        Guid userId,
        CheckoutRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var cart = await _dbContext.Carts
            .Include(c => c.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (cart is null || cart.Items.Count == 0)
        {
            return ServiceResult<OrderReadDto>.Failure(
                "Cannot checkout with an empty cart.",
                StatusCodes.Status400BadRequest);
        }

        var customerEmail = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerEmail is null)
        {
            return ServiceResult<OrderReadDto>.Failure("User account not found.", StatusCodes.Status404NotFound);
        }

        // Lock product rows in a consistent order to avoid deadlocks across concurrent checkouts
        var orderedItems = cart.Items
            .OrderBy(i => i.ProductId)
            .ToList();

        var now = DateTime.UtcNow;

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var orderItems = new List<OrderItem>(orderedItems.Count);

        foreach (var cartItem in orderedItems)
        {
            if (cartItem.Product is null || !cartItem.Product.IsActive)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ServiceResult<OrderReadDto>.Failure(
                    $"Product '{cartItem.Product?.Name ?? cartItem.ProductId.ToString()}' is no longer available.",
                    StatusCodes.Status409Conflict);
            }

            // Atomic stock check-and-decrement prevents overselling under concurrent requests
            var updatedRows = await _dbContext.Products
                .Where(p =>
                    p.ProductId == cartItem.ProductId &&
                    p.IsActive &&
                    p.StockQuantity >= cartItem.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.StockQuantity, p => p.StockQuantity - cartItem.Quantity)
                    .SetProperty(p => p.UpdatedAt, now),
                    cancellationToken);

            if (updatedRows == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ServiceResult<OrderReadDto>.Failure(
                    $"Insufficient stock for '{cartItem.Product.Name}'.",
                    StatusCodes.Status409Conflict);
            }

            var unitPrice = cartItem.Product.Price;
            orderItems.Add(new OrderItem
            {
                ProductId = cartItem.ProductId,
                ProductName = cartItem.Product.Name,
                ProductSku = cartItem.Product.Sku,
                UnitPrice = unitPrice,
                Quantity = cartItem.Quantity,
                LineTotal = unitPrice * cartItem.Quantity
            });
        }

        var order = new Order
        {
            OrderNumber = GenerateOrderNumber(now),
            UserId = userId,
            Status = OrderStatus.Pending,
            TotalAmount = orderItems.Sum(i => i.LineTotal),
            ShippingAddress = request.ShippingAddress.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            Items = orderItems
        };

        await _dbContext.Orders.AddAsync(order, cancellationToken);
        _dbContext.CartItems.RemoveRange(cart.Items);
        cart.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ServiceResult<OrderReadDto>.Success(
            MapOrder(order, customerEmail),
            StatusCodes.Status201Created);
    }

    public Task<PaginatedResult<OrderReadDto>> GetUserOrdersAsync(
        Guid userId,
        OrderQueryParameters queryParameters,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId);

        return ExecuteOrderListQueryAsync(query, queryParameters, cancellationToken);
    }

    public Task<PaginatedResult<OrderReadDto>> GetAllOrdersAsync(
        OrderQueryParameters queryParameters,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Order> query = _dbContext.Orders.AsNoTracking();

        if (queryParameters.UserId.HasValue)
        {
            query = query.Where(o => o.UserId == queryParameters.UserId.Value);
        }

        return ExecuteOrderListQueryAsync(query, queryParameters, cancellationToken);
    }

    public async Task<ServiceResult<OrderReadDto>> GetOrderByIdAsync(
        Guid orderId,
        Guid requesterId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.OrderId == orderId)
            .Select(o => new OrderReadDto
            {
                OrderId = o.OrderId,
                OrderNumber = o.OrderNumber,
                UserId = o.UserId,
                CustomerEmail = o.User.Email,
                Status = o.Status.ToString(),
                TotalAmount = o.TotalAmount,
                ShippingAddress = o.ShippingAddress,
                Notes = o.Notes,
                CreatedAt = o.CreatedAt,
                UpdatedAt = o.UpdatedAt,
                Items = o.Items
                    .OrderBy(i => i.ProductName)
                    .Select(i => new OrderItemReadDto
                    {
                        ProductId = i.ProductId,
                        ProductName = i.ProductName,
                        ProductSku = i.ProductSku,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        LineTotal = i.LineTotal
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            return ServiceResult<OrderReadDto>.Failure("Order not found.", StatusCodes.Status404NotFound);
        }

        if (!isAdmin && order.UserId != requesterId)
        {
            return ServiceResult<OrderReadDto>.Failure("You do not have permission to view this order.", StatusCodes.Status403Forbidden);
        }

        return ServiceResult<OrderReadDto>.Success(order);
    }

    public async Task<ServiceResult<OrderReadDto>> CancelOrderAsync(
        Guid orderId,
        Guid requesterId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);

        if (order is null)
        {
            return ServiceResult<OrderReadDto>.Failure("Order not found.", StatusCodes.Status404NotFound);
        }

        if (!isAdmin && order.UserId != requesterId)
        {
            return ServiceResult<OrderReadDto>.Failure("You do not have permission to cancel this order.", StatusCodes.Status403Forbidden);
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return ServiceResult<OrderReadDto>.Failure("Order is already cancelled.", StatusCodes.Status400BadRequest);
        }

        var canCancel = isAdmin
            ? order.Status is OrderStatus.Pending or OrderStatus.Paid
            : order.Status == OrderStatus.Pending;

        if (!canCancel)
        {
            return ServiceResult<OrderReadDto>.Failure(
                $"Orders in '{order.Status}' status cannot be cancelled.",
                StatusCodes.Status400BadRequest);
        }

        await CancelOrderAndRestoreStockAsync(order, cancellationToken);

        return ServiceResult<OrderReadDto>.Success(MapOrder(order, order.User.Email));
    }

    public async Task<ServiceResult<OrderReadDto>> UpdateOrderStatusAsync(
        Guid orderId,
        OrderStatusUpdateDto request,
        CancellationToken cancellationToken = default)
    {
        var targetStatus = Enum.Parse<OrderStatus>(request.Status.Trim(), true);

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);

        if (order is null)
        {
            return ServiceResult<OrderReadDto>.Failure("Order not found.", StatusCodes.Status404NotFound);
        }

        if (order.Status == targetStatus)
        {
            return ServiceResult<OrderReadDto>.Success(MapOrder(order, order.User.Email));
        }

        if (!IsValidTransition(order.Status, targetStatus))
        {
            return ServiceResult<OrderReadDto>.Failure(
                $"Cannot transition order from '{order.Status}' to '{targetStatus}'.",
                StatusCodes.Status400BadRequest);
        }

        if (targetStatus == OrderStatus.Cancelled)
        {
            await CancelOrderAndRestoreStockAsync(order, cancellationToken);
        }
        else
        {
            order.Status = targetStatus;
            order.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<OrderReadDto>.Success(MapOrder(order, order.User.Email));
    }

    private async Task CancelOrderAndRestoreStockAsync(Order order, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        foreach (var item in order.Items.OrderBy(i => i.ProductId))
        {
            await _dbContext.Products
                .Where(p => p.ProductId == item.ProductId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.StockQuantity, p => p.StockQuantity + item.Quantity)
                    .SetProperty(p => p.UpdatedAt, now),
                    cancellationToken);
        }

        order.Status = OrderStatus.Cancelled;
        order.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<PaginatedResult<OrderReadDto>> ExecuteOrderListQueryAsync(
        IQueryable<Order> query,
        OrderQueryParameters queryParameters,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(queryParameters.Status) &&
            Enum.TryParse<OrderStatus>(queryParameters.Status.Trim(), true, out var statusFilter) &&
            Enum.IsDefined(statusFilter))
        {
            query = query.Where(o => o.Status == statusFilter);
        }

        query = query
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.OrderId);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip(queryParameters.Skip)
            .Take(queryParameters.PageSize)
            .Select(o => new OrderReadDto
            {
                OrderId = o.OrderId,
                OrderNumber = o.OrderNumber,
                UserId = o.UserId,
                CustomerEmail = o.User.Email,
                Status = o.Status.ToString(),
                TotalAmount = o.TotalAmount,
                ShippingAddress = o.ShippingAddress,
                Notes = o.Notes,
                CreatedAt = o.CreatedAt,
                UpdatedAt = o.UpdatedAt,
                Items = o.Items
                    .OrderBy(i => i.ProductName)
                    .Select(i => new OrderItemReadDto
                    {
                        ProductId = i.ProductId,
                        ProductName = i.ProductName,
                        ProductSku = i.ProductSku,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        LineTotal = i.LineTotal
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return new PaginatedResult<OrderReadDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
    }

    private static bool IsValidTransition(OrderStatus current, OrderStatus next)
    {
        return (current, next) switch
        {
            (OrderStatus.Pending, OrderStatus.Paid) => true,
            (OrderStatus.Pending, OrderStatus.Cancelled) => true,
            (OrderStatus.Paid, OrderStatus.Shipped) => true,
            (OrderStatus.Paid, OrderStatus.Cancelled) => true,
            (OrderStatus.Shipped, OrderStatus.Delivered) => true,
            _ => false
        };
    }

    private static string GenerateOrderNumber(DateTime utcNow)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return $"ORD-{utcNow:yyyyMMdd}-{suffix}";
    }

    private static OrderReadDto MapOrder(Order order, string customerEmail)
    {
        return new OrderReadDto
        {
            OrderId = order.OrderId,
            OrderNumber = order.OrderNumber,
            UserId = order.UserId,
            CustomerEmail = customerEmail,
            Status = order.Status.ToString(),
            TotalAmount = order.TotalAmount,
            ShippingAddress = order.ShippingAddress,
            Notes = order.Notes,
            CreatedAt = order.CreatedAt,
            UpdatedAt = order.UpdatedAt,
            Items = order.Items
                .OrderBy(i => i.ProductName)
                .Select(i => new OrderItemReadDto
                {
                    ProductId = i.ProductId,
                    ProductName = i.ProductName,
                    ProductSku = i.ProductSku,
                    UnitPrice = i.UnitPrice,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal
                })
                .ToList()
        };
    }
}
