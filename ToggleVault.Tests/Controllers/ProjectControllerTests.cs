using ToggleVault.Domain.Entities;
using ToggleVault.Domain.Exceptions;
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

public class ProjectsControllerTests
{
    // =====================================
    // GET: App Projects
    // =====================================
    [Fact]
    public async Task GetAllProjects_ReturnsOk_WithPayloadForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Project project1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Project One",
            Slug = "project-one",
            Description = "Description for Project One",
            CreatedAt = DateTime.UtcNow
        };

        Project project2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Project Two",
            Slug = "project-two",
            Description = "Description for Project Two",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddRangeAsync(project1, project2);
        await dbContext.SaveChangesWithoutGuardAsync();

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetProjects();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProjectResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProjectResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProjectResponse> projects = responsePayload.Payload;
        Assert.Equal(2, projects.Count);
        Assert.All(projects, p => Assert.True(p.Id == project1.Id || p.Id == project2.Id));
    }

    [Fact]
    public async Task GetAllProjects_EnforcesTenantIsolation()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();
        Guid tenantCId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantBId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Project projectA = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            Name = "Project A",
            Slug = "project-a",
            Description = "Description for Project A",
            CreatedAt = DateTime.UtcNow
        };

        Project projectB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantBId,
            Name = "Project B",
            Slug = "project-b",
            Description = "Description for Project B",
            CreatedAt = DateTime.UtcNow
        };

        Project projectC = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantCId,
            Name = "Project C",
            Slug = "project-c",
            Description = "Description for Project C",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddRangeAsync(projectA, projectB, projectC);
        await dbContext.SaveChangesWithoutGuardAsync();

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetProjects();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProjectResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProjectResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProjectResponse> projects = responsePayload.Payload;
        Assert.Single(projects);
        Assert.All(projects, p => Assert.True(p.Id == projectB.Id));
    }

    // =====================================
    // GET: Project By ID
    // =====================================
    [Fact]
    public async Task GetProjectById_ReturnsProject_WhenFoundForActiveTenant() 
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Project project1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Project One",
            Slug = "project-one",
            Description = "Description for Project One",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddAsync(project1);
        await dbContext.SaveChangesWithoutGuardAsync();

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetProjectById(project1.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<ProjectResponse> responsePayload = Assert.IsType<ApiResponse<ProjectResponse>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        ProjectResponse project = responsePayload.Payload;
        Assert.Equal(project1.Id, project.Id);
    }

    [Fact]
    public async Task GetProjectById_ReturnsNotFound_WhenProjectDoesNotExist() 
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetProjectById(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse responsePayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(responsePayload.Success);
        Assert.Equal("Project not found.", responsePayload.Message);
    }

    [Fact]
    public async Task GetProjectById_ReturnsNotFound_WhenProjectDoesNotExistForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid otherTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            Name = "Project One",
            Slug = "project-one",
            Description = "Description for Project One",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.SaveChangesWithoutGuardAsync();

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.GetProjectById(project.Id);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse responsePayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(responsePayload.Success);
        Assert.Equal("Project not found.", responsePayload.Message);
    }

    // =====================================
    // POST: Create Project
    // =====================================
    [Fact]
    public async Task CreateProject_ReturnsCreated_WhenValidRequest() 
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        CreateProjectRequest request = new() 
        {
            Name = "New Project",
            Slug = "new-project",
            Description = "Description for New Project",
            Environments = 
            [ 
                new() { Name = "Development", Slug = "development" },
                new() { Name = "Production", Slug = "production" }
            ],
            FeatureFlags = 
            [ 
                new() { Name = "Feature One", Key = "feature-one", Type = FlagType.Boolean, Description = "Description for Feature One" },
                new() { Name = "Feature Two", Key = "feature-two", Type = FlagType.Boolean, Description = "Description for Feature Two" }
            ]
        };

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateProject(request);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<ProjectResponse> responsePayload = Assert.IsType<ApiResponse<ProjectResponse>>(createdResult.Value);
        Assert.NotNull(responsePayload.Payload);
        ProjectResponse project = responsePayload.Payload;
        Assert.Equal(request.Name, project.Name);
        Assert.Equal(request.Slug, project.Slug);
        Assert.Equal(request.Description, project.Description);
        Assert.Equal(request.Environments.Count, project.Environments.Count);
        Assert.Equal(request.FeatureFlags.Count, project.FeatureFlags.Count);
    }

    [Fact]
    public async Task CreateProject_ReturnsBadRequest_WhenSlugExists()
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
            Name = "Existing Project",
            Slug = "existing-project",
            Description = "Description for Existing Project",
            CreatedAt = DateTime.UtcNow
        };

        await dbContext.Projects.AddAsync(project);
        await dbContext.SaveChangesWithoutGuardAsync();

        CreateProjectRequest request = new() 
        {
            Name = "New Project",
            Slug = "existing-project",
            Description = "Description for New Project",
            Environments = 
            [ 
                new() { Name = "Development", Slug = "development" },
                new() { Name = "Production", Slug = "production" }
            ],
            FeatureFlags = 
            [ 
                new() { Name = "Feature One", Key = "feature-one", Type = FlagType.Boolean, Description = "Description for Feature One" },
                new() { Name = "Feature Two", Key = "feature-two", Type = FlagType.Boolean, Description = "Description for Feature Two" }
            ]
        };

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.CreateProject(request);

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        ApiErrorResponse responsePayload = Assert.IsType<ApiErrorResponse>(badRequestResult.Value);
        Assert.False(responsePayload.Success);
        Assert.Equal("A project with slug 'existing-project' already exists.", responsePayload.Message);
    }

    // =====================================
    // PUT: Update Project
    // =====================================
    [Fact]
    public async Task UpdateProject_ReturnsOk_WhenValidRequest()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        Guid projectId = Guid.NewGuid();
        Project seedProject = new() 
        {
            Id = projectId,
            TenantId = activeTenantId,
            Name = "Existing Project",
            Slug = "existing-project",
            Description = "Description for Existing Project",
            CreatedAt = DateTime.UtcNow
        };

        using (ToggleVaultDbContext arrangeDbContext = new(options, tenantProviderMock.Object))
        {
            await arrangeDbContext.Projects.AddAsync(seedProject);
            await arrangeDbContext.SaveChangesWithoutGuardAsync();
        }

        ToggleVaultDbContext actDbContext = new(options, tenantProviderMock.Object);

        UpdateProjectRequest request = new() 
        {
            Name = "Updated Project",
            Description = "Updated Description",
            Environments = 
            [ 
                new() { Name = "Development", Slug = "development" },
                new() { Name = "Production", Slug = "production" }
            ],
            FeatureFlags = 
            [ 
                new() { Name = "Feature One", Key = "feature-one", Type = FlagType.Boolean, Description = "Description for Feature One" },
                new() { Name = "Feature Two", Key = "feature-two", Type = FlagType.Boolean, Description = "Description for Feature Two" }
            ]
        };

        ProjectsController controller = new(actDbContext);

        // Act
        IActionResult actionResult = await controller.UpdateProject(projectId, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<ProjectResponse> responsePayload = Assert.IsType<ApiResponse<ProjectResponse>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        ProjectResponse updatedProject = responsePayload.Payload;
        Assert.Equal(request.Name, updatedProject.Name);
        Assert.Equal(request.Description, updatedProject.Description);
        Assert.Equal(request.Environments.Count, updatedProject.Environments.Count);
        Assert.Equal(request.FeatureFlags.Count, updatedProject.FeatureFlags.Count);
    }

    [Fact]
    public async Task UpdateProject_ReturnsNotFound_WhenProjectDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        ToggleVaultDbContext dbContext = new(options, tenantProviderMock.Object);

        UpdateProjectRequest request = new() 
        {
            Name = "Updated Project",
            Description = "Updated Description",
            Environments = 
            [ 
                new() { Name = "Development", Slug = "development" },
                new() { Name = "Production", Slug = "production" }
            ],
            FeatureFlags = 
            [ 
                new() { Name = "Feature One", Key = "feature-one", Type = FlagType.Boolean, Description = "Description for Feature One" },
                new() { Name = "Feature Two", Key = "feature-two", Type = FlagType.Boolean, Description = "Description for Feature Two" }
            ]
        };

        ProjectsController controller = new(dbContext);

        // Act
        IActionResult actionResult = await controller.UpdateProject(Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse responsePayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(responsePayload.Success);
        Assert.Equal("Project not found.", responsePayload.Message);
    }

    [Fact]
    public async Task DeleteProject_ReturnsDeleted_WhenProjectExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<ToggleVaultDbContext> options = new DbContextOptionsBuilder<ToggleVaultDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        // Seed
        using (ToggleVaultDbContext seedContext = new(options, tenantProviderMock.Object))
        {

            Project project = new()
            {
                Id = Guid.NewGuid(),
                TenantId = activeTenantId,
                Name = "Project One",
                Slug = "project-one",
                Description = "Description for Project One",
                CreatedAt = DateTime.UtcNow
            };

            await seedContext.Projects.AddAsync(project);
            await seedContext.SaveChangesAsync();
        }

        // Act
        using ToggleVaultDbContext testContext = new(options, tenantProviderMock.Object);
        ProjectsController controller = new(testContext);

        // Get seeded projectId
        Project? seededProject = await testContext.Projects.FirstOrDefaultAsync();
        Assert.NotNull(seededProject);

        IActionResult actionResult = await controller.DeleteProject(seededProject.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Equal($"Project '{seededProject.Name}' ({seededProject.Id}) was successfully deleted.", responsePayload.Payload);
    }
}