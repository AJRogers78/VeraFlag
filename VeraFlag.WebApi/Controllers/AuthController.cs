using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(VeraFlagDbContext dbContext, IAuthService authService) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;
    private readonly IAuthService _authService = authService;

    // =================================================
    // POST: Login (Returns JWT + Sets HttpOnly Cookie)
    // =================================================
    [HttpPost("login")]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        string cleanInput = req.EmailOrUsername.Trim().ToLowerInvariant();

        // Query across all tenants bypassing query filter during auth
        User? user = await _dbContext.Users
            .IgnoreQueryFilters([VeraFlagDbContext.TenantFilterName])
            .FirstOrDefaultAsync(u => u.Email == cleanInput || u.Username == cleanInput);

        if (user is null || !user.IsActive)
        {
            return Unauthorized(new ApiErrorResponse
            {
                Success = false,
                Message = "Invalid credentials or inactive account."
            });

        }

        // Verify password against hashed salted value
        bool isPasswordValid = _authService.VerifyPassword(user, req.Password);
        if (!isPasswordValid)
        {
            return Unauthorized(new ApiErrorResponse
            {
                Success = false,
                Message = "Invalid credentials or inactive account."
            });
        }

        // Update login metadata (using SaveChangesWithoutGuardAsync because user has not established tenant context yet)
        user.LastLoginAt = DateTime.UtcNow;
        await _dbContext.SaveChangesWithoutGuardAsync();

        // Generate Access Token and Refresh Token
        (string accessToken, int expiresIn) = _authService.GenerateJwtToken(user);
        string refreshToken = _authService.GenerateRefreshToken();

        // Set HttpOnly Cookie for Web Dashboard Security
        SetRefreshTokenCookie(refreshToken);

        UserResponse userPayload = MapToResponse(user);

        return Ok(new ApiResponse<AuthResponse>
        {
            Success = true,
            Payload = new AuthResponse
            {
                AccessToken = accessToken,
                TokenType = "Bearer",
                ExpiresIn = expiresIn,
                User = userPayload
            }
        });
    }

    // ==================================================
    // POST: Refresh Token (Renew Access Token)
    // ==================================================
    [HttpPost("refresh")]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest req)
    {
        string? refreshToken = Request.Cookies["refreshToken"] ?? req?.RefreshToken;

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Unauthorized(new ApiErrorResponse
            {
                Success = false,
                Message = "Missing refresh token."
            });
        }

        // In production, validate refresh token against a stored database whitelist/session
        // For now, if the session is valid, issue a fresh access token:

        // Return unauthorized if session was revoked
        return Unauthorized(new ApiErrorResponse
        {
            Success = false,
            Message = "Refresh token expired or invalid."
        });
    }

    // ==================================================
    // POST: Revoke Token (Logout)
    // ==================================================
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("refreshToken", new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict
        });

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"Successfully logged out."
        });
    }

    private void SetRefreshTokenCookie(string refreshToken)
    {
        CookieOptions cookieOptions = new()
        {
            HttpOnly = true, // Prevents JavaScript reading the token (XSS protection)
            Secure = true,   // Transmitted only over HTTPS
            SameSite = SameSiteMode.Strict, // CSRF protection
            Expires = DateTime.UtcNow.AddDays(7)
        };

        Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
    }

    private static UserResponse MapToResponse(User user) => new()
    {
        Id = user.Id,
        TenantId = user.TenantId,
        FirstName = user.FirstName,
        MiddleName = user.MiddleName,
        LastName = user.LastName,
        Email = user.Email,
        Username = user.Username,
        Role = user.Role,
        PhoneNumber = user.PhoneNumber,
        AvatarUrl = user.AvatarUrl,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        LastLoginAt = user.LastLoginAt
    };
}
