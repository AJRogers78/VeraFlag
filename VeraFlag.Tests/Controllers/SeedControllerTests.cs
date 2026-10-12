using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class SeedControllerTests
{
    private static VeraFlagDbContext CreateDbContext()
    {
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new VeraFlagDbContext(options, tenantProviderMock.Object);
    }

    [Fact]
    public async Task SeedDevelopmentDatabase_FirstExecution_SeedsTenantUserProjectAndApiKey()
    {
        // Arrange
        VeraFlagDbContext dbContext = CreateDbContext();
        SeedController controller = new(dbContext);

        // Act
        IActionResult result = await controller.SeedDevelopmentDatabase();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);

        Tenant? tenant = await dbContext.Tenants.FirstOrDefaultAsync();
        Assert.NotNull(tenant);
        Assert.Equal("VeraFlag Dev Core", tenant.OrganizationName);

        User? adminUser = await dbContext.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == "admin@VeraFlag.local");
        Assert.NotNull(adminUser);
        Assert.Equal("Owner", adminUser.Role);
        Assert.False(string.IsNullOrEmpty(adminUser.PasswordHash));

        Project? project = await dbContext.Projects.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Slug == "VeraFlag-platform");
        Assert.NotNull(project);

        ProjectEnvironment? env = await dbContext.ProjectEnvironments.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Slug == "dev");
        Assert.NotNull(env);

        ApiKey? rootKey = await dbContext.ApiKeys.IgnoreQueryFilters().FirstOrDefaultAsync(k => k.Description == "Developer Root Key");
        Assert.NotNull(rootKey);
        Assert.True(rootKey.IsActive);

        FeatureFlag? flag = await dbContext.FeatureFlags.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Key == "enable_v2_sync");
        Assert.NotNull(flag);
    }

    [Fact]
    public async Task SeedDevelopmentDatabase_SecondExecution_ReturnsBadRequest()
    {
        // Arrange
        VeraFlagDbContext dbContext = CreateDbContext();
        SeedController controller = new(dbContext);

        // Execute first seed setup
        await controller.SeedDevelopmentDatabase();

        // Act (Execute seed setup a second time)
        IActionResult secondResult = await controller.SeedDevelopmentDatabase();

        // Assert
        BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(secondResult);
        Assert.Equal("Database has already been seeded.", badRequestResult.Value);
    }
}
