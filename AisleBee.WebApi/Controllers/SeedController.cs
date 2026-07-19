using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AisleBee.Infrastructure.Data;
using AisleBee.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace AisleBee.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeedController(AisleBeeDbContext context) : ControllerBase
{
    private readonly AisleBeeDbContext _context = context;

    [HttpPost("setup")]
    public async Task<IActionResult> SeedDevelopmentDatabase()
    {
        // Defensively check if our developer seed has already been run
        var existingKey = await _context.ApiKeys.IgnoreQueryFilters().AnyAsync(k => k.Description == "Developer Root Key");
        if (existingKey)
        {
            return BadRequest("Database has already been seeded with development tenant keys.");
        }

        // Generate explicit IDs for our distinct tenants
        var developerTenantId = Guid.NewGuid(); // Primary Tenant profile
        var sampleCraftTenantId = Guid.NewGuid(); // Simulated local startup tenant

        // generate a secure, human-readable API key for dev environment
        string rawDevApiKey = $"ab_live_{Guid.NewGuid().ToString("N")}";
        string hashedDevApiKey = ComputeSha256Hash(rawDevApiKey);

        string rawSampleApiKey = $"ab_live_{Guid.NewGuid().ToString("N")}";
        string hashedSampleApiKey = ComputeSha256Hash(rawSampleApiKey);

        // Build seeded records
        var apiKeysToSeed = new List<ApiKey>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = developerTenantId,
                KeyHash = hashedDevApiKey,
                Description = "Developer Root Key",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = sampleCraftTenantId,
                KeyHash = hashedSampleApiKey,
                Description = "Sample Craft Store Key",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            }
        };

        var tenantsToSeed = new List<Tenant>
        {
            new() { Id = developerTenantId, OrganizationName = "AisleBee Dev Core", SubscriptionTier = "Admin" },
            new() { Id = sampleCraftTenantId, OrganizationName = "Busy Bee Crafts", SubscriptionTier = "Basic" }
        };

        var productsToSeed = new List<Product>
        {
            // Products mapped directly under dev tenant context
            new() { Id = Guid.NewGuid(), TenantId = developerTenantId, Name = "Custom Wood Carving", Sku = "WD-CARV-01", PriceInCents = 4500, CostInCents = 1200, StockQuantity = 5 },
            new() { Id = Guid.NewGuid(), TenantId = developerTenantId, Name = "Premium Resin Coaster", Sku = "RS-CSTR-A9", PriceInCents = 1500, CostInCents = 350, StockQuantity = 22 },

            // Products mapped directly under the simulated external startup tenant context
            new() { Id = Guid.NewGuid(), TenantId = sampleCraftTenantId, Name = "Hand-Woven Scarf", Sku = "TX-SCRF-02", PriceInCents = 3500, CostInCents = 800, StockQuantity = 3 },
            new() { Id = Guid.NewGuid(), TenantId = sampleCraftTenantId, Name = "Scented Soy Candle", Sku = "CN-SOY-B5", PriceInCents = 1850, CostInCents = 400, StockQuantity = 50 }
        };

        // Commit directly to the local databse, completely bypassing the tenancy validation checks
        await _context.Tenants.AddRangeAsync(tenantsToSeed);
        await _context.ApiKeys.AddRangeAsync(apiKeysToSeed);
        await _context.Products.AddRangeAsync(productsToSeed);
        await _context.SaveChangesWithoutGuardAsync();

        // Securely return the Raw API keys back ot the client console once so they can be copied
        return Ok(new
        {
            Message = "Database context successfully seeded!",
            DeveloperTenant = new
            {
                TenantId = developerTenantId,
                ApiKeyInstructions = "Copy this key and place it in your Postman 'X-API-Key' request header.",
                RawApiKey = rawDevApiKey
            },
            SampeTenant = new
            {
                TenantId = sampleCraftTenantId,
                RawApiKey = rawSampleApiKey
            }
        });
    }

    private static string ComputeSha256Hash(string rawData)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new();
        for (int i = 0; i < bytes.Length; i++)
        {
            builder.Append(bytes[i].ToString("x2"));
        }
        return builder.ToString();
    }
}
