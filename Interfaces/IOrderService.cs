using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Helpers;

namespace StoreFront.API.Interfaces;

public interface IOrderService
{
    Task<ServiceResult<OrderReadDto>> CheckoutAsync(Guid userId, CheckoutRequestDto request, CancellationToken cancellationToken = default);
    Task<PaginatedResult<OrderReadDto>> GetUserOrdersAsync(Guid userId, OrderQueryParameters queryParameters, CancellationToken cancellationToken = default);
    Task<PaginatedResult<OrderReadDto>> GetAllOrdersAsync(OrderQueryParameters queryParameters, CancellationToken cancellationToken = default);
    Task<ServiceResult<OrderReadDto>> GetOrderByIdAsync(Guid orderId, Guid requesterId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<ServiceResult<OrderReadDto>> CancelOrderAsync(Guid orderId, Guid requesterId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<ServiceResult<OrderReadDto>> UpdateOrderStatusAsync(Guid orderId, OrderStatusUpdateDto request, CancellationToken cancellationToken = default);
}
