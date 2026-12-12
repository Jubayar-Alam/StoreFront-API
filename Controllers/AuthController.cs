using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;

namespace StoreFront.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RegisterAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Registration failed"));
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<AuthResponseDto>.SuccessResponse(
                result.Data,
                StatusCodes.Status201Created,
                "Account registered successfully"));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.LoginAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Authentication failed"));
        }

        return Ok(ApiResponse<AuthResponseDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Signed in successfully"));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RefreshTokenAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Token refresh failed"));
        }

        return Ok(ApiResponse<AuthResponseDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Token refreshed successfully"));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _authService.LogoutAsync(userId, request, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Logout failed"));
        }

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            StatusCodes.Status200OK,
            "Signed out successfully"));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await _authService.GetCurrentUserAsync(userId, cancellationToken);

        if (user is null)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["User account not found."],
                StatusCodes.Status404NotFound,
                "User not found"));
        }

        return Ok(ApiResponse<UserReadDto>.SuccessResponse(
            user,
            StatusCodes.Status200OK,
            "User profile retrieved successfully"));
    }
}
