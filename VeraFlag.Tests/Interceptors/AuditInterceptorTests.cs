using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interceptors;
using VeraFlag.Infrastructure.Interfaces;
using Xunit;

namespace VeraFlag.Tests.Interceptors;

public class AuditInterceptorTests
{
    private static (VeraFlagDbContext DbContext, Guid TenantId) CreateDbContextWithAuditInterceptor(string? httpUser = "TestUser")
    {
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        Mock<IHttpContextAccessor> httpContextAccessorMock = new();
        DefaultHttpContext httpContext = new();
        if (httpUser is not null)
        {
            System.Security.Claims.ClaimsIdentity identity = new(new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, httpUser)
            }, "TestAuth");
            httpContext.User = new System.Security.Claims.ClaimsPrincipal(identity);
        }
        httpContextAccessorMock.Setup(h => h.HttpContext).Returns(httpContext);

        AuditInterceptor interceptor = new(httpContextAccessorMock.Object, tenantProviderMock.Object);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;

        VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);
        return (dbContext, activeTenantId);
    }

    [Fact]
    public async Task SaveChangesAsyncAddedAuditableEntityCreatesAuditLogEntry()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContextWithAuditInterceptor("AdminUser");

        Project newProject = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "VeraFlag Admin",
            Slug = "veraflag-admin",
            Description = "Feature Flag Management Console"
        };

        // Act
        dbContext.Projects.Add(newProject);
        int result = await dbContext.SaveChangesAsync();

        // Assert
        Assert.True(result > 0);
        List<AuditLogs> auditLogs = await dbContext.AuditLogs.IgnoreQueryFilters().ToListAsync();
        Assert.Single(auditLogs);

        AuditLogs auditLog = auditLogs.First();
        Assert.Equal(tenantId, auditLog.TenantId);
        Assert.Equal("AdminUser", auditLog.PerformedBy);
        Assert.Equal("CREATE_PROJECT", auditLog.Action);
        Assert.Equal("Project", auditLog.ResourceType);
        Assert.Contains("veraflag-admin", auditLog.ResourceId);
    }

    [Fact]
    public void SaveChangesModifiedAuditableEntityCreatesUpdateAuditLogEntryWithSyncCall()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContextWithAuditInterceptor("DeveloperUser");

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Initial Name",
            Slug = "initial-slug",
            Description = "Initial Description"
        };

        dbContext.Projects.Add(project);
        dbContext.SaveChanges();

        // Act
        project.Name = "Updated Name";
        project.Description = "Updated Description";
        dbContext.SaveChanges();

        // Assert
        List<AuditLogs> auditLogs = dbContext.AuditLogs.IgnoreQueryFilters().Where(a => a.Action == "UPDATE_PROJECT").ToList();
        Assert.Single(auditLogs);

        AuditLogs updateLog = auditLogs.First();
        Assert.Equal("DeveloperUser", updateLog.PerformedBy);
        Assert.Equal("Project", updateLog.ResourceType);
        Assert.Contains("Updated Name", updateLog.Details);
    }

    [Fact]
    public async Task AuditIdentifierGeneratesSuccessfullyWithoutLoadedNavigationProperties()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContextWithAuditInterceptor("System");

        Guid projectId = Guid.NewGuid();
        Guid envId = Guid.NewGuid();

        ProjectEnvironment env = new()
        {
            Id = envId,
            TenantId = tenantId,
            ProjectId = projectId,
            Name = "Production",
            Slug = "prod",
            Project = null // Explicitly null navigation property
        };

        ApiKey key = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectEnvironmentId = envId,
            Description = "SDK Key",
            ProjectEnvironment = null // Explicitly null navigation property
        };

        // Act
        dbContext.ProjectEnvironments.Add(env);
        dbContext.ApiKeys.Add(key);
        await dbContext.SaveChangesAsync();

        // Assert
        List<AuditLogs> auditLogs = await dbContext.AuditLogs.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, auditLogs.Count);

        AuditLogs envLog = auditLogs.First(a => a.ResourceType == "ProjectEnvironment");
        Assert.Equal($"Environment:prod (ProjectId:{projectId}, Name:Production)", envLog.ResourceId);

        AuditLogs keyLog = auditLogs.First(a => a.ResourceType == "ApiKey");
        Assert.Contains(envId.ToString(), keyLog.ResourceId);
        Assert.Equal(7, envLog.Id.Version);
        Assert.Equal(7, keyLog.Id.Version);
    }

    [Fact]
    public async Task SaveChangesAsyncUsesInjectedTimeProviderAndNamedTenantFilterBypass()
    {
        // Arrange
        DateTimeOffset fixedUtcNow = new(2026, 11, 22, 18, 30, 0, TimeSpan.Zero);
        FixedTimeProvider fakeTimeProvider = new(fixedUtcNow);

        Guid activeTenantId = Guid.CreateVersion7();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        Mock<IHttpContextAccessor> httpContextAccessorMock = new();
        httpContextAccessorMock.Setup(h => h.HttpContext).Returns(new DefaultHttpContext());

        AuditInterceptor interceptor = new(httpContextAccessorMock.Object, tenantProviderMock.Object, fakeTimeProvider);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;

        using VeraFlagDbContext dbContext = new(options, tenantProviderMock.Object);

        Project project = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = activeTenantId,
            Name = "Time Test Project",
            Slug = "time-test-project"
        };

        // Act
        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync();

        // Assert
        List<AuditLogs> auditLogs = await dbContext.AuditLogs
            .IgnoreQueryFilters([VeraFlagDbContext.TenantFilterName])
            .ToListAsync();

        AuditLogs log = Assert.Single(auditLogs);
        Assert.Equal(fixedUtcNow.UtcDateTime, log.Timestamp);
        Assert.Equal(7, log.Id.Version);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private readonly DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
