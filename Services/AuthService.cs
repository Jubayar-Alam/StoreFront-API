using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StoreFront.API.Common;
using StoreFront.API.Data;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Interfaces;
using StoreFront.API.Models;

namespace StoreFront.API.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher<User> _passwordHasher;

    public AuthService(
        AppDbContext dbContext,
        ITokenService tokenService,
        IPasswordHasher<User> passwordHasher)
    {
        _dbContext = dbContext;
        _tokenService = tokenService;
        _passwordHasher = passwordHasher;
    }

    public async Task<ServiceResult<AuthResponseDto>> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);

        var emailExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "An account with this email already exists.",
                StatusCodes.Status409Conflict);
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = UserRole.Customer
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        var (accessToken, accessExpiresAt) = _tokenService.GenerateAccessToken(user);
        var rawRefreshToken = _tokenService.GenerateRefreshToken();
        var refreshExpiresAt = _tokenService.GetRefreshTokenExpiry();

        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.UserId,
            TokenHash = _tokenService.HashToken(rawRefreshToken),
            ExpiresAt = refreshExpiresAt
        };

        await _dbContext.Users.AddAsync(user, cancellationToken);
        await _dbContext.RefreshTokens.AddAsync(refreshTokenEntity, cancellationToken);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "An account with this email already exists.",
                StatusCodes.Status409Conflict);
        }

        return ServiceResult<AuthResponseDto>.Success(
            BuildAuthResponse(user, accessToken, accessExpiresAt, rawRefreshToken, refreshExpiresAt),
            StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Invalid email or password.",
                StatusCodes.Status401Unauthorized);
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Invalid email or password.",
                StatusCodes.Status401Unauthorized);
        }

        if (!user.IsActive)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "This account has been deactivated.",
                StatusCodes.Status403Forbidden);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        }

        var (accessToken, accessExpiresAt) = _tokenService.GenerateAccessToken(user);
        var rawRefreshToken = _tokenService.GenerateRefreshToken();
        var refreshExpiresAt = _tokenService.GetRefreshTokenExpiry();

        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.UserId,
            TokenHash = _tokenService.HashToken(rawRefreshToken),
            ExpiresAt = refreshExpiresAt
        };

        await _dbContext.RefreshTokens.AddAsync(refreshTokenEntity, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<AuthResponseDto>.Success(
            BuildAuthResponse(user, accessToken, accessExpiresAt, rawRefreshToken, refreshExpiresAt));
    }

    public async Task<ServiceResult<AuthResponseDto>> RefreshTokenAsync(
        RefreshTokenRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());

        var storedToken = await _dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (storedToken is null)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Invalid refresh token.",
                StatusCodes.Status401Unauthorized);
        }

        if (storedToken.RevokedAt is not null)
        {
            // Reuse of an already-revoked token indicates possible theft; revoke all active sessions
            await RevokeAllUserTokensAsync(storedToken.UserId, cancellationToken);
            return ServiceResult<AuthResponseDto>.Failure(
                "Refresh token has already been revoked. Please sign in again.",
                StatusCodes.Status401Unauthorized);
        }

        if (storedToken.IsExpired)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Refresh token has expired.",
                StatusCodes.Status401Unauthorized);
        }

        if (!storedToken.User.IsActive)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "This account has been deactivated.",
                StatusCodes.Status403Forbidden);
        }

        var (accessToken, accessExpiresAt) = _tokenService.GenerateAccessToken(storedToken.User);
        var newRawRefreshToken = _tokenService.GenerateRefreshToken();
        var newRefreshHash = _tokenService.HashToken(newRawRefreshToken);
        var newRefreshExpiresAt = _tokenService.GetRefreshTokenExpiry();

        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.ReplacedByTokenHash = newRefreshHash;

        var replacementToken = new RefreshToken
        {
            UserId = storedToken.UserId,
            TokenHash = newRefreshHash,
            ExpiresAt = newRefreshExpiresAt
        };

        await _dbContext.RefreshTokens.AddAsync(replacementToken, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<AuthResponseDto>.Success(
            BuildAuthResponse(storedToken.User, accessToken, accessExpiresAt, newRawRefreshToken, newRefreshExpiresAt));
    }

    public async Task<ServiceResult<bool>> LogoutAsync(
        Guid userId,
        RefreshTokenRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());

        var storedToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash && rt.UserId == userId, cancellationToken);

        if (storedToken is null)
        {
            return ServiceResult<bool>.Failure(
                "Refresh token not found.",
                StatusCodes.Status404NotFound);
        }

        if (storedToken.RevokedAt is null)
        {
            storedToken.RevokedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<bool>.Success(true);
    }

    public async Task<UserReadDto?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new UserReadDto
            {
                UserId = u.UserId,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role.ToString(),
                CreatedAt = u.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task RevokeAllUserTokensAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await _dbContext.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(rt => rt.RevokedAt, now), cancellationToken);
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    private static AuthResponseDto BuildAuthResponse(
        User user,
        string accessToken,
        DateTime accessExpiresAt,
        string refreshToken,
        DateTime refreshExpiresAt)
    {
        return new AuthResponseDto
        {
            AccessToken = accessToken,
            AccessTokenExpiresAt = accessExpiresAt,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = refreshExpiresAt,
            User = new UserReadDto
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role.ToString(),
                CreatedAt = user.CreatedAt
            }
        };
    }
}
