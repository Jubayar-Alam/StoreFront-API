using StoreFront.API.Common;
using StoreFront.API.DTOs;

namespace StoreFront.API.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthResponseDto>> RefreshTokenAsync(RefreshTokenRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> LogoutAsync(Guid userId, RefreshTokenRequestDto request, CancellationToken cancellationToken = default);
    Task<UserReadDto?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
