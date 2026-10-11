using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TenantController(VeraFlagDbContext dbContext, ITenantProvider tenantProvider) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;
    private readonly ITenantProvider _tenantProvider = tenantProvider;

    // ==============================================
    // GET: Get Current Tenant Organization Profile
    // ==============================================
    [HttpGet("me")]
    [Authorize(Policy = "RequireMember")]
    public async Task<IActionResult> GetTenantProfile()
    {
        Guid? activeTenantId = _tenantProvider.GetTenantId();
        if (activeTenantId is null || activeTenantId == Guid.Empty)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = "Missing or invalid tenant context"
            });
        }

        var tenant = await _dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == activeTenantId.Value)
            .Select(t => new TenantResponse
            {
                Id = t.Id,
                OrganizationName = t.OrganizationName,
                SubscriptionTier = t.SubscriptionTier,
                IsActive = t.IsActive,
                CreatedAt = t.CreatedAt,
                TotalUsers = t.Users.Count,
                TotalProjects = t.Projects.Count
            })
            .FirstOrDefaultAsync();

        if (tenant is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Tenant organization not found."
            });
        }

        return Ok(new ApiResponse<TenantResponse>
        {
            Success = true,
            Payload = tenant
        });
    }

    // ==================================`============
    // PUT: Update Organizataion Details
    // ==============================================
    [HttpPut]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> UpdateTenant([FromBody] UpdateTenantRequest req)
    {
        Guid? activeTenantId = _tenantProvider.GetTenantId();
        if (activeTenantId is null || activeTenantId == Guid.Empty)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = "Missing or invalid tenant context"
            });
        }

        Tenant? tenant = await _dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == activeTenantId.Value);

        if (tenant is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Tenant organization not found."
            });
        }

        tenant.OrganizationName = req.OrganizationName.Trim();

        await _dbContext.SaveChangesAsync();

        // fetch counts for response payload
        int userCount = await _dbContext.Users.CountAsync();
        int ProjectCount = await _dbContext.Projects.CountAsync();

        return Ok(new ApiResponse<TenantResponse>
        {
            Success = true,
            Payload = new TenantResponse
            {
                Id = tenant.Id,
                OrganizationName = tenant.OrganizationName,
                SubscriptionTier = tenant.SubscriptionTier,
                IsActive = tenant.IsActive,
                CreatedAt = tenant.CreatedAt,
                TotalUsers = userCount,
                TotalProjects = ProjectCount
            }
        });
    }

    // =======================================================
    // PUT: Upgrade or Downgrade Subscription Tier
    // =======================================================
    [HttpPut("me/Subscription")]
    [Authorize(Policy = "RequireOwner")]
    public async Task<IActionResult> UpdateSubscription([FromBody] UpdateSubscriptionRequest req)
    {
        Guid? activeTenantId = _tenantProvider.GetTenantId();
        if (activeTenantId is null || activeTenantId == Guid.Empty)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = "Missing or invalid tenant context"
            });
        }

        Tenant? tenant = await _dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == activeTenantId);

        if (tenant is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Tenant organization not found"
            });
        }

        tenant.SubscriptionTier = req.SubscriptionTier.Trim();
        
        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload =$"Subscription successfully updated to '{tenant.SubscriptionTier}' tier."
        });
    }

    // =======================================================
    // POST: Public Registration / Tenant Signup
    // =======================================================
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> RegisterTenant([FromBody] RegisterTenantRequest req)
    {
        string cleanEmail = req.Email.Trim().ToLowerInvariant();
        string cleanUsername = req.Username.Trim().ToLowerInvariant();
        string cleanOrgName = req.OrganizationName.Trim();

        // verify email and username uniqueness globally accross all tenants
        bool emailExists = await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == cleanEmail);
        if (emailExists)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = $"Email '{cleanEmail}' is already registered"
            });
        }

        bool usernameTaken = await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == cleanUsername);
        if (usernameTaken)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = $"Username '{cleanUsername}' is already taken"
            });
        }

        // Instantiate Tenant
        Guid newTenantId = Guid.NewGuid();
        Tenant newTenant = new()
        {
            Id = newTenantId,
            OrganizationName = cleanOrgName,
            SubscriptionTier = "Free",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        // Instantiate Owner User
        User ownerUser = new()
        {
            Id = Guid.NewGuid(),
            TenantId = newTenantId,
            FirstName = req.FirstName.Trim(),
            MiddleName = req.MiddleName?.Trim(),
            LastName = req.LastName.Trim(),
            Email = cleanEmail,
            Username = cleanUsername,
            PasswordHash = ComputeSha256Hash(req.Password),
            Role = "Owner",
            PhoneNumber = req.PhoneNumber?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        // Issue initial Root API Key for the new Tenant
        string rawApiKey = $"tv_live_{Guid.NewGuid():N}";
        string hashedApiKey = ComputeSha512Hash(rawApiKey);

        ApiKey rootKey = new()
        {
            Id = Guid.NewGuid(),
            TenantId = newTenantId,
            KeyHash = hashedApiKey,
            Description = "Default Root API Key",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        // Add to database context
        await _dbContext.Tenants.AddAsync(newTenant);
        await _dbContext.Users.AddAsync(ownerUser);
        await _dbContext.ApiKeys.AddAsync(rootKey);

        // Bypasses Tenant guard since this unauthenticated call creates the context
        await _dbContext.SaveChangesWithoutGuardAsync();

        // Map response
        RegisterTenantResponse response = new()
        {
            TenantId = newTenant.Id,
            OrganizationName = newTenant.OrganizationName,
            SubscriptionTier = newTenant.SubscriptionTier,
            RootApiKey = rawApiKey,
            OwnerUser = new UserResponse
            {
                Id = ownerUser.Id,
                TenantId = ownerUser.TenantId,
                FirstName = ownerUser.FirstName,
                MiddleName = ownerUser.MiddleName,
                LastName = ownerUser.LastName,
                Email = ownerUser.Email,
                Username = ownerUser.Username,
                Role = ownerUser.Role,
                PhoneNumber = ownerUser.PhoneNumber,
                IsActive = ownerUser.IsActive,
                CreatedAt = ownerUser.CreatedAt
            }
        };

        return CreatedAtAction(nameof(GetTenantProfile), new ApiResponse<RegisterTenantResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // HELPERS
    private static string ComputeSha256Hash(string rawData)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder buillder = new();
        foreach (byte b in bytes)
        {
            buillder.Append(b.ToString("X2"));
        }
        return buillder.ToString();
    }

    private static string ComputeSha512Hash(string rawData)
    {
        byte[] bytes = SHA512.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new();
        foreach (byte b in bytes)
        {
            builder.Append(b.ToString("X2"));
        }
        return builder.ToString();
    }
}