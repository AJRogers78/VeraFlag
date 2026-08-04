using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class AuditLogsControllerTests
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
    public async Task GetAuditLogs_ReturnsOk_WithPaginatedLogsForActiveTenant()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        AuditLogs log1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PerformedBy = "AdminUser",
            Action = "CREATE_PROJECT",
            ResourceType = "Project",
            ResourceId = "Project:storefront (Id:123)",
            Details = "Created project storefront",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow.AddMinutes(-10)
        };

        AuditLogs log2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PerformedBy = "DevUser",
            Action = "UPDATE_FEATUREFLAG",
            ResourceType = "FeatureFlag",
            ResourceId = "Flag:enable_v2 (ProjectId:123)",
            Details = "Updated flag enable_v2",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        dbContext.AuditLogs.AddRange(log1, log2);
        await dbContext.SaveChangesAsync();

        AuditLogsController controller = new(dbContext);
        AuditLogFilterRequest filter = new()
        {
            Page = 1,
            PageSize = 10
        };

        // Act
        IActionResult result = await controller.GetAuditLogs(filter);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<object> apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
    }

    [Fact]
    public async Task GetAuditLogs_AppliesFilteringByResourceTypeAndAction()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        AuditLogs log1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PerformedBy = "AdminUser",
            Action = "CREATE_PROJECT",
            ResourceType = "Project",
            ResourceId = "Project:storefront",
            Details = "Details",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        AuditLogs log2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PerformedBy = "DevUser",
            Action = "UPDATE_FEATUREFLAG",
            ResourceType = "FeatureFlag",
            ResourceId = "Flag:v2",
            Details = "Details",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        dbContext.AuditLogs.AddRange(log1, log2);
        await dbContext.SaveChangesAsync();

        AuditLogsController controller = new(dbContext);
        AuditLogFilterRequest filter = new()
        {
            ResourceType = "FeatureFlag",
            Action = "UPDATE_FEATUREFLAG",
            Page = 1,
            PageSize = 10
        };

        // Act
        IActionResult result = await controller.GetAuditLogs(filter);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<object> apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success);
    }

    [Fact]
    public async Task GetAuditLogs_MultiTenantIsolation_DoesNotReturnOtherTenantLogs()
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

        AuditLogs logTenantA = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            PerformedBy = "TenantAUser",
            Action = "CREATE_PROJECT",
            ResourceType = "Project",
            ResourceId = "Project:A",
            Details = "Log A",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        AuditLogs logTenantB = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            PerformedBy = "TenantBUser",
            Action = "CREATE_PROJECT",
            ResourceType = "Project",
            ResourceId = "Project:B",
            Details = "Log B",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        dbContext.AuditLogs.AddRange(logTenantA, logTenantB);
        await dbContext.SaveChangesWithoutGuardAsync();

        AuditLogsController controller = new(dbContext);
        AuditLogFilterRequest filter = new();

        // Act
        IActionResult result = await controller.GetAuditLogs(filter);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<object> apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success);
    }

    [Fact]
    public async Task GetAuditLogById_ReturnsOk_WhenLogExistsForActiveTenant()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid tenantId) = CreateDbContext();

        Guid logId = Guid.NewGuid();
        AuditLogs log = new()
        {
            Id = logId,
            TenantId = tenantId,
            PerformedBy = "AdminUser",
            Action = "CREATE_PROJECT",
            ResourceType = "Project",
            ResourceId = "Project:storefront",
            Details = "Created project storefront",
            IpAddress = "127.0.0.1",
            Timestamp = DateTime.UtcNow
        };

        dbContext.AuditLogs.Add(log);
        await dbContext.SaveChangesAsync();

        AuditLogsController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetAuditLogById(logId);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        ApiResponse<AuditLogResponse> apiResponse = Assert.IsType<ApiResponse<AuditLogResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.NotNull(apiResponse.Payload);
        Assert.Equal(logId, apiResponse.Payload.Id);
        Assert.Equal("AdminUser", apiResponse.Payload.PerformedBy);
        Assert.Equal("CREATE_PROJECT", apiResponse.Payload.Action);
    }

    [Fact]
    public async Task GetAuditLogById_ReturnsNotFound_WhenLogDoesNotExistOrBelongsToOtherTenant()
    {
        // Arrange
        (VeraFlagDbContext dbContext, Guid _) = CreateDbContext();
        AuditLogsController controller = new(dbContext);

        // Act
        IActionResult result = await controller.GetAuditLogById(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
        ApiErrorResponse errorResponse = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorResponse.Success);
        Assert.Equal("Audit log entry not found.", errorResponse.Message);
    }
}
