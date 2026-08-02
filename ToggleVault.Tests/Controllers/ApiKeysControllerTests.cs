using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ToggleVault.Domain.Entities;
using ToggleVault.Domain.Exceptions;
using ToggleVault.Infrastructure.Data;
using ToggleVault.Infrastructure.Interfaces;
using ToggleVault.WebApi.Controllers;
using ToggleVault.WebApi.DTOs;
using Xunit;

namespace ToggleVault.Tests.Controllers;

public class ApiKeysControllerTests
{
    // ==============================================
    // GET: List All Active API Keys
    // ==============================================
    [Fact]
    public async Task GetApiKeys_ReturnsOk_WithPayloadForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        ApiKey key1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            KeyHash = "1234567890abcdef1234567890abcdef1234567890abcdef1234567890abcdef",
            Description = "Development Key",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        ApiKey key2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            KeyHash = "abcdef1234567890abcdef1234567890abcdef1234567890abcdef1234567890",
            Description = "Production Key",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.ApiKeys.AddRangeAsync(key1, key2);
        await dbContext.SaveChangesWithoutGuardAsync();

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetApiKeys();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ApiKeyResponse>> responsePayload = Assert.IsType<ApiResponse<List<ApiKeyResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        List<ApiKeyResponse> keys = responsePayload.Payload;
        Assert.Equal(2, keys.Count);
        Assert.Equal("12345678...", keys[0].KeyPrefix);
    }

    [Fact]
    public async Task GetApiKeys_EnforcesTenantIsolation()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        ApiKey keyTenantA = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            KeyHash = "1111111122222222333333334444444455555555666666667777777788888888",
            Description = "Tenant A Key",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        ApiKey keyTenantB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantBId,
            KeyHash = "9999999988888888777777776666666655555555444444443333333322222222",
            Description = "Tenant B Key",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.ApiKeys.AddRangeAsync(keyTenantA, keyTenantB);
        await dbContext.SaveChangesWithoutGuardAsync();

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetApiKeys();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ApiKeyResponse>> responsePayload = Assert.IsType<ApiResponse<List<ApiKeyResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ApiKeyResponse> keys = responsePayload.Payload;
        Assert.Single(keys);
        Assert.Equal(keyTenantA.Id, keys[0].Id);
    }

    // ==============================================
    // POST: Generate New API Key
    // ==============================================
    [Fact]
    public async Task CreateApiKey_ReturnsCreated_WhenValidRequestWithoutEnvironment()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateApiKeyRequest request = new()
        {
            Description = "CI/CD Integration Key",
            ExpirationDays = 30
        };

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateApiKey(request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<CreateApiKeyResponse> responsePayload = Assert.IsType<ApiResponse<CreateApiKeyResponse>>(createdResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        CreateApiKeyResponse createPayload = responsePayload.Payload;
        Assert.StartsWith("tv_live_", createPayload.RawApiKey);
        Assert.Equal("CI/CD Integration Key", createPayload.KeyInfo.Description);
        Assert.NotNull(createPayload.KeyInfo.ExpiresAt);
    }

    [Fact]
    public async Task CreateApiKey_ReturnsCreated_WhenValidRequestWithExistingEnvironment()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Core API",
            Slug = "core-api",
            Description = "Core API Project",
            CreatedAt = DateTime.UtcNow
        };

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Name = "Production",
            Slug = "production",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        CreateApiKeyRequest request = new()
        {
            Description = "Production Server Key",
            ProjectEnvironmentId = environment.Id
        };

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateApiKey(request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<CreateApiKeyResponse> responsePayload = Assert.IsType<ApiResponse<CreateApiKeyResponse>>(createdResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        CreateApiKeyResponse createPayload = responsePayload.Payload;
        Assert.Equal(environment.Id, createPayload.KeyInfo.ProjectEnvironmentId);
    }

    [Fact]
    public async Task CreateApiKey_ReturnsBadRequest_WhenEnvironmentDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateApiKeyRequest request = new()
        {
            Description = "Invalid Key",
            ProjectEnvironmentId = Guid.NewGuid()
        };

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateApiKey(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Specified Projecct Environment does not exist.", errorPayload.Message);
    }

    [Fact]
    public async Task CreateApiKey_ThrowsTenantContextMissingException_WhenTenantIdMissing()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateApiKeyRequest request = new()
        {
            Description = "No Tenant Key"
        };

        ApiKeysController controller = new(dbContext);

        // Act & Assert
        await Assert.ThrowsAsync<TenantContextMissingException>(async () =>
        {
            await controller.CreateApiKey(request);
        });
    }

    // ==============================================
    // DELETE: Revoke API Key
    // ==============================================
    [Fact]
    public async Task DeleteApiKey_ReturnsOk_WhenKeyExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        ApiKey key = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            KeyHash = "1234567890abcdef1234567890abcdef1234567890abcdef1234567890abcdef",
            Description = "Key To Revoke",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.ApiKeys.AddAsync(key);
        await dbContext.SaveChangesWithoutGuardAsync();

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.DeleteApiKey(key.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("was revoked successfully", responsePayload.Payload);

        ApiKey? databaseKey = await dbContext.ApiKeys.FirstOrDefaultAsync(k => k.Id == key.Id);
        Assert.NotNull(databaseKey);
        Assert.False(databaseKey.IsActive);
    }

    [Fact]
    public async Task DeleteApiKey_ReturnsNotFound_WhenKeyDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        ApiKeysController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.DeleteApiKey(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("API Key not found.", errorPayload.Message);
    }
}
