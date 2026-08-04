using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Services;
using Xunit;

namespace VeraFlag.Tests.Services;

public class AuthServiceTests
{
    private static IConfiguration CreateConfiguration(string? secret = "SuperSecretJwtSigningKeyForTestingOnly12345!", string? expiration = "30")
    {
        Dictionary<string, string?> inMemorySettings = new()
        {
            ["JwtSettings:Secret"] = secret,
            ["JwtSettings:Issuer"] = "VeraFlag.TestIssuer",
            ["JwtSettings:Audience"] = "VeraFlag.TestAudience",
            ["JwtSettings:AccessTokenExpirationMinutes"] = expiration
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();
    }

    [Fact]
    public void HashPassword_ReturnsValidHashString()
    {
        // Arrange
        IConfiguration config = CreateConfiguration();
        AuthService authService = new(config);

        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com"
        };

        // Act
        string hashedPassword = authService.HashPassword(user, "SecurePassword123!");

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(hashedPassword));
        Assert.NotEqual("SecurePassword123!", hashedPassword);
    }

    [Fact]
    public void VerifyPassword_ReturnsTrue_WhenPasswordMatches()
    {
        // Arrange
        IConfiguration config = CreateConfiguration();
        AuthService authService = new(config);

        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com"
        };

        string hashedPassword = authService.HashPassword(user, "SecurePassword123!");
        user.PasswordHash = hashedPassword;

        // Act
        bool isValid = authService.VerifyPassword(user, "SecurePassword123!");

        // Assert
        Assert.True(isValid);
    }

    [Fact]
    public void VerifyPassword_ReturnsFalse_WhenPasswordIsIncorrect()
    {
        // Arrange
        IConfiguration config = CreateConfiguration();
        AuthService authService = new(config);

        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com"
        };

        string hashedPassword = authService.HashPassword(user, "CorrectPassword123!");
        user.PasswordHash = hashedPassword;

        // Act
        bool isValid = authService.VerifyPassword(user, "WrongPassword123!");

        // Assert
        Assert.False(isValid);
    }

    [Fact]
    public void GenerateJwtToken_ReturnsTokenAndExpiration_WithUserClaims()
    {
        // Arrange
        IConfiguration config = CreateConfiguration();
        AuthService authService = new(config);

        Guid userId = Guid.NewGuid();
        Guid tenantId = Guid.NewGuid();

        User user = new()
        {
            Id = userId,
            TenantId = tenantId,
            Email = "developer@veraflag.com",
            Username = "devuser",
            Role = "Admin"
        };

        // Act
        (string token, int expiresIn) = authService.GenerateJwtToken(user);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Equal(1800, expiresIn); // 30 minutes * 60 seconds

        JwtSecurityTokenHandler handler = new();
        JwtSecurityToken jwtToken = handler.ReadJwtToken(token);

        Claim? subClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub || c.Type == "sub");
        Claim? emailClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email || c.Type == "email");
        Claim? tenantIdClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == "TenantId");
        Claim? roleClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role || c.Type == "role");

        Assert.NotNull(subClaim);
        Assert.Equal(userId.ToString(), subClaim.Value);
        Assert.NotNull(emailClaim);
        Assert.Equal("developer@veraflag.com", emailClaim.Value);
        Assert.NotNull(tenantIdClaim);
        Assert.Equal(tenantId.ToString(), tenantIdClaim.Value);
        Assert.NotNull(roleClaim);
        Assert.Equal("Admin", roleClaim.Value);
    }

    [Fact]
    public void GenerateJwtToken_ThrowsInvalidOperationException_WhenJwtSecretMissing()
    {
        // Arrange
        IConfiguration config = CreateConfiguration(secret: null);
        AuthService authService = new(config);

        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com"
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() =>
        {
            authService.GenerateJwtToken(user);
        });
    }

    [Fact]
    public void GenerateRefreshToken_ReturnsNonEmptyBase64String()
    {
        // Arrange
        IConfiguration config = CreateConfiguration();
        AuthService authService = new(config);

        // Act
        string refreshToken = authService.GenerateRefreshToken();

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));
        byte[] buffer = Convert.FromBase64String(refreshToken);
        Assert.Equal(64, buffer.Length);
    }
}
