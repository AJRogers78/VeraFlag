using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeedController(VeraFlagDbContext dbContext) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;

    [HttpPost("setup")]
    public async Task<IActionResult> SeedDevelopmentDatabase()
    {
        bool existingKey = await _dbContext.ApiKeys.IgnoreQueryFilters().AnyAsync(k => k.Description == "Developer Root Key");
        if (existingKey)
        {
            return BadRequest("Database has already been seeded.");
        }

        Guid tenantId = Guid.NewGuid();
        string rawDevApiKey = $"vf_live_{Guid.NewGuid():N}";
        string hashedDevApiKey = ComputeSha512Hash(rawDevApiKey);

        Tenant tenant = new()
        {
            Id = tenantId,
            OrganizationName = "VeraFlag Dev Core",
            SubscriptionTier = "Admin",
            IsActive = true
        };

        PasswordHasher<User> passwordHasher = new();
        User adminUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Admin",
            LastName = "Developer",
            Email = "admin@VeraFlag.local",
            Username = "admin",
            PasswordHash = string.Empty,
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, "Admin123!");

        Project project = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "VeraFlag Platform",
            Slug = "VeraFlag-platform",
            Description = "Core configuration and key engine"
        };

        ProjectEnvironment devEnv = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Name = "Development",
            Slug = "dev"
        };

        ApiKey apiKey = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectEnvironmentId = devEnv.Id,
            KeyHash = hashedDevApiKey,
            Description = "Developer Root Key",
            IsActive = true
        };

        FeatureFlag sampleFlag = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Key = "enable_v2_sync",
            Name = "Enable V2 Worker Sync",
            Type = FlagType.Boolean
        };

        FeatureFlagEnvironmentValue sampleFlagValue = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureFlagId = sampleFlag.Id,
            ProjectEnvironmentId = devEnv.Id,
            IsEnabled = true
        };

        await _dbContext.Tenants.AddAsync(tenant);
        await _dbContext.Users.AddAsync(adminUser);
        await _dbContext.Projects.AddAsync(project);
        await _dbContext.ProjectEnvironments.AddAsync(devEnv);
        await _dbContext.ApiKeys.AddAsync(apiKey);
        await _dbContext.FeatureFlags.AddAsync(sampleFlag);
        await _dbContext.FeatureFlagEnvironmentValues.AddAsync(sampleFlagValue);

        await _dbContext.SaveChangesWithoutGuardAsync();

        return Ok(new
        {
            Message = "VeraFlag database successfully initialized!",
            TenantId = tenantId,
            Environment = "dev",
            RawApiKey = rawDevApiKey,
            AdminEmail = "admin@veraflag.local",
            AdminPassword = "Admin123!"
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