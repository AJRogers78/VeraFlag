using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "RequireAdmin")]
public class ApiKeysController(VeraFlagDbContext dbContext) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;

    // ==============================================
    // GET: List All Active API Keys for Tenant
    // ==============================================
    [HttpGet]
    public async Task<IActionResult> GetApiKeys()
    {
        List<ApiKeyResponse> keys = await _dbContext.ApiKeys
            .Select(k => new ApiKeyResponse
            {
                Id = k.Id,
                ProjectEnvironmentId = k.ProjectEnvironmentId,
                Description = k.Description,
                KeyPrefix = k.KeyHash.Substring(0, 8) + "...", // Safe partial hash mask
                IsActive = k.IsActive,
                CreatedAt = k.CreatedAt,
                ExpiresAt = k.ExpiresAt
            })
            .ToListAsync();

        return Ok(new ApiResponse<List<ApiKeyResponse>>
        {
            Success = true,
            Payload = keys
        });
    }

    // ==============================================
    // POST: Generate New API Key
    // ==============================================
    [HttpPost]
    public async Task<IActionResult> CreateApiKey([FromBody] CreateApiKeyRequest req)
    {
        // validate ProjectEnvironment if provided
        if (req.ProjectEnvironmentId.HasValue)
        {
            bool envExists = await _dbContext.ProjectEnvironments
                .AnyAsync(e => e.Id == req.ProjectEnvironmentId.Value);

            if (!envExists)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Success = false,
                    Message = "Specified Projecct Environment does not exist."
                });
            }
        }

        // Generate raw secure key: e.g. "vf_live_32char_hex"
        string rawSecret = $"vf_live_{Guid.NewGuid():N}";
        string hashedKey = ComputeSha512Hash(rawSecret);

        DateTime? expiresAt = req.ExpirationDays.HasValue && req.ExpirationDays.Value > 0
            ? DateTime.UtcNow.AddDays(req.ExpirationDays.Value)
            : null;

        ApiKey keyRecord = new()
        {
            Id = Guid.NewGuid(),
            ProjectEnvironmentId = req.ProjectEnvironmentId,
            KeyHash = hashedKey,
            Description = req.Description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt
        };

        await _dbContext.ApiKeys.AddAsync(keyRecord);
        await _dbContext.SaveChangesAsync();

        ApiKeyResponse keyInfo = new()
        {
            Id = keyRecord.Id,
            ProjectEnvironmentId = keyRecord.ProjectEnvironmentId,
            Description = keyRecord.Description,
            KeyPrefix = keyRecord.KeyHash[..8] + "...",
            IsActive = keyRecord.IsActive,
            CreatedAt = keyRecord.CreatedAt,
            ExpiresAt = keyRecord.ExpiresAt
        };

        return CreatedAtAction(nameof(GetApiKeys), new ApiResponse<CreateApiKeyResponse>
        {
            Success = true,
            Payload = new CreateApiKeyResponse
            {
                KeyInfo = keyInfo,
                RawApiKey = rawSecret
            }
        });
    }

    // ==============================================
    // DELETE: Revoke API Key
    // ==============================================
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteApiKey([FromRoute] Guid id)
    {
        ApiKey? keyRecord = await _dbContext.ApiKeys
            .FirstOrDefaultAsync(k => k.Id == id);

        if (keyRecord is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "API Key not found."
            });
        }

        // Safe revoke by setting IsActive = false
        keyRecord.IsActive = false;
        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"API Key '{keyRecord.Description}' ({id}) was revoked successfully."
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
