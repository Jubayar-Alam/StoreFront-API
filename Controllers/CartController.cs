using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;

namespace StoreFront.API.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/cart")]
public class CartController : ControllerBase
{
    private readonly ICartService _cartService;

    public CartController(ICartService cartService)
    {
        _cartService = cartService;
    }

    [HttpGet]
    public async Task<IActionResult> GetCart(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var cart = await _cartService.GetCartAsync(userId, cancellationToken);

        return Ok(ApiResponse<CartReadDto>.SuccessResponse(
            cart,
            StatusCodes.Status200OK,
            "Cart retrieved successfully"));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem(
        [FromBody] CartItemAddDto itemData,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _cartService.AddItemAsync(userId, itemData, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Could not add item to cart"));
        }

        return Ok(ApiResponse<CartReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Item added to cart"));
    }

    [HttpPut("items/{productId:guid}")]
    public async Task<IActionResult> UpdateItemQuantity(
        Guid productId,
        [FromBody] CartItemUpdateDto updateData,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _cartService.UpdateItemQuantityAsync(userId, productId, updateData, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Could not update cart item"));
        }

        return Ok(ApiResponse<CartReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Cart updated successfully"));
    }

    [HttpDelete("items/{productId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid productId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _cartService.RemoveItemAsync(userId, productId, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Could not remove cart item"));
        }

        return Ok(ApiResponse<CartReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Item removed from cart"));
    }

    [HttpDelete]
    public async Task<IActionResult> ClearCart(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        await _cartService.ClearCartAsync(userId, cancellationToken);

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            StatusCodes.Status200OK,
            "Cart cleared successfully"));
    }
}
