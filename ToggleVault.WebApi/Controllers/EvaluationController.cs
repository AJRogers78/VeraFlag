using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToggleVault.Domain.Entities;
using ToggleVault.Infrastructure.Data;
using ToggleVault.WebApi.DTOs;

namespace ToggleVault.WebApi.Controllers;

[ApiController]
[Route("api/eval")]
public class EvaluationController(ToggleVaultDbContext dbContext) : ControllerBase
{
    private readonly ToggleVaultDbContext _dbContext = dbContext;

    // ==============================================   
    // GET: Evaluate All Flags for an Environment (SDK Endpoint)
    // ==============================================
    [HttpGet("environment/{environmentId:guid}")]
    public async Task<IActionResult> EvaluateEnvironmentFlags([FromRoute] Guid environmentId)
    {
        var flags = await _dbContext.FeatureFlagEnvironmentValues
            .AsNoTracking()
            .Where(v => v.ProjectEnvironmentId == environmentId)
            .Select(v => new FlagEvaluationResponse
            {
                Key = v.FeatureFlag!.Key,
                IsEnabled = v.IsEnabled,
                Value = v.Value,
                Type = v.FeatureFlag.Type
            })
            .ToListAsync();

        return Ok(new ApiResponse<List<FlagEvaluationResponse>>
        {
            Success = true,
            Payload = flags
        });
    }

    // ===================================================
    // GET: Evaluate Single Flag by Key
    // ===================================================
    [HttpGet("environments/{environmentId:guid}/flags/{flagKey}")]
    public async Task<IActionResult> EvaluateSingleFlag([FromRoute] Guid environmentId, [FromRoute] string flagKey)
    {
        string cleanKey = flagKey.Trim().ToLowerInvariant();

        var flag = await _dbContext.FeatureFlagEnvironmentValues
            .AsNoTracking()
            .Where(v => v.ProjectEnvironmentId == environmentId && v.FeatureFlag!.Key == cleanKey)
            .Select(v => new FlagEvaluationResponse
            {
                Key = v.FeatureFlag!.Key,
                IsEnabled = v.IsEnabled,
                Value = v.Value,
                Type = v.FeatureFlag.Type
            })
            .FirstOrDefaultAsync();

        if (flag is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = $"Flag '{cleanKey}' not found in specified environment."
            });
        }

        return Ok(new ApiResponse<FlagEvaluationResponse>
        {
            Success = true,
            Payload = flag
        });
    }
}