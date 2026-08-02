using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToggleVault.Infrastructure.Data;
using ToggleVault.Domain.Entities;
using System.Security.Cryptography;
using System.Text;

namespace ToggleVault.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeedController(ToggleVaultDbContext dbContext) : ControllerBase
{
    private readonly ToggleVaultDbContext _dbContext = dbContext;

    [HttpPost("setup")]
    public async Task<IActionResult> SeedDevelopmentDatabase()
    {
        var existingKey = await _dbContext.ApiKeys.IgnoreQueryFilters().AnyAsync(k => k.Description == "Developer Root Key");
        if (existingKey)
        {
            return BadRequest("Database has already been seeded.");
        }

        var tenantId = Guid.NewGuid();
        string rawDevApiKey = $"nx_live_{Guid.NewGuid():N}";
        string hashedDevApiKey = ComputeSha512Hash(rawDevApiKey);

        var tenant = new Tenant
        {
            Id = tenantId,
            OrganizationName = "ToggleVault Dev Core",
            SubscriptionTier = "Admin",
            IsActive = true
        };

        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Admin",
            LastName = "Developer",
            Email = "admin@ToggleVault.local",
            Username= "admin",
            PasswordHash="",
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var project = new Project
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "ToggleVault Platform",
            Slug = "ToggleVault-platform",
            Description = "Core configuration and key engine"
        };

        var devEnv = new ProjectEnvironment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Development",
            Slug = "dev"
        };

        var apiKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectEnvironmentId = devEnv.Id,
            KeyHash = hashedDevApiKey,
            Description = "Developer Root Key",
            IsActive = true
        };

        var sampleFlag = new FeatureFlag
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Key = "enable_v2_sync",
            Name = "Enable V2 Worker Sync",
            Type = FlagType.Boolean
        };

        var sampleFlagValue = new FeatureFlagEnvironmentValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureFlagId = sampleFlag.Id,
            ProjectEnvironmentId = devEnv.Id,
            IsEnabled = true
        };

        await _dbContext.Tenants.AddAsync(tenant);
        await _dbContext.Projects.AddAsync(project);
        await _dbContext.ProjectEnvironments.AddAsync(devEnv);
        await _dbContext.ApiKeys.AddAsync(apiKey);
        await _dbContext.FeatureFlags.AddAsync(sampleFlag);
        await _dbContext.FeatureFlagEnvironmentValues.AddAsync(sampleFlagValue);

        await _dbContext.SaveChangesWithoutGuardAsync();

        return Ok(new
        {
            Message = "ToggleVault database successfully initialized!",
            TenantId = tenantId,
            Environment = "dev",
            RawApiKey = rawDevApiKey
        });
    }

    private static string ComputeSha512Hash(string rawData)
    {
        byte[] bytes = SHA512.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new(128);
        foreach (byte b in bytes)
        {
            builder.Append(b.ToString("X2"));
        }
        return builder.ToString();
    }
}