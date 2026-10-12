using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interceptors;
using VeraFlag.Infrastructure.Interfaces;
using Xunit;

namespace VeraFlag.Tests.Interceptors;

public class AuditInterceptorTests
{
    private (VeraFlagDbContext DbContext, Guid TenantId) CreateDbContextWithAuditInterceptor(string? httpUser = "TestUser")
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
    public async Task SaveChangesAsync_AddedAuditableEntity_CreatesAuditLogEntry()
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
    public void SaveChanges_ModifiedAuditableEntity_CreatesUpdateAuditLogEntryWithSyncCall()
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
    public async Task AuditIdentifier_GeneratesSuccessfully_WithoutLoadedNavigationProperties()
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
    }
}
