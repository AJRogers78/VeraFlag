using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.DTOs;
using VeraFlag.WebApi.Hubs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/environments/{environmentId:guid}/[Controller]")]
[Authorize(Policy = "RequireDeveloper")]
public class SecretsController(
    VeraFlagDbContext dbContext,
    ISecretEncryptionService encryptionService,
    IHubContext<FlagHub, IFlagUpdateClient> hubContext
) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;
    private readonly ISecretEncryptionService _encryptionService = encryptionService;
    private readonly IHubContext<FlagHub, IFlagUpdateClient> _hubContext = hubContext;

    // ==================================================
    // GET: List All Decrypted Secrets for Environment
    // ==================================================
    [HttpGet]
    public async Task<IActionResult> GetSecrets([FromRoute] Guid environmentId)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .Include(e => e.Secrets)
            .FirstOrDefaultAsync(e => e.Id == environmentId);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Environment not found." });
        }

        List<SecretResponse> secrets = [.. env.Secrets.Select(s => new SecretResponse
        {
            Id = s.Id,
            ProjectEnvironmentId = s.ProjectEnvironmentId,
            Key = s.Key,
            Value = _encryptionService.Decrypt(s.EncryptedValue),
            Version = s.Version,
            UpdatedAt = s.UpdatedAt
        })];

        return Ok(new ApiResponse<List<SecretResponse>>
        {
            Success = true,
            Payload = secrets
        });
    }

    // ==================================================
    // GET: Decrypt a specific Secret
    // ==================================================
    [HttpGet("{secretId:guid}")]
    public async Task<IActionResult> GetSecret([FromRoute] Guid environmentId, [FromRoute] Guid secretId)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .Include(e => e.Secrets)
            .FirstOrDefaultAsync(e => e.Id == environmentId);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Environment not found." });
        }

        EnvironmentSecret? secret = env.Secrets.FirstOrDefault(s => s.Id == secretId);

        if(secret is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Secret not found." });
        }

        SecretResponse secretResponse = new()
        {
            Id = secret.Id,
            ProjectEnvironmentId = secret.ProjectEnvironmentId,
            Key = secret.Key,
            Value = _encryptionService.Decrypt(secret.EncryptedValue),
            Version = secret.Version,
            UpdatedAt = secret.UpdatedAt
        };

        return Ok(new ApiResponse<SecretResponse> { 
            Success = true,
            Payload = secretResponse
        });
    }   

    // ===================================================
    // POST / PUT: Upsert Single Secret
    // ===================================================
    [HttpPost]
    public async Task<IActionResult> SetSecret([FromRoute] Guid environmentId, [FromBody] SetSecretRequest req)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .FirstOrDefaultAsync(e => e.Id == environmentId);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Environment not found." });
        }

        string cleanKey = req.Key.Trim().ToUpperInvariant();

        // Check if secret key already exists in the environment
        EnvironmentSecret? secret = await _dbContext.EnvironmentSecrets
            .FirstOrDefaultAsync(s => s.ProjectEnvironmentId == environmentId && s.Key == cleanKey);

        string encryptedValue = _encryptionService.Encrypt(req.Value);

        if (secret is not null)
        {
            // UPDATE: Re-encrypt value, increment version
            secret.EncryptedValue = encryptedValue;
            secret.Version += 1;
            secret.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            // INSERT: Create a new secret crecord
            secret = new EnvironmentSecret
            {
                Id = Guid.CreateVersion7(),
                ProjectEnvironmentId = env.Id,
                Key = cleanKey,
                EncryptedValue = encryptedValue,
                Version = 1,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _dbContext.EnvironmentSecrets.AddAsync(secret);
        }

        await _dbContext.SaveChangesAsync();

        // Broadcast real-time metadata notification (no decrypted secret values over WebSockets)
        string groupName = $"tenant:{env.TenantId}:env:{environmentId}";
        await _hubContext.Clients.Group(groupName).OnSecretUpdated(
            environmentId: environmentId,
            secretKey: cleanKey,
            version: secret.Version
        );

        return Ok(new ApiResponse<SecretResponse>
        {
            Success = true,
            Payload = new SecretResponse
            {
                Id = secret.Id,
                ProjectEnvironmentId = secret.ProjectEnvironmentId,
                Key = secret.Key,
                Value = req.Value,
                Version = secret.Version,
                UpdatedAt = secret.UpdatedAt
            }
        });
    }

    // ===================================================
    // DELETE: Remove Secret
    // ===================================================
    [HttpDelete("{key}")]
    public async Task<IActionResult> DeleteSecret([FromRoute] Guid environmentId, [FromRoute] string key)
    {
        string cleanKey = key.Trim().ToUpperInvariant();

        EnvironmentSecret? secret = await _dbContext.EnvironmentSecrets
            .FirstOrDefaultAsync(s => s.ProjectEnvironmentId == environmentId && s.Key == cleanKey);

        if(secret is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Secret not found." });
        }        

        _dbContext.EnvironmentSecrets.Remove(secret);
        await _dbContext.SaveChangesAsync();

        // Broadcast removal notification (version 0 indicates deletion/invalidation)
        string groupName = $"tenant:{secret.TenantId}:env:{environmentId}";
        await _hubContext.Clients.Group(groupName).OnSecretUpdated(
            environmentId: environmentId,
            secretKey: cleanKey,
            version: 0
        );

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"Secret key '{cleanKey}' succesfully removed."
        });
    }
}