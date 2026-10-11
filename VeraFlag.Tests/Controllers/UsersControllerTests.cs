using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using VeraFlag.Domain.Entities;
using VeraFlag.Domain.Exceptions;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class UsersControllerTests
{
    private static UsersController CreateController(VeraFlagDbContext dbContext, ClaimsPrincipal? principal = null)
    {
        DefaultHttpContext httpContext = new();
        if (principal is not null)
        {
            httpContext.User = principal;
        }

        return new UsersController(dbContext)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };
    }

    private static ClaimsPrincipal CreateClaimsPrincipal(Guid userId, string role = "Member")
    {
        Claim[] claims =
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ];
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    // ==============================================
    // GET: List All Team Users
    // ==============================================
    [Fact]
    public async Task GetUsers_ReturnsOk_WithPayloadForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User user1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "John",
            LastName = "Doe",
            Email = "john.doe@example.com",
            Username = "johndoe",
            PasswordHash = "hash1",
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        User user2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "Jane",
            LastName = "Smith",
            Email = "jane.smith@example.com",
            Username = "janesmith",
            PasswordHash = "hash2",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddRangeAsync(user1, user2);
        await dbContext.SaveChangesWithoutGuardAsync();

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetUsers();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<UserResponse>> responsePayload = Assert.IsType<ApiResponse<List<UserResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        List<UserResponse> users = responsePayload.Payload;
        Assert.Equal(2, users.Count);
    }

    [Fact]
    public async Task GetUsers_EnforcesTenantIsolation()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User userTenantA = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            FirstName = "Alice",
            LastName = "TenantA",
            Email = "alice@tenanta.com",
            Username = "alice_a",
            PasswordHash = "hashA",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        User userTenantB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantBId,
            FirstName = "Bob",
            LastName = "TenantB",
            Email = "bob@tenantb.com",
            Username = "bob_b",
            PasswordHash = "hashB",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddRangeAsync(userTenantA, userTenantB);
        await dbContext.SaveChangesWithoutGuardAsync();

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetUsers();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<UserResponse>> responsePayload = Assert.IsType<ApiResponse<List<UserResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<UserResponse> users = responsePayload.Payload;
        Assert.Single(users);
        Assert.Equal(userTenantA.Id, users[0].Id);
    }

    // ==============================================
    // GET: Single User By ID
    // ==============================================
    [Fact]
    public async Task GetUserById_ReturnsUser_WhenFoundForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User user = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "Alice",
            LastName = "Smith",
            Email = "alice@example.com",
            Username = "alicesmith",
            PasswordHash = "hash",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(user);
        await dbContext.SaveChangesWithoutGuardAsync();

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetUserById(user.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<UserResponse> responsePayload = Assert.IsType<ApiResponse<UserResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        UserResponse responseUser = responsePayload.Payload;
        Assert.Equal(user.Id, responseUser.Id);
        Assert.Equal(user.Email, responseUser.Email);
    }

    [Fact]
    public async Task GetUserById_ReturnsNotFound_WhenUserDoesNotExistOrBelongsToAnotherTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid otherTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User otherTenantUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            FirstName = "Other",
            LastName = "User",
            Email = "other@tenant.com",
            Username = "otheruser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(otherTenantUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetUserById(otherTenantUser.Id);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("User not found.", errorPayload.Message);
    }

    // ==============================================
    // POST: Create User
    // ==============================================
    [Fact]
    public async Task CreateUser_ReturnsCreated_WhenValidRequest()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateUserRequest request = new()
        {
            FirstName = "Charlie",
            LastName = "Brown",
            Email = "charlie@example.com",
            Username = "charlieb",
            Password = "SecurePassword123!",
            Role = "Developer",
            PhoneNumber = "+15551234567"
        };

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateUser(request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<UserResponse> responsePayload = Assert.IsType<ApiResponse<UserResponse>>(createdResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        UserResponse createdUser = responsePayload.Payload;
        Assert.Equal("charlie@example.com", createdUser.Email);
        Assert.Equal("charlieb", createdUser.Username);
        Assert.Equal("Developer", createdUser.Role);
        Assert.Equal(activeTenantId, createdUser.TenantId);
    }

    [Fact]
    public async Task CreateUser_ReturnsBadRequest_WhenEmailAlreadyExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User existingUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "Existing",
            LastName = "User",
            Email = "duplicate@example.com",
            Username = "existinguser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(existingUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        CreateUserRequest request = new()
        {
            FirstName = "New",
            LastName = "User",
            Email = "duplicate@example.com",
            Username = "newuser",
            Password = "Password123!",
            Role = "Member"
        };

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateUser(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Contains("duplicate@example.com", errorPayload.Message);
    }

    [Fact]
    public async Task CreateUser_ReturnsBadRequest_WhenUsernameAlreadyExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User existingUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "Existing",
            LastName = "User",
            Email = "unique@example.com",
            Username = "duplicate_username",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(existingUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        CreateUserRequest request = new()
        {
            FirstName = "New",
            LastName = "User",
            Email = "another@example.com",
            Username = "duplicate_username",
            Password = "Password123!",
            Role = "Member"
        };

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateUser(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Contains("duplicate_username", errorPayload.Message);
    }

    [Fact]
    public async Task CreateUser_ThrowsTenantContextMissingException_WhenTenantIdMissing()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateUserRequest request = new()
        {
            FirstName = "NoTenant",
            LastName = "User",
            Email = "notenant@example.com",
            Username = "notenantuser",
            Password = "Password123!",
            Role = "Member"
        };

        UsersController controller = new(dbContext);

        // Act & Assert
        await Assert.ThrowsAsync<TenantContextMissingException>(async () =>
        {
            await controller.CreateUser(request);
        });
    }

    // ==============================================
    // PUT: Update User Metadata
    // ==============================================
    [Fact]
    public async Task UpdateUser_ReturnsOk_WhenValidRequest()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User seedUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "OriginalFirst",
            LastName = "OriginalLast",
            Email = "update@example.com",
            Username = "updateuser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(seedUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UpdateUserRequest request = new()
        {
            FirstName = "UpdatedFirst",
            LastName = "UpdatedLast",
            MiddleName = "Middle",
            PhoneNumber = "+19998887777",
            AvatarUrl = "https://example.com/avatar.jpg"
        };

        UsersController controller = CreateController(dbContext, CreateClaimsPrincipal(seedUser.Id, "Member"));

        // Act
        IActionResult actionResult = await controller.UpdateUser(seedUser.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<UserResponse> responsePayload = Assert.IsType<ApiResponse<UserResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        UserResponse updatedUser = responsePayload.Payload;
        Assert.Equal("UpdatedFirst", updatedUser.FirstName);
        Assert.Equal("UpdatedLast", updatedUser.LastName);
        Assert.Equal("Middle", updatedUser.MiddleName);
        Assert.Equal("+19998887777", updatedUser.PhoneNumber);
        Assert.Equal("https://example.com/avatar.jpg", updatedUser.AvatarUrl);
    }

    [Fact]
    public async Task UpdateUser_ReturnsForbidden_WhenMemberUpdatesAnotherUser()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User seedUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "OriginalFirst",
            LastName = "OriginalLast",
            Email = "update@example.com",
            Username = "updateuser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(seedUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UpdateUserRequest request = new()
        {
            FirstName = "UpdatedFirst",
            LastName = "UpdatedLast"
        };

        Guid differentUserId = Guid.NewGuid();
        UsersController controller = CreateController(dbContext, CreateClaimsPrincipal(differentUserId, "Member"));

        // Act
        IActionResult actionResult = await controller.UpdateUser(seedUser.Id, request);

        // Assert
        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(objectResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("You do not have permission to update this user.", errorPayload.Message);
    }

    [Fact]
    public async Task UpdateUser_ReturnsOk_WhenAdminUpdatesAnotherUser()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User seedUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "OriginalFirst",
            LastName = "OriginalLast",
            Email = "update@example.com",
            Username = "updateuser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(seedUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UpdateUserRequest request = new()
        {
            FirstName = "AdminUpdatedFirst",
            LastName = "AdminUpdatedLast"
        };

        Guid adminUserId = Guid.NewGuid();
        UsersController controller = CreateController(dbContext, CreateClaimsPrincipal(adminUserId, "Admin"));

        // Act
        IActionResult actionResult = await controller.UpdateUser(seedUser.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<UserResponse> responsePayload = Assert.IsType<ApiResponse<UserResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        Assert.Equal("AdminUpdatedFirst", responsePayload.Payload.FirstName);
    }

    [Fact]
    public async Task UpdateUser_ReturnsNotFound_WhenUserDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        UpdateUserRequest request = new()
        {
            FirstName = "UpdatedFirst",
            LastName = "UpdatedLast"
        };

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.UpdateUser(Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("User not found", errorPayload.Message);
    }

    // ==============================================
    // PATCH: Update User Role
    // ==============================================
    [Fact]
    public async Task UpdateUserRole_ReturnsOk_WhenValidRequest()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User seedUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "RoleUser",
            LastName = "Test",
            Email = "roleuser@example.com",
            Username = "roleuser",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(seedUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UpdateUserRoleRequest request = new()
        {
            Role = "Admin"
        };

        UsersController controller = CreateController(dbContext, CreateClaimsPrincipal(Guid.NewGuid(), "Owner"));

        // Act
        IActionResult actionResult = await controller.UpdateUserRole(seedUser.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<UserResponse> responsePayload = Assert.IsType<ApiResponse<UserResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        UserResponse updatedUser = responsePayload.Payload;
        Assert.Equal("Admin", updatedUser.Role);
    }

    [Fact]
    public async Task UpdateUserRole_ReturnsNotFound_WhenUserDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        UpdateUserRoleRequest request = new()
        {
            Role = "Admin"
        };

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.UpdateUserRole(Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("User not found.", errorPayload.Message);
    }

    // ==============================================
    // DELETE: Soft Deactivate User
    // ==============================================
    [Fact]
    public async Task DeactivateUser_ReturnsOk_WhenUserExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        User seedUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "Deactivate",
            LastName = "Me",
            Email = "deactivate@example.com",
            Username = "deactivateme",
            PasswordHash = "hash",
            Role = "Member",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Users.AddAsync(seedUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.DeactivateUser(seedUser.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("was successfully Deactivated", responsePayload.Payload);

        User? databaseUser = await dbContext.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == seedUser.Id);
        Assert.NotNull(databaseUser);
        Assert.False(databaseUser.IsActive);
    }

    [Fact]
    public async Task DeactivateUser_ReturnsNotFound_WhenUserDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        UsersController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.DeactivateUser(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("User not found.", errorPayload.Message);
    }
}
