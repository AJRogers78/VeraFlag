using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using VeraFlag.WebApi.Hubs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class FeatureFlagControllerTests
{
    private static VeraFlagDbContext CreateDbContext(Guid? activeTenantId)
    {
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new VeraFlagDbContext(options, tenantProviderMock.Object);
    }

    private static (Mock<IHubContext<FlagHub, IFlagUpdateClient>> HubContextMock, Mock<IFlagUpdateClient> ClientMock) CreateHubContextMock()
    {
        Mock<IHubContext<FlagHub, IFlagUpdateClient>> hubContextMock = new();
        Mock<IHubClients<IFlagUpdateClient>> mockClients = new();
        Mock<IFlagUpdateClient> mockClient = new();

        hubContextMock
            .Setup(x => x.Clients)
            .Returns(mockClients.Object);

        mockClients
            .Setup(x => x.Group(It.IsAny<string>()))
            .Returns(mockClient.Object);

        return (hubContextMock, mockClient);
    }

    private static FeatureFlagsController CreateController(
        VeraFlagDbContext dbContext,
        IHubContext<FlagHub, IFlagUpdateClient>? hubContext = null)
    {
        IHubContext<FlagHub, IFlagUpdateClient> resolvedHubContext = hubContext ?? CreateHubContextMock().HubContextMock.Object;
        return new FeatureFlagsController(dbContext, resolvedHubContext);
    }

    // ===============================================
    // GET: List All Flags for a Project
    // ===============================================
    [Fact]
    public async Task GetFlags_ReturnsOk_WithFlagsForProject()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Mobile App",
            Slug = "mobile-app",
            FeatureFlags =
            [
                new FeatureFlag
                {
                    Id = Guid.NewGuid(),
                    TenantId = activeTenantId,
                    Key = "new_ui",
                    Name = "New UI Flag",
                    Description = "Enables redesigned UI",
                    Type = FlagType.Boolean,
                    CreatedAt = DateTime.UtcNow
                },
                new FeatureFlag
                {
                    Id = Guid.NewGuid(),
                    TenantId = activeTenantId,
                    Key = "banner_text",
                    Name = "Banner Text",
                    Description = "Custom banner string",
                    Type = FlagType.String,
                    CreatedAt = DateTime.UtcNow
                }
            ]
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.GetFlags(project.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<FeatureFlagResponse>> responsePayload = Assert.IsType<ApiResponse<List<FeatureFlagResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        List<FeatureFlagResponse> flags = responsePayload.Payload;
        Assert.Equal(2, flags.Count);
        Assert.Contains(flags, f => f.Key == "new_ui" && f.Type == FlagType.Boolean);
        Assert.Contains(flags, f => f.Key == "banner_text" && f.Type == FlagType.String);
    }

    [Fact]
    public async Task GetFlags_ReturnsNotFound_WhenProjectDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.GetFlags(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Project not found.", errorPayload.Message);
    }

    [Fact]
    public async Task GetFlags_EnforcesTenantIsolation()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid foreignTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project foreignProject = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Name = "Foreign Project",
            Slug = "foreign-project"
        };

        await dbContext.Projects.AddAsync(foreignProject);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.GetFlags(foreignProject.Id);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
    }

    // ===============================================
    // GET: Single Flag By ID
    // ===============================================
    [Fact]
    public async Task GetFlagById_ReturnsOk_WhenFlagExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Guid flagId = Guid.NewGuid();
        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Web Dashboard",
            Slug = "web-dashboard"
        };

        FeatureFlag flag = new()
        {
            Id = flagId,
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "beta_dashboard",
            Name = "Beta Dashboard",
            Description = "Enables beta features",
            Type = FlagType.Boolean,
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.GetFlagById(project.Id, flagId);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<FeatureFlagResponse> responsePayload = Assert.IsType<ApiResponse<FeatureFlagResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        FeatureFlagResponse response = responsePayload.Payload;
        Assert.Equal(flagId, response.Id);
        Assert.Equal("beta_dashboard", response.Key);
    }

    [Fact]
    public async Task GetFlagById_ReturnsNotFound_WhenFlagDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.GetFlagById(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Feature Flag not found.", errorPayload.Message);
    }

    // ===============================================
    // POST: Create Feature Flag
    // ===============================================
    [Fact]
    public async Task CreateFlag_ReturnsCreatedAtAction_AndInitializesEnvironmentValues()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Core API",
            Slug = "core-api",
            Environments =
            [
                new ProjectEnvironment { Id = Guid.NewGuid(), TenantId = activeTenantId, Name = "Staging", Slug = "staging" },
                new ProjectEnvironment { Id = Guid.NewGuid(), TenantId = activeTenantId, Name = "Production", Slug = "production" }
            ]
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        CreateFeatureFlagRequest request = new()
        {
            Key = "  USE_V2_CHECKOUT  ",
            Name = "Use V2 Checkout",
            Description = "Enable checkout v2",
            Type = FlagType.Boolean
        };

        // Act
        IActionResult actionResult = await controller.CreateFlag(project.Id, request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<FeatureFlagResponse> responsePayload = Assert.IsType<ApiResponse<FeatureFlagResponse>>(createdResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        FeatureFlagResponse createdFlag = responsePayload.Payload;
        Assert.Equal("use_v2_checkout", createdFlag.Key);
        Assert.Equal(2, createdFlag.EnvironmentValues.Count);

        FeatureFlag? dbFlag = await dbContext.FeatureFlags
            .Include(f => f.EnvironmentValues)
            .FirstOrDefaultAsync(f => f.Id == createdFlag.Id);
        Assert.NotNull(dbFlag);
        Assert.Equal(2, dbFlag.EnvironmentValues.Count);
        Assert.All(dbFlag.EnvironmentValues, envVal => Assert.False(envVal.IsEnabled));
    }

    [Fact]
    public async Task CreateFlag_ReturnsBadRequest_WhenKeyAlreadyExistsInProject()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Core API",
            Slug = "core-api"
        };

        FeatureFlag existingFlag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "existing_flag",
            Name = "Existing Flag"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.FeatureFlags.AddAsync(existingFlag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        CreateFeatureFlagRequest request = new()
        {
            Key = "EXISTING_FLAG",
            Name = "Duplicate Key Flag"
        };

        // Act
        IActionResult actionResult = await controller.CreateFlag(project.Id, request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Contains("already exists", errorPayload.Message);
    }

    [Fact]
    public async Task CreateFlag_ReturnsNotFound_WhenProjectDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        CreateFeatureFlagRequest request = new()
        {
            Key = "new_flag",
            Name = "New Flag"
        };

        // Act
        IActionResult actionResult = await controller.CreateFlag(Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Project not found.", errorPayload.Message);
    }

    [Fact]
    public async Task CreateFlag_ReturnsNotFound_WhenTenantContextNotProvided()
    {
        // Arrange
        VeraFlagDbContext dbContext = CreateDbContext(null); // Blank tenant context

        Guid projectId = Guid.NewGuid();
        Project project = new()
        {
            Id = projectId,
            TenantId = Guid.NewGuid(),
            Name = "Core API",
            Slug = "core-api"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        CreateFeatureFlagRequest request = new()
        {
            Key = "new_flag",
            Name = "New Flag"
        };

        // Act
        IActionResult actionResult = await controller.CreateFlag(projectId, request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
    }

    // ===============================================
    // PUT: Update Feature Flag
    // ===============================================
    [Fact]
    public async Task UpdateFlag_ReturnsOk_WhenFlagExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Guid flagId = Guid.NewGuid();
        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Payment Service",
            Slug = "payment-service"
        };

        FeatureFlag flag = new()
        {
            Id = flagId,
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "stripe_integration",
            Name = "Old Name",
            Description = "Old Description",
            Type = FlagType.Boolean
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        UpdateFeatureFlagRequest request = new()
        {
            Name = "Updated Stripe Integration",
            Description = "Updated Description",
            Type = FlagType.Json
        };

        // Act
        IActionResult actionResult = await controller.UpdateFlag(project.Id, flagId, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<FeatureFlagResponse> responsePayload = Assert.IsType<ApiResponse<FeatureFlagResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        FeatureFlagResponse updatedFlag = responsePayload.Payload;
        Assert.Equal("Updated Stripe Integration", updatedFlag.Name);
        Assert.Equal("Updated Description", updatedFlag.Description);
        Assert.Equal(FlagType.Json, updatedFlag.Type);
    }

    [Fact]
    public async Task UpdateFlag_ReturnsNotFound_WhenFlagDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        UpdateFeatureFlagRequest request = new()
        {
            Name = "Updated Name",
            Description = "Updated Description",
            Type = FlagType.Boolean
        };

        // Act
        IActionResult actionResult = await controller.UpdateFlag(Guid.NewGuid(), Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Feature Flag not found.", errorPayload.Message);
    }

    // ===============================================
    // PUT: Toggle / Set Environment Flag Value
    // ===============================================
    [Fact]
    public async Task SetEnvironmentFlagValue_UpdatesExistingEnvironmentValue_ReturnsOk()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "E-Commerce",
            Slug = "e-commerce"
        };

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Name = "Production",
            Slug = "production"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "dark_mode",
            Name = "Dark Mode"
        };

        FeatureFlagEnvironmentValue envValue = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            FeatureFlagId = flag.Id,
            ProjectEnvironmentId = environment.Id,
            IsEnabled = false,
            Value = "false",
            TargetRulesJson = "[]"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.FeatureFlagEnvironmentValues.AddAsync(envValue);
        await dbContext.SaveChangesWithoutGuardAsync();

        (Mock<IHubContext<FlagHub, IFlagUpdateClient>> hubContextMock, Mock<IFlagUpdateClient> clientMock) = CreateHubContextMock();
        FeatureFlagsController controller = CreateController(dbContext, hubContextMock.Object);
        SetEnvironmentFlagValueRequest request = new()
        {
            IsEnabled = true,
            Value = "true",
            TargetRulesJson = "[{\"rule\":\"beta-users\"}]"
        };

        // Act
        IActionResult actionResult = await controller.SetEnvironmentFlagValue(project.Id, flag.Id, environment.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("Updated for environment", responsePayload.Payload);

        FeatureFlagEnvironmentValue? dbValue = await dbContext.FeatureFlagEnvironmentValues
            .FirstOrDefaultAsync(v => v.Id == envValue.Id);
        Assert.NotNull(dbValue);
        Assert.True(dbValue.IsEnabled);
        Assert.Equal("true", dbValue.Value);
        Assert.Equal("[{\"rule\":\"beta-users\"}]", dbValue.TargetRulesJson);

        clientMock.Verify(c => c.OnFlagUpdated(
            environment.Id,
            flag.Key,
            true,
            "true"
        ), Times.Once);
    }

    [Fact]
    public async Task SetEnvironmentFlagValue_InsertsMissingEnvironmentValue_ReturnsOk()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "E-Commerce",
            Slug = "e-commerce"
        };

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Name = "Staging",
            Slug = "staging"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "new_checkout",
            Name = "New Checkout"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        SetEnvironmentFlagValueRequest request = new()
        {
            IsEnabled = true,
            Value = "enabled",
            TargetRulesJson = "[]"
        };

        // Act
        IActionResult actionResult = await controller.SetEnvironmentFlagValue(project.Id, flag.Id, environment.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);

        FeatureFlagEnvironmentValue? dbValue = await dbContext.FeatureFlagEnvironmentValues
            .FirstOrDefaultAsync(v => v.FeatureFlagId == flag.Id && v.ProjectEnvironmentId == environment.Id);
        Assert.NotNull(dbValue);
        Assert.True(dbValue.IsEnabled);
        Assert.Equal("enabled", dbValue.Value);
    }

    [Fact]
    public async Task SetEnvironmentFlagValue_ReturnsNotFound_WhenFlagDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        SetEnvironmentFlagValueRequest request = new()
        {
            IsEnabled = true,
            Value = "true"
        };

        // Act
        IActionResult actionResult = await controller.SetEnvironmentFlagValue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Feature Flag not found.", errorPayload.Message);
    }

    [Fact]
    public async Task SetEnvironmentFlagValue_ReturnsNotFound_WhenEnvironmentDoesNotExistInProject()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Analytics",
            Slug = "analytics"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "v2_analytics",
            Name = "V2 Analytics"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);
        SetEnvironmentFlagValueRequest request = new()
        {
            IsEnabled = true,
            Value = "true"
        };

        // Act
        IActionResult actionResult = await controller.SetEnvironmentFlagValue(project.Id, flag.Id, Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Environment not found in this project.", errorPayload.Message);
    }

    // ============================================
    // DELETE: Delete Flag
    // ============================================
    [Fact]
    public async Task DeleteFlag_ReturnsOk_WhenFlagExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Marketing Site",
            Slug = "marketing-site"
        };

        FeatureFlag flag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectId = project.Id,
            Key = "hero_banner_v2",
            Name = "Hero Banner V2"
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.FeatureFlags.AddAsync(flag);
        await dbContext.SaveChangesWithoutGuardAsync();

        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.DeleteFlag(project.Id, flag.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("hero_banner_v2", responsePayload.Payload);

        FeatureFlag? dbFlag = await dbContext.FeatureFlags.FirstOrDefaultAsync(f => f.Id == flag.Id);
        Assert.Null(dbFlag);
    }

    [Fact]
    public async Task DeleteFlag_ReturnsNotFound_WhenFlagDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        FeatureFlagsController controller = CreateController(dbContext);

        // Act
        IActionResult actionResult = await controller.DeleteFlag(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Feature Flag not found.", errorPayload.Message);
    }
}
