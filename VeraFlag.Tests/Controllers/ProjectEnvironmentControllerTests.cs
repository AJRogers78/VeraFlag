using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VeraFlag.Domain.Entities;
using VeraFlag.Domain.Exceptions;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class ProjectEnvironmentControllerTests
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

    [Fact]
    public async Task GetEnvironments_ReturnsOk_WithEnvironmentListAndSecretCount()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Core Service",
            Slug = "core-service",
            Description = "Core API Engine"
        };

        ProjectEnvironment env = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Staging",
            Slug = "staging"
        };

        EnvironmentSecret secret = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectEnvironmentId = env.Id,
            Key = "API_KEY",
            EncryptedValue = "SecretCipher"
        };

        dbContext.Projects.Add(project);
        dbContext.ProjectEnvironments.Add(env);
        dbContext.EnvironmentSecrets.Add(secret);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetEnvironments(project.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<List<ProjectEnvironmentResponse>> apiResponse = Assert.IsType<ApiResponse<List<ProjectEnvironmentResponse>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        List<ProjectEnvironmentResponse> payload = apiResponse.Payload;
        Assert.Single(payload);

        ProjectEnvironmentResponse envDto = payload.First();
        Assert.Equal("Staging", envDto.Name);
        Assert.Equal("staging", envDto.Slug);
        Assert.Equal(1, envDto.SecretCount);
    }

    [Fact]
    public async Task GetEnvironments_ReturnsNotFound_WhenProjectDoesNotExist()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid _) = CreateDbContext();
        ProjectEnvironmentController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetEnvironments(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Project not found.", errorResponse.Message);
    }

    [Fact]
    public async Task GetEnvironmentById_ReturnsOk_WhenEnvironmentExists()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Storefront",
            Slug = "storefront"
        };

        ProjectEnvironment env = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Production",
            Slug = "prod"
        };

        dbContext.Projects.Add(project);
        dbContext.ProjectEnvironments.Add(env);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetEnvironmentById(project.Id, env.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<ProjectEnvironmentResponse> apiResponse = Assert.IsType<ApiResponse<ProjectEnvironmentResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal(env.Id, apiResponse.Payload.Id);
        Assert.Equal("Production", apiResponse.Payload.Name);
    }

    [Fact]
    public async Task GetEnvironmentById_ReturnsNotFound_WhenEnvironmentDoesNotExist()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Storefront",
            Slug = "storefront"
        };

        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetEnvironmentById(project.Id, Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Environment not found.", errorResponse.Message);
    }

    [Fact]
    public async Task CreateEnvironment_ReturnsCreated_AndInitializesFlagEnvironmentValues()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Payments App",
            Slug = "payments-app"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Key = "use_stripe_v3",
            Name = "Use Stripe V3",
            Type = FlagType.Boolean
        };

        dbContext.Projects.Add(project);
        dbContext.FeatureFlags.Add(flag);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);
        CreateProjectEnvironmentRequest request = new()
        {
            Name = "QA",
            Slug = "qa"
        };

        // Act
        IActionResult result = await controller.CreateEnvironment(project.Id, request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(result);
        ApiResponse<ProjectEnvironmentResponse> apiResponse = Assert.IsType<ApiResponse<ProjectEnvironmentResponse>>(createdResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        ProjectEnvironmentResponse createdEnv = apiResponse.Payload;
        Assert.Equal("QA", createdEnv.Name);
        Assert.Equal("qa", createdEnv.Slug);

        // Verify FeatureFlagEnvironmentValue auto-creation
        List<FeatureFlagEnvironmentValue> flagValues = await dbContext.FeatureFlagEnvironmentValues
            .Where(fv => fv.ProjectEnvironmentId == createdEnv.Id)
            .ToListAsync();
        Assert.Single(flagValues);
        Assert.Equal(flag.Id, flagValues.First().FeatureFlagId);
        Assert.False(flagValues.First().IsEnabled);
    }

    [Fact]
    public async Task CreateEnvironment_ReturnsConflict_WhenSlugAlreadyExistsInProject()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Payments App",
            Slug = "payments-app"
        };

        ProjectEnvironment existingEnv = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Development",
            Slug = "dev"
        };

        dbContext.Projects.Add(project);
        dbContext.ProjectEnvironments.Add(existingEnv);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);
        CreateProjectEnvironmentRequest request = new()
        {
            Name = "Development Duplicate",
            Slug = "dev"
        };

        // Act
        IActionResult result = await controller.CreateEnvironment(project.Id, request);

        // Assert
        ConflictObjectResult conflictResult = Assert.IsType<ConflictObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(conflictResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Environment slug already exists for this project.", errorResponse.Message);
    }

    [Fact]
    public async Task UpdateEnvironment_ReturnsOk_WhenValidUpdate()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Mobile Backend",
            Slug = "mobile-backend"
        };

        ProjectEnvironment env = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Old Env Name",
            Slug = "old-env"
        };

        dbContext.Projects.Add(project);
        dbContext.ProjectEnvironments.Add(env);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);
        UpdateProjectEnvironmentRequest request = new()
        {
            Name = "New Env Name",
            Slug = "new-env"
        };

        // Act
        IActionResult result = await controller.UpdateEnvironment(project.Id, env.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<ProjectEnvironmentResponse> apiResponse = Assert.IsType<ApiResponse<ProjectEnvironmentResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal("New Env Name", apiResponse.Payload.Name);
        Assert.Equal("new-env", apiResponse.Payload.Slug);
    }

    [Fact]
    public async Task DeleteEnvironment_ReturnsOk_RemovesEnvironmentFromDatabase()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Mobile Backend",
            Slug = "mobile-backend"
        };

        ProjectEnvironment env = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Temporary Env",
            Slug = "temp-env"
        };

        dbContext.Projects.Add(project);
        dbContext.ProjectEnvironments.Add(env);
        await dbContext.SaveChangesAsync();

        ProjectEnvironmentController controller = new(dbContext);

        // Act
        IActionResult result = await controller.DeleteEnvironment(project.Id, env.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<string> apiResponse = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(apiResponse.Success);

        ProjectEnvironment? deletedEnv = await dbContext.ProjectEnvironments.FirstOrDefaultAsync(e => e.Id == env.Id);
        Assert.Null(deletedEnv);
    }

    [Fact]
    public async Task MultiTenantIsolation_TenantACannotAccessTenantBEnvironment()
    {
        // Arrange
        Guid tenantA = Guid.NewGuid();
        Guid tenantB = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantA);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        Project projectTenantB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            Name = "Tenant B Project",
            Slug = "tenant-b-project"
        };

        ProjectEnvironment envTenantB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            ProjectId = projectTenantB.Id,
            Name = "Tenant B Prod",
            Slug = "prod"
        };

        dbContext.Projects.Add(projectTenantB);
        dbContext.ProjectEnvironments.Add(envTenantB);
        await dbContext.SaveChangesWithoutGuardAsync();

        ProjectEnvironmentController controller = new(dbContext);

        // Act & Assert (Querying as Tenant A should return 404 NotFound)
        IActionResult getResult = await controller.GetEnvironments(projectTenantB.Id);
        Assert.IsType<NotFoundObjectResult>(getResult);

        IActionResult deleteResult = await controller.DeleteEnvironment(projectTenantB.Id, envTenantB.Id);
        Assert.IsType<NotFoundObjectResult>(deleteResult);
    }

    [Fact]
    public async Task MissingTenantContext_WriteOperation_ThrowsTenantContextMissingException()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        ProjectEnvironment env = new()
        {
            Id = Guid.NewGuid(),
            Name = "Unprotected Env",
            Slug = "unprotected-env"
        };

        dbContext.ProjectEnvironments.Add(env);

        // Act & Assert
        await Assert.ThrowsAsync<TenantContextMissingException>(async () =>
        {
            await dbContext.SaveChangesAsync();
        });
    }
}
