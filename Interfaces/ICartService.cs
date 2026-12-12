using StoreFront.API.Common;
using StoreFront.API.DTOs;

namespace StoreFront.API.Interfaces;

public interface ICartService
{
    Task<CartReadDto> GetCartAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CartReadDto>> AddItemAsync(Guid userId, CartItemAddDto itemData, CancellationToken cancellationToken = default);
    Task<ServiceResult<CartReadDto>> UpdateItemQuantityAsync(Guid userId, Guid productId, CartItemUpdateDto updateData, CancellationToken cancellationToken = default);
    Task<ServiceResult<CartReadDto>> RemoveItemAsync(Guid userId, Guid productId, CancellationToken cancellationToken = default);
    Task ClearCartAsync(Guid userId, CancellationToken cancellationToken = default);
}
