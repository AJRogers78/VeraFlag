using ToggleVault.Domain.Entities;
using ToggleVault.Infrastructure.Data;
using ToggleVault.Infrastructure.Interfaces;
using ToggleVault.WebApi.Controllers;
using ToggleVault.WebApi.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace ToggleVault.Tests.Controllers;

public class TenantControllerTests
{
    private static ToggleVaultDbContext CreateDbContext(Guid? activeTenantId)
    {
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ToggleVaultDbContext(options, tenantProviderMock.Object);
    }

    // ==============================================
    // GET: Get Current Tenant Organization Profile
    // ==============================================
    [Fact]
    public async Task GetTenantProfile_ReturnsOk_WithTenantDetailsAndCounts()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Tenant tenant = new()
        {
            Id = activeTenantId,
            OrganizationName = "Acme Corp",
            SubscriptionTier = "Enterprise",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        User user1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FirstName = "John",
            LastName = "Doe",
            Email = "john@acme.com",
            Username = "johndoe",
            PasswordHash = "hash"
        };

        Project project1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Acme Web",
            Slug = "acme-web"
        };

        await dbContext.Tenants.AddAsync(tenant);
        await dbContext.Users.AddAsync(user1);
        await dbContext.Projects.AddAsync(project1);
        await dbContext.SaveChangesWithoutGuardAsync();

        TenantController controller = new(dbContext, tenantProviderMock.Object);

        // Act
        IActionResult actionResult = await controller.GetTenantProfile();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<TenantResponse> responsePayload = Assert.IsType<ApiResponse<TenantResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        TenantResponse profile = responsePayload.Payload;
        Assert.Equal(activeTenantId, profile.Id);
        Assert.Equal("Acme Corp", profile.OrganizationName);
        Assert.Equal("Enterprise", profile.SubscriptionTier);
        Assert.Equal(1, profile.TotalUsers);
        Assert.Equal(1, profile.TotalProjects);
    }

    [Fact]
    public async Task GetTenantProfile_ReturnsBadRequest_WhenTenantContextMissingOrEmpty()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);

        // Act
        IActionResult actionResult = await controller.GetTenantProfile();

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Missing or invalid tenant context", errorPayload.Message);
    }

    [Fact]
    public async Task GetTenantProfile_ReturnsNotFound_WhenTenantDoesNotExistInDb()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);

        // Act
        IActionResult actionResult = await controller.GetTenantProfile();

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Tenant organization not found.", errorPayload.Message);
    }

    // ==============================================
    // PUT: Update Organization Details
    // ==============================================
    [Fact]
    public async Task UpdateTenant_ReturnsOk_WithUpdatedOrganizationName()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Tenant tenant = new()
        {
            Id = activeTenantId,
            OrganizationName = "Old Org Name",
            SubscriptionTier = "Pro",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Tenants.AddAsync(tenant);
        await dbContext.SaveChangesWithoutGuardAsync();

        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateTenantRequest request = new()
        {
            OrganizationName = "  New Acme Global  "
        };

        // Act
        IActionResult actionResult = await controller.UpdateTenant(request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<TenantResponse> responsePayload = Assert.IsType<ApiResponse<TenantResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        TenantResponse updatedTenant = responsePayload.Payload;
        Assert.Equal("New Acme Global", updatedTenant.OrganizationName);

        Tenant? dbTenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == activeTenantId);
        Assert.NotNull(dbTenant);
        Assert.Equal("New Acme Global", dbTenant.OrganizationName);
    }

    [Fact]
    public async Task UpdateTenant_ReturnsBadRequest_WhenTenantContextMissing()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateTenantRequest request = new() { OrganizationName = "Acme" };

        // Act
        IActionResult actionResult = await controller.UpdateTenant(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.Equal("Missing or invalid tenant context", errorPayload.Message);
    }

    [Fact]
    public async Task UpdateTenant_ReturnsNotFound_WhenTenantDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateTenantRequest request = new() { OrganizationName = "NonExistent" };

        // Act
        IActionResult actionResult = await controller.UpdateTenant(request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Tenant organization not found.", errorPayload.Message);
    }

    // =======================================================
    // PUT: Upgrade or Downgrade Subscription Tier
    // =======================================================
    [Fact]
    public async Task UpdateSubscription_ReturnsOk_WithSuccessMessage()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Tenant tenant = new()
        {
            Id = activeTenantId,
            OrganizationName = "Stark Tech",
            SubscriptionTier = "Free",
            IsActive = true
        };

        await dbContext.Tenants.AddAsync(tenant);
        await dbContext.SaveChangesWithoutGuardAsync();

        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateSubscriptionRequest request = new()
        {
            SubscriptionTier = " Enterprise "
        };

        // Act
        IActionResult actionResult = await controller.UpdateSubscription(request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("Enterprise", responsePayload.Payload);

        Tenant? dbTenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == activeTenantId);
        Assert.NotNull(dbTenant);
        Assert.Equal("Enterprise", dbTenant.SubscriptionTier);
    }

    [Fact]
    public async Task UpdateSubscription_ReturnsBadRequest_WhenTenantContextMissing()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateSubscriptionRequest request = new() { SubscriptionTier = "Pro" };

        // Act
        IActionResult actionResult = await controller.UpdateSubscription(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.Equal("Missing or invalid tenant context", errorPayload.Message);
    }

    [Fact]
    public async Task UpdateSubscription_ReturnsNotFound_WhenTenantDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);
        UpdateSubscriptionRequest request = new() { SubscriptionTier = "Pro" };

        // Act
        IActionResult actionResult = await controller.UpdateSubscription(request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Tenant organization not found", errorPayload.Message);
    }

    // =======================================================
    // POST: Public Registration / Tenant Signup
    // =======================================================
    [Fact]
    public async Task RegisterTenant_ReturnsCreatedAtAction_WithTenantUserAndApiKey()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);
        TenantController controller = new(dbContext, tenantProviderMock.Object);

        RegisterTenantRequest request = new()
        {
            OrganizationName = "  Wayne Enterprises  ",
            FirstName = "  Bruce  ",
            MiddleName = "  Thomas  ",
            LastName = "  Wayne  ",
            Email = "  BRUCE@WAYNE.COM  ",
            Username = "  BATMAN  ",
            Password = "SuperSecurePassword123!",
            PhoneNumber = "555-0199"
        };

        // Act
        IActionResult actionResult = await controller.RegisterTenant(request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<RegisterTenantResponse> responsePayload = Assert.IsType<ApiResponse<RegisterTenantResponse>>(createdResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        RegisterTenantResponse response = responsePayload.Payload;
        Assert.Equal("Wayne Enterprises", response.OrganizationName);
        Assert.Equal("Free", response.SubscriptionTier);
        Assert.StartsWith("tv_live_", response.RootApiKey);
        Assert.NotNull(response.OwnerUser);
        Assert.Equal("bruce@wayne.com", response.OwnerUser.Email);
        Assert.Equal("batman", response.OwnerUser.Username);
        Assert.Equal("Owner", response.OwnerUser.Role);

        // Verify entities in database ignoring query filters
        Tenant? dbTenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == response.TenantId);
        Assert.NotNull(dbTenant);
        Assert.Equal("Wayne Enterprises", dbTenant.OrganizationName);

        User? dbUser = await dbContext.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == response.OwnerUser.Id);
        Assert.NotNull(dbUser);
        Assert.Equal("bruce@wayne.com", dbUser.Email);

        ApiKey? dbApiKey = await dbContext.ApiKeys.IgnoreQueryFilters().FirstOrDefaultAsync(k => k.TenantId == response.TenantId);
        Assert.NotNull(dbApiKey);
        Assert.True(dbApiKey.IsActive);
    }

    [Fact]
    public async Task RegisterTenant_ReturnsBadRequest_WhenEmailAlreadyExistsGlobally()
    {
        // Arrange
        Guid existingTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(existingTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        User existingUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = existingTenantId,
            FirstName = "Clark",
            LastName = "Kent",
            Email = "clark@dailyplanet.com",
            Username = "superman",
            PasswordHash = "hash"
        };

        await dbContext.Users.AddAsync(existingUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        TenantController controller = new(dbContext, tenantProviderMock.Object);
        RegisterTenantRequest request = new()
        {
            OrganizationName = "Daily Planet",
            FirstName = "Clark",
            LastName = "Kent",
            Email = "CLARK@DAILYPLANET.COM",
            Username = "ckent",
            Password = "Password123"
        };

        // Act
        IActionResult actionResult = await controller.RegisterTenant(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Contains("clark@dailyplanet.com", errorPayload.Message);
        Assert.Contains("already registered", errorPayload.Message);
    }

    [Fact]
    public async Task RegisterTenant_ReturnsBadRequest_WhenUsernameAlreadyExistsGlobally()
    {
        // Arrange
        Guid existingTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(existingTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        User existingUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = existingTenantId,
            FirstName = "Diana",
            LastName = "Prince",
            Email = "diana@themyscira.gov",
            Username = "wonderwoman",
            PasswordHash = "hash"
        };

        await dbContext.Users.AddAsync(existingUser);
        await dbContext.SaveChangesWithoutGuardAsync();

        TenantController controller = new(dbContext, tenantProviderMock.Object);
        RegisterTenantRequest request = new()
        {
            OrganizationName = "Amazonian Defense",
            FirstName = "Diana",
            LastName = "Prince",
            Email = "new_diana@themyscira.gov",
            Username = "WONDERWOMAN",
            Password = "Password123"
        };

        // Act
        IActionResult actionResult = await controller.RegisterTenant(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Contains("wonderwoman", errorPayload.Message);
        Assert.Contains("already taken", errorPayload.Message);
    }
}
