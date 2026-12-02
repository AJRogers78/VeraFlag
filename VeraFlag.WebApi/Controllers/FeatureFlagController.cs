using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.WebApi.DTOs;
using VeraFlag.WebApi.Hubs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/[controller]")]
[Authorize(Policy = "RequireMember")]
public class FeatureFlagsController(
    VeraFlagDbContext dbContext,
    IHubContext<FlagHub, IFlagUpdateClient> hubContext
) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;
    private readonly IHubContext<FlagHub, IFlagUpdateClient> _hubContext = hubContext;

    // ===============================================
    // GET: List All Flags for a Project
    // ===============================================
    [HttpGet]
    public async Task<IActionResult> GetFlags([FromRoute] Guid projectId)
    {
        Project? project = await _dbContext.Projects
            .Include(p => p.FeatureFlags)
                .ThenInclude(f => f.EnvironmentValues)
                    .ThenInclude(v => v.ProjectEnvironment)
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Project not found." });
        }

        List<FeatureFlagResponse> response = [.. project.FeatureFlags.Select(MapToResponse)];

        return Ok(new ApiResponse<List<FeatureFlagResponse>>
        {
            Success = true,
            Payload = response
        });
    }

    // ===============================================
    // GET: Single Flag By ID
    // ===============================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetFlagById([FromRoute] Guid projectId, [FromRoute] Guid id)
    {
        FeatureFlag? flag = await _dbContext.FeatureFlags
            .Include(f => f.EnvironmentValues)
                .ThenInclude(v => v.ProjectEnvironment)
            .FirstOrDefaultAsync(f => f.ProjectId == projectId && f.Id == id);

        if(flag is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Feature Flag not found."
            });
        }

        return Ok(new ApiResponse<FeatureFlagResponse>
        {
            Success = true,
            Payload = MapToResponse(flag)
        });
    }

    // ===============================================
    // POST: Create Feature Flag
    // ===============================================
    [HttpPost]
    [Authorize(Policy = "RequireDeveloper")]
    public async Task<IActionResult> CreateFlag([FromRoute] Guid projectId, [FromBody] CreateFeatureFlagRequest req)
    {
        Project? project = await _dbContext.Projects
            .Include(p => p.Environments)
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if(project is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Project not found."
            });
        }

        string cleanKey = req.Key.Trim().ToLowerInvariant();

        bool exists = await _dbContext.FeatureFlags
            .AnyAsync(f => f.ProjectId == projectId && f.Key == cleanKey);

        if (exists)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = $"A flag with key '{cleanKey}' already exists in this project."
            });
        }

        FeatureFlag flag = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = project.TenantId,
            ProjectId = project.Id,
            Key = cleanKey,
            Name = req.Name,
            Description = req.Description,
            Type = req.Type,
            CreatedAt = DateTime.UtcNow
        };

        // Automatically initialize default environment values for all existing environments
        foreach (ProjectEnvironment env in project.Environments)
        {
            flag.EnvironmentValues.Add(new FeatureFlagEnvironmentValue
            {
                Id = Guid.CreateVersion7(),
                TenantId = project.TenantId,
                FeatureFlagId = flag.Id,
                ProjectEnvironmentId = env.Id,
                IsEnabled = false, // Defaults to off on creation
                Value = "true",
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _dbContext.FeatureFlags.AddAsync(flag);
        await _dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetFlagById), new { projectId = flag.ProjectId, id = flag.Id }, new ApiResponse<FeatureFlagResponse>
        {
            Success = true,
            Payload = MapToResponse(flag)
        });
    }

    // ===============================================
    // PUT: Update Feature Flag
    // ===============================================
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireDeveloper")]
    public async Task<IActionResult> UpdateFlag([FromRoute] Guid projectId, [FromRoute] Guid id, [FromBody] UpdateFeatureFlagRequest req)
    {
        FeatureFlag? flag = await _dbContext.FeatureFlags
            .Include(f => f.EnvironmentValues)
                .ThenInclude(v => v.ProjectEnvironment)
            .FirstOrDefaultAsync(f => f.ProjectId == projectId && f.Id == id);

        if (flag is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Feature Flag not found."
            });
        }

        flag.Name = req.Name;
        flag.Description = req.Description;
        flag.Type = req.Type;

        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<FeatureFlagResponse>
        {
            Success = true,
            Payload = MapToResponse(flag)
        });
    }

    // ===============================================
    // PUT: Toggle / Set Environment Flag Value
    // ===============================================
    [HttpPut("{id:guid}/environments/{environmentId:guid}")]
    [Authorize(Policy = "RequireDeveloper")]
    public async Task<IActionResult> SetEnvironmentFlagValue(
        [FromRoute] Guid projectId,
        [FromRoute] Guid id,
        [FromRoute] Guid environmentId,
        [FromBody] SetEnvironmentFlagValueRequest req)
    {
        FeatureFlag? flag = await _dbContext.FeatureFlags
            .FirstOrDefaultAsync(f => f.ProjectId == projectId && f.Id == id);

        if (flag is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Feature Flag not found."
            });
        }

        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == environmentId);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment not found in this project."
            });
        }

        FeatureFlagEnvironmentValue? envValue = await _dbContext.FeatureFlagEnvironmentValues
            .FirstOrDefaultAsync(v => v.FeatureFlagId == id && v.ProjectEnvironmentId == environmentId);

        if (envValue is not null)
        {
            // UPDATE
            envValue.IsEnabled = req.IsEnabled;
            envValue.Value = req.Value;
            envValue.TargetRulesJson = req.TargetRulesJson;
            envValue.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            // INSERT (if environment value record was missing)
            envValue = new FeatureFlagEnvironmentValue
            {
                Id = Guid.CreateVersion7(),
                TenantId = flag.TenantId,
                FeatureFlagId = flag.Id,
                ProjectEnvironmentId = env.Id,
                IsEnabled = req.IsEnabled,
                Value = req.Value,
                TargetRulesJson = req.TargetRulesJson,
                UpdatedAt = DateTime.UtcNow
            };

            await _dbContext.FeatureFlagEnvironmentValues.AddAsync(envValue);
        }

        await _dbContext.SaveChangesAsync();

        // Broadcast update in real time to all connected Next.js dashboards
        string groupName = $"tenant:{flag.TenantId}:env:{environmentId}";
        await _hubContext.Clients.Group(groupName).OnFlagUpdated(
            environmentId: environmentId,
            flagKey: flag.Key,
            isEnabled: req.IsEnabled,
            value: req.Value
        );

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"Flag '{flag.Key}' Updated for environment '{env.Name}' (IsEnabled: {req.IsEnabled})."
        });
    }

    // ============================================
    // DELETE: Delete Flag
    // ============================================
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireDeveloper")]
    public async Task<IActionResult> DeleteFlag([FromRoute] Guid projectId, [FromRoute] Guid id)
    {
        FeatureFlag? flag = await _dbContext.FeatureFlags
            .FirstOrDefaultAsync(f => f.ProjectId == projectId && f.Id == id);

        if (flag is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Feature Flag not found."
            });
        }

        _dbContext.FeatureFlags.Remove(flag);
        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"Feature flag '{flag.Key}' was deleted Successfully."
        });
    }

    private static FeatureFlagResponse MapToResponse(FeatureFlag flag) => new()
    {
        Id = flag.Id,
        ProjectId = flag.ProjectId,
        Key = flag.Key,
        Name = flag.Name,
        Description = flag.Description,
        Type = flag.Type,
        CreatedAt = flag.CreatedAt,
        EnvironmentValues = [.. flag.EnvironmentValues.Select(v => new FeatureFlagEnvironmentValueResponse
        {
            Id = v.Id,
            ProjectEnvironmentId = v.ProjectEnvironmentId,
            EnvironmentName = v.ProjectEnvironment?.Name ?? string.Empty,
            EnvironmentSlug = v.ProjectEnvironment?.Slug ?? string.Empty,
            IsEnabled = v.IsEnabled,
            Value = v.Value,
            TargetRulesJson = v.TargetRulesJson,
            UpdatedAt = v.UpdatedAt
        })]
    };
}
