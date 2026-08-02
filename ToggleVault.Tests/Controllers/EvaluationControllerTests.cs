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

public class EvaluationControllerTests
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
    // GET: Evaluate All Flags for an Environment
    // ==============================================
    [Fact]
    public async Task EvaluateEnvironmentFlags_ReturnsOk_WithAllEvaluatedFlags()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        ToggleVaultDbContext dbContext = CreateDbContext(activeTenantId);

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        FeatureFlag flag1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Key = "new_checkout",
            Name = "New Checkout",
            Type = FlagType.Boolean
        };

        FeatureFlag flag2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Key = "max_upload_mb",
            Name = "Max Upload Size MB",
            Type = FlagType.String
        };

        FeatureFlagEnvironmentValue envVal1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FeatureFlagId = flag1.Id,
            FeatureFlag = flag1,
            ProjectEnvironmentId = environment.Id,
            IsEnabled = true,
            Value = "true"
        };

        FeatureFlagEnvironmentValue envVal2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FeatureFlagId = flag2.Id,
            FeatureFlag = flag2,
            ProjectEnvironmentId = environment.Id,
            IsEnabled = true,
            Value = "50"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.FeatureFlags.AddRangeAsync(flag1, flag2);
        await dbContext.FeatureFlagEnvironmentValues.AddRangeAsync(envVal1, envVal2);
        await dbContext.SaveChangesWithoutGuardAsync();

        EvaluationController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.EvaluateEnvironmentFlags(environment.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<FlagEvaluationResponse>> responsePayload = Assert.IsType<ApiResponse<List<FlagEvaluationResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        List<FlagEvaluationResponse> evaluations = responsePayload.Payload;
        Assert.Equal(2, evaluations.Count);

        FlagEvaluationResponse eval1 = Assert.Single(evaluations, e => e.Key == "new_checkout");
        Assert.True(eval1.IsEnabled);
        Assert.Equal("true", eval1.Value);
        Assert.Equal(FlagType.Boolean, eval1.Type);

        FlagEvaluationResponse eval2 = Assert.Single(evaluations, e => e.Key == "max_upload_mb");
        Assert.True(eval2.IsEnabled);
        Assert.Equal("50", eval2.Value);
        Assert.Equal(FlagType.String, eval2.Type);
    }

    [Fact]
    public async Task EvaluateEnvironmentFlags_ReturnsOk_WithEmptyList_WhenNoFlagsExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        ToggleVaultDbContext dbContext = CreateDbContext(activeTenantId);
        EvaluationController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.EvaluateEnvironmentFlags(Guid.NewGuid());

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<FlagEvaluationResponse>> responsePayload = Assert.IsType<ApiResponse<List<FlagEvaluationResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        Assert.Empty(responsePayload.Payload);
    }

    [Fact]
    public async Task EvaluateEnvironmentFlags_EnforcesTenantIsolation()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid foreignTenantId = Guid.NewGuid();
        ToggleVaultDbContext dbContext = CreateDbContext(activeTenantId);

        ProjectEnvironment foreignEnv = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Name = "Foreign Staging",
            Slug = "foreign-staging"
        };

        FeatureFlag foreignFlag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Key = "foreign_flag",
            Name = "Foreign Flag"
        };

        FeatureFlagEnvironmentValue foreignEnvValue = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            FeatureFlagId = foreignFlag.Id,
            FeatureFlag = foreignFlag,
            ProjectEnvironmentId = foreignEnv.Id,
            IsEnabled = true,
            Value = "true"
        };

        await dbContext.ProjectEnvironments.AddAsync(foreignEnv);
        await dbContext.FeatureFlags.AddAsync(foreignFlag);
        await dbContext.FeatureFlagEnvironmentValues.AddAsync(foreignEnvValue);
        await dbContext.SaveChangesWithoutGuardAsync();

        EvaluationController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.EvaluateEnvironmentFlags(foreignEnv.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<FlagEvaluationResponse>> responsePayload = Assert.IsType<ApiResponse<List<FlagEvaluationResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        Assert.Empty(responsePayload.Payload);
    }

    // ===================================================
    // GET: Evaluate Single Flag by Key
    // ===================================================
    [Fact]
    public async Task EvaluateSingleFlag_ReturnsOk_WhenFlagExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        ToggleVaultDbContext dbContext = CreateDbContext(activeTenantId);

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Key = "ai_features_enabled",
            Name = "AI Features Enabled",
            Type = FlagType.Boolean
        };

        FeatureFlagEnvironmentValue envValue = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FeatureFlagId = flag.Id,
            FeatureFlag = flag,
            ProjectEnvironmentId = environment.Id,
            IsEnabled = true,
            Value = "true"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.FeatureFlagEnvironmentValues.AddAsync(envValue);
        await dbContext.SaveChangesWithoutGuardAsync();

        EvaluationController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.EvaluateSingleFlag(environment.Id, "  AI_FEATURES_ENABLED  ");

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<FlagEvaluationResponse> responsePayload = Assert.IsType<ApiResponse<FlagEvaluationResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        FlagEvaluationResponse evaluation = responsePayload.Payload;
        Assert.Equal("ai_features_enabled", evaluation.Key);
        Assert.True(evaluation.IsEnabled);
        Assert.Equal("true", evaluation.Value);
        Assert.Equal(FlagType.Boolean, evaluation.Type);
    }

    [Fact]
    public async Task EvaluateSingleFlag_ReturnsNotFound_WhenFlagDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        ToggleVaultDbContext dbContext = CreateDbContext(activeTenantId);
        EvaluationController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.EvaluateSingleFlag(Guid.NewGuid(), "missing_flag_key");

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Flag 'missing_flag_key' not found in specified environment.", errorPayload.Message);
    }
}
