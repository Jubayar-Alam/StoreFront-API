using Microsoft.EntityFrameworkCore;
using StoreFront.API.Common;
using StoreFront.API.Data;
using StoreFront.API.DTOs;
using StoreFront.API.Interfaces;
using StoreFront.API.Models;

namespace StoreFront.API.Services;

public class CartService : ICartService
{
    private readonly AppDbContext _dbContext;

    public CartService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<CartReadDto> GetCartAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cart = await _dbContext.Carts
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => new
            {
                c.CartId,
                c.UpdatedAt,
                Items = c.Items
                    .OrderBy(i => i.AddedAt)
                    .Select(i => new CartItemReadDto
                    {
                        ProductId = i.ProductId,
                        ProductName = i.Product.Name,
                        ProductSku = i.Product.Sku,
                        ImageUrl = i.Product.ImageUrl,
                        UnitPrice = i.Product.Price,
                        Quantity = i.Quantity,
                        AvailableStock = i.Product.StockQuantity,
                        IsActive = i.Product.IsActive,
                        LineTotal = i.Product.Price * i.Quantity
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (cart is null)
        {
            return new CartReadDto();
        }

        return new CartReadDto
        {
            CartId = cart.CartId,
            Items = cart.Items,
            TotalItems = cart.Items.Sum(i => i.Quantity),
            Subtotal = cart.Items.Sum(i => i.LineTotal),
            UpdatedAt = cart.UpdatedAt
        };
    }

    public async Task<ServiceResult<CartReadDto>> AddItemAsync(
        Guid userId,
        CartItemAddDto itemData,
        CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductId == itemData.ProductId, cancellationToken);

        if (product is null || !product.IsActive)
        {
            return ServiceResult<CartReadDto>.Failure(
                "Product is not available.",
                StatusCodes.Status404NotFound);
        }

        var cart = await _dbContext.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (cart is null)
        {
            cart = new Cart { UserId = userId };
            await _dbContext.Carts.AddAsync(cart, cancellationToken);
        }

        var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == itemData.ProductId);
        var desiredQuantity = (existingItem?.Quantity ?? 0) + itemData.Quantity;

        if (desiredQuantity > product.StockQuantity)
        {
            return ServiceResult<CartReadDto>.Failure(
                $"Requested quantity exceeds available stock ({product.StockQuantity} available).",
                StatusCodes.Status409Conflict);
        }

        if (existingItem is null)
        {
            cart.Items.Add(new CartItem
            {
                CartId = cart.CartId,
                ProductId = itemData.ProductId,
                Quantity = itemData.Quantity
            });
        }
        else
        {
            existingItem.Quantity = desiredQuantity;
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var updatedCart = await GetCartAsync(userId, cancellationToken);
        return ServiceResult<CartReadDto>.Success(updatedCart);
    }

    public async Task<ServiceResult<CartReadDto>> UpdateItemQuantityAsync(
        Guid userId,
        Guid productId,
        CartItemUpdateDto updateData,
        CancellationToken cancellationToken = default)
    {
        var cart = await _dbContext.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (cart is null)
        {
            return ServiceResult<CartReadDto>.Failure("Cart item not found.", StatusCodes.Status404NotFound);
        }

        var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (item is null)
        {
            return ServiceResult<CartReadDto>.Failure("Cart item not found.", StatusCodes.Status404NotFound);
        }

        if (updateData.Quantity == 0)
        {
            _dbContext.CartItems.Remove(item);
        }
        else
        {
            var product = await _dbContext.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProductId == productId, cancellationToken);

            if (product is null || !product.IsActive)
            {
                return ServiceResult<CartReadDto>.Failure("Product is no longer available.", StatusCodes.Status400BadRequest);
            }

            if (updateData.Quantity > product.StockQuantity)
            {
                return ServiceResult<CartReadDto>.Failure(
                    $"Requested quantity exceeds available stock ({product.StockQuantity} available).",
                    StatusCodes.Status409Conflict);
            }

            item.Quantity = updateData.Quantity;
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var updatedCart = await GetCartAsync(userId, cancellationToken);
        return ServiceResult<CartReadDto>.Success(updatedCart);
    }

    public async Task<ServiceResult<CartReadDto>> RemoveItemAsync(
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var cart = await _dbContext.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        var item = cart?.Items.FirstOrDefault(i => i.ProductId == productId);
        if (cart is null || item is null)
        {
            return ServiceResult<CartReadDto>.Failure("Cart item not found.", StatusCodes.Status404NotFound);
        }

        _dbContext.CartItems.Remove(item);
        cart.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var updatedCart = await GetCartAsync(userId, cancellationToken);
        return ServiceResult<CartReadDto>.Success(updatedCart);
    }

    public async Task ClearCartAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cart = await _dbContext.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (cart is null || cart.Items.Count == 0)
        {
            return;
        }

        _dbContext.CartItems.RemoveRange(cart.Items);
        cart.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
