using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/projects/{ProjectId:guid}/environments")]
public class ProjectEnvironmentController(VeraFlagDbContext dbContext) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;

    // ============================================
    // GET: List All Environments for a project
    // ============================================
    [HttpGet]
    public async Task<IActionResult> GetEnvironments([FromRoute] Guid projectId)
    {
        Project? project =  await _dbContext.Projects
            .Include(p => p.Environments)
                .ThenInclude(e => e.Secrets)
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Project not found."
            });
        }

        List<ProjectEnvironmentResponse> response = [.. project.Environments.Select(e => new ProjectEnvironmentResponse
        {
            Id = e.Id,
            ProjectId = e.ProjectId,
            Name = e.Name,
            Slug = e.Slug,
            SecretCount = e.Secrets.Count,
            CreatedAt = e.CreatedAt
        })];

        return Ok(new ApiResponse<List<ProjectEnvironmentResponse>>
        {
            Success = true,
            Payload = response
        });
    }

    // =====================================
    // GET: Get Single Environment By ID
    // ====================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetEnvironmentById([FromRoute] Guid projectId, [FromRoute] Guid id)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .Include(e => e.Secrets)
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment not found."
            });
        }

        ProjectEnvironmentResponse response = new()
        {
            Id = env.Id,
            ProjectId = env.ProjectId,
            Name = env.Name,
            Slug = env.Slug,
            SecretCount = env.Secrets.Count,
            CreatedAt = env.CreatedAt
        };

        return Ok(new ApiResponse<ProjectEnvironmentResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // =====================================
    // POST: Create New Environment
    // =====================================
    [HttpPost]
    public async Task<IActionResult> CreateEnvironment([FromRoute] Guid projectId, [FromBody] CreateProjectEnvironmentRequest req)
    {
        Project? project = await _dbContext.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Project not found"
            });
        }

        string cleanSlug = req.Slug.ToLowerInvariant().Trim();

        bool slugExists = await _dbContext.ProjectEnvironments
            .AnyAsync(e => e.ProjectId == projectId && e.Slug == cleanSlug);

        if (slugExists)
        {
            return Conflict(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment slug already exists for this project."
            });
        }

        ProjectEnvironment env = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = project.TenantId,
            ProjectId = project.Id,
            Name = req.Name.Trim(),
            Slug = cleanSlug,
            CreatedAt = DateTime.UtcNow
        };

        // Automatically initialize FeatureFlagEnvironmentValues for all existing flags in this project
        List<FeatureFlag> flags = await _dbContext.FeatureFlags.Where(f => f.ProjectId == projectId).ToListAsync();
        foreach (FeatureFlag flag in flags)
        {
            _dbContext.FeatureFlagEnvironmentValues.Add(new FeatureFlagEnvironmentValue
            {
                Id = Guid.CreateVersion7(),
                TenantId = project.TenantId,
                FeatureFlagId = flag.Id,
                ProjectEnvironmentId = env.Id,
                IsEnabled = false,
                Value = "true",
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _dbContext.ProjectEnvironments.AddAsync(env);
        await _dbContext.SaveChangesAsync();

        ProjectEnvironmentResponse response = new()
        {
            Id = env.Id,
            ProjectId = env.ProjectId,
            Name = env.Name,
            Slug = env.Slug,
            SecretCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        return CreatedAtAction(nameof(GetEnvironmentById), new { projectId, id = env.Id }, new ApiResponse<ProjectEnvironmentResponse>
        {
            Success = true,
            Payload = response
        });
    }


    // =======================================
    // PUT: Update Environment
    // =======================================
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateEnvironment([FromRoute] Guid projectId, [FromRoute] Guid id, [FromBody] UpdateProjectEnvironmentRequest req)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment not found."
            });
        }

        string cleanSlug = req.Slug.ToLowerInvariant().Trim();
        bool slugExists = await _dbContext.ProjectEnvironments
            .AnyAsync(e => e.ProjectId == projectId && e.Slug == cleanSlug && e.Id != id);

        if (slugExists)
        {
            return Conflict(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment slug already exists for this project."
            });
        }

        env.Name = req.Name.Trim();
        env.Slug = cleanSlug;
        await _dbContext.SaveChangesAsync();

        ProjectEnvironmentResponse response = new()
        {
            Id = env.Id,
            ProjectId = env.ProjectId,
            Name = env.Name,
            Slug = env.Slug,
            SecretCount = env.Secrets.Count,
            CreatedAt = env.CreatedAt
        };

        return Ok(new ApiResponse<ProjectEnvironmentResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // ====================================
    // DELETE: Delete Environment
    // ====================================
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteEnvironment([FromRoute] Guid projectId, [FromRoute] Guid id)
    {
        ProjectEnvironment? env = await _dbContext.ProjectEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id);

        if (env is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Environment not found."
            });
        }

        _dbContext.ProjectEnvironments.Remove(env);
        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"Environment '{env.Name}' ({id}) was successfully deleted."
        });
    }
}
