using StoreFront.API.Models;

namespace StoreFront.API.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) GenerateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string rawToken);
    DateTime GetRefreshTokenExpiry();
}
