using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class AuthControllerTests
{
    private static (VeraFlagDbContext DbContext, Guid TenantId) CreateDbContext()
    {
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);
        return (dbContext, activeTenantId);
    }

    private static AuthController CreateController(VeraFlagDbContext dbContext, IAuthService authService)
    {
        DefaultHttpContext httpContext = new();
        ControllerContext controllerContext = new()
        {
            HttpContext = httpContext
        };

        return new AuthController(dbContext, authService)
        {
            ControllerContext = controllerContext
        };
    }

    [Fact]
    public async Task LoginReturnsOkWhenEmailAndPasswordAreValid()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        User user = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            Username = "johndoe",
            PasswordHash = "HashedPassword123!",
            Role = "Owner",
            IsActive = true
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesWithoutGuardAsync();

        Mock<IAuthService> authServiceMock = new();
        authServiceMock.Setup(a => a.VerifyPassword(It.IsAny<User>(), "Password123!")).Returns(true);
        authServiceMock.Setup(a => a.GenerateJwtToken(It.IsAny<User>())).Returns(("SampleJwtTokenString", 900));
        authServiceMock.Setup(a => a.GenerateRefreshToken()).Returns("SampleRefreshTokenString");

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "john.doe@example.com",
            Password = "Password123!"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<AuthResponse> apiResponse = Assert.IsType<ApiResponse<AuthResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal("SampleJwtTokenString", apiResponse.Payload.AccessToken);
        Assert.Equal(900, apiResponse.Payload.ExpiresIn);
        Assert.Equal("john.doe@example.com", apiResponse.Payload.User.Email);

        User? updatedUser = await dbContext.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == user.Id);
        Assert.NotNull(updatedUser);
        Assert.NotNull(updatedUser.LastLoginAt);
    }

    [Fact]
    public async Task LoginReturnsOkWhenUsernameAndPasswordAreValid()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        User user = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Jane",
            LastName = "Smith",
            Email = "jane.smith@example.com",
            Username = "janesmith",
            PasswordHash = "HashedPassword123!",
            Role = "Developer",
            IsActive = true
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesWithoutGuardAsync();

        Mock<IAuthService> authServiceMock = new();
        authServiceMock.Setup(a => a.VerifyPassword(It.IsAny<User>(), "Password123!")).Returns(true);
        authServiceMock.Setup(a => a.GenerateJwtToken(It.IsAny<User>())).Returns(("JwtTokenForJane", 900));
        authServiceMock.Setup(a => a.GenerateRefreshToken()).Returns("RefreshTokenForJane");

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "janesmith",
            Password = "Password123!"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<AuthResponse> apiResponse = Assert.IsType<ApiResponse<AuthResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal("JwtTokenForJane", apiResponse.Payload.AccessToken);
    }

    [Fact]
    public async Task LoginReturnsUnauthorizedWhenPasswordIsIncorrect()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        User user = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = "user@example.com",
            Username = "user",
            PasswordHash = "CorrectHash",
            IsActive = true
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesWithoutGuardAsync();

        Mock<IAuthService> authServiceMock = new();
        authServiceMock.Setup(a => a.VerifyPassword(It.IsAny<User>(), "WrongPassword")).Returns(false);

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "user@example.com",
            Password = "WrongPassword"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        UnauthorizedObjectResult unauthorizedResult = Assert.IsType<UnauthorizedObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(unauthorizedResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Invalid credentials or inactive account.", errorResponse.Message);
    }

    [Fact]
    public async Task LoginReturnsUnauthorizedWhenUserNotFound()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid _) = CreateDbContext();
        Mock<IAuthService> authServiceMock = new();

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "nonexistent@example.com",
            Password = "Password123!"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        UnauthorizedObjectResult unauthorizedResult = Assert.IsType<UnauthorizedObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(unauthorizedResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Invalid credentials or inactive account.", errorResponse.Message);
    }

    [Fact]
    public async Task LoginReturnsUnauthorizedWhenUserIsInactive()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        User inactiveUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = "inactive@example.com",
            Username = "inactive",
            PasswordHash = "HashedPassword123!",
            IsActive = false
        };

        dbContext.Users.Add(inactiveUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        Mock<IAuthService> authServiceMock = new();
        authServiceMock.Setup(a => a.VerifyPassword(It.IsAny<User>(), "Password123!")).Returns(true);

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "inactive@example.com",
            Password = "Password123!"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        UnauthorizedObjectResult unauthorizedResult = Assert.IsType<UnauthorizedObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(unauthorizedResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Invalid credentials or inactive account.", errorResponse.Message);
    }

    [Fact]
    public async Task RefreshTokenReturnsUnauthorizedWhenTokenIsMissing()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid _) = CreateDbContext();
        Mock<IAuthService> authServiceMock = new();

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        RefreshTokenRequest request = new()
        {
            RefreshToken = null
        };

        // Act
        IActionResult result = await controller.RefreshToken(request);

        // Assert
        UnauthorizedObjectResult unauthorizedResult = Assert.IsType<UnauthorizedObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(unauthorizedResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Missing refresh token.", errorResponse.Message);
    }

    [Fact]
    public void LogoutReturnsOkAndClearsCookie()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid _) = CreateDbContext();
        Mock<IAuthService> authServiceMock = new();

        AuthController controller = CreateController(dbContext, authServiceMock.Object);

        // Act
        IActionResult result = controller.Logout();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<string> apiResponse = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.Equal("Successfully logged out.", apiResponse.Payload);
    }

    [Fact]
    public async Task LoginReturnsOkWhenInputEmailHasMixedCase()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        User user = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            Username = "johndoe",
            PasswordHash = "HashedPassword123!",
            Role = "Owner",
            IsActive = true
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesWithoutGuardAsync();

        Mock<IAuthService> authServiceMock = new();
        authServiceMock.Setup(a => a.VerifyPassword(It.IsAny<User>(), "Password123!")).Returns(true);
        authServiceMock.Setup(a => a.GenerateJwtToken(It.IsAny<User>())).Returns(("SampleJwtTokenString", 900));
        authServiceMock.Setup(a => a.GenerateRefreshToken()).Returns("SampleRefreshTokenString");

        AuthController controller = CreateController(dbContext, authServiceMock.Object);
        LoginRequest request = new()
        {
            EmailOrUsername = "  JOHN.DOE@EXAMPLE.COM  ",
            Password = "Password123!"
        };

        // Act
        IActionResult result = await controller.Login(request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<AuthResponse> apiResponse = Assert.IsType<ApiResponse<AuthResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal("john.doe@example.com", apiResponse.Payload.User.Email);
    }
}
