using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;

namespace StoreFront.API.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/orders")]
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrderController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(
        [FromBody] CheckoutRequestDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _orderService.CheckoutAsync(userId, request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Checkout failed"));
        }

        var order = result.Data!;
        var response = ApiResponse<OrderReadDto>.SuccessResponse(
            order,
            StatusCodes.Status201Created,
            "Order placed successfully");

        return CreatedAtAction(nameof(GetOrderById), new { id = order.OrderId }, response);
    }

    [HttpGet("my")]
    public async Task<IActionResult> GetMyOrders(
        [FromQuery] OrderQueryParameters queryParameters,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var orders = await _orderService.GetUserOrdersAsync(userId, queryParameters, cancellationToken);

        return Ok(ApiResponse<PaginatedResult<OrderReadDto>>.SuccessResponse(
            orders,
            StatusCodes.Status200OK,
            "Orders retrieved successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpGet]
    public async Task<IActionResult> GetAllOrders(
        [FromQuery] OrderQueryParameters queryParameters,
        CancellationToken cancellationToken)
    {
        var orders = await _orderService.GetAllOrdersAsync(queryParameters, cancellationToken);

        return Ok(ApiResponse<PaginatedResult<OrderReadDto>>.SuccessResponse(
            orders,
            StatusCodes.Status200OK,
            "Orders retrieved successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetOrderById(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var result = await _orderService.GetOrderByIdAsync(id, userId, isAdmin, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Unable to retrieve order"));
        }

        return Ok(ApiResponse<OrderReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Order retrieved successfully"));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var result = await _orderService.CancelOrderAsync(id, userId, isAdmin, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Order cancellation failed"));
        }

        return Ok(ApiResponse<OrderReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Order cancelled successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateOrderStatus(
        Guid id,
        [FromBody] OrderStatusUpdateDto request,
        CancellationToken cancellationToken)
    {
        var result = await _orderService.UpdateOrderStatusAsync(id, request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Order status update failed"));
        }

        return Ok(ApiResponse<OrderReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Order status updated successfully"));
    }
}
