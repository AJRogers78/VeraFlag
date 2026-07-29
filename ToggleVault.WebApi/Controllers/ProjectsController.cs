using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToggleVault.Domain.Entities;
using ToggleVault.Infrastructure.Data;
using ToggleVault.WebApi.DTOs;

namespace ToggleVault.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController(ToggleVaultDbContext dbContext) : ControllerBase
{
    private readonly ToggleVaultDbContext _dbContext = dbContext;

    // =============================
    // GET: Project List
    // =============================
    [HttpGet]
    public async Task<IActionResult> GetProjects()
    {
        List<ProjectResponse> projects = await _dbContext.Projects
            .Select(p => new ProjectResponse
            {
                Id = p.Id,
                Name = p.Name,
                Slug = p.Slug,
                Description = p.Description,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();

        return Ok(new ApiResponse<List<ProjectResponse>>
        { 
            Success = true,
            Payload = projects 
        }); 
    }

    // =============================
    // GET: Project By ID
    // =============================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetProjectById([FromRoute] Guid id)
    {
        // If a user guesses an ID belonging to another Tenant, this returns null
        // because the global filter prevents records from being found
        Project? project = await _dbContext.Projects
            .Include(p => p.Environments)
            .Include(p => p.FeatureFlags)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Project not found." });
        }

        ProjectResponse response = MapToResponse(project);

        return Ok(new ApiResponse<ProjectResponse>
        { 
            Success = true,
            Payload = response
        });
    }

    // =============================
    // POST: Create Project
    // =============================
    [HttpPost]
    public async Task<IActionResult> CreateProject(CreateProjectRequest req)
    {
        // Check for duplicate slug within Tenant context
        bool slugExists = await _dbContext.Projects.AnyAsync(p => p.Slug == req.Slug);
        if (slugExists)
        {
            return BadRequest(new ApiErrorResponse { Success = false, Message = $"A project with slug '{req.Slug}' already exists." });
        }

        Project project = new()
        {
            Id = Guid.NewGuid(),
            Name = req.Name,
            Slug = req.Slug,
            Description = req.Description,
            CreatedAt = DateTime.UtcNow
        };

        if (req.Environments is not null)
        {
            project.Environments = [.. req.Environments.Select(dto => new ProjectEnvironment
            {
                Id = Guid.NewGuid(),
                Name = dto.Name,
                Slug = dto.Slug,
                CreatedAt = DateTime.UtcNow
            })];
        }

        if (req.FeatureFlags is not null)
        {
            project.FeatureFlags = [.. req.FeatureFlags.Select(dto => new FeatureFlag
            {
                Id = Guid.NewGuid(),
                Name = dto.Name,
                Key = dto.Key,
                Type = dto.Type,
                Description = dto.Description,
                CreatedAt = DateTime.UtcNow
            })];
        }

        await _dbContext.Projects.AddAsync(project);
        await _dbContext.SaveChangesAsync();

        ProjectResponse response = MapToResponse(project);

        return CreatedAtAction(nameof(GetProjectById), new { project.Id }, new ApiResponse<ProjectResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // ==============================================
    // PUT: Update Project
    // ==============================================
    [HttpPut("{id:Guid}")]
    public async Task<IActionResult> UpdateProject([FromRoute] Guid id, [FromBody] UpdateProjectRequest req)
    {
        Project? project = await _dbContext.Projects
            .Include(p => p.Environments)
            .Include(p => p.FeatureFlags)
            .FirstOrDefaultAsync(p => p.Id == id);

        if(project is null)
        {
            return NotFound(new ApiErrorResponse { Success = false, Message = "Project not found." });
        }    

        project.Name = req.Name;
        project.Description = req.Description;

        // Handle Environments (Add new environment if passed)
        if (req.Environments is not null && req.Environments.Count > 0)
        {
            foreach (ProjectEnvironmentDto envDto in req.Environments)
            {
                string cleanSlug = envDto.Slug.ToLowerInvariant().Trim();

                // Check if environment exists on this project to prevent duplicates
                bool exists = project.Environments.Any(e => e.Slug.Equals(cleanSlug, StringComparison.OrdinalIgnoreCase));
                if (!exists)
                {
                    ProjectEnvironment newEnv = new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = project.TenantId,
                        ProjectId = project.Id,
                        Name = envDto.Name,
                        Slug = cleanSlug,
                        CreatedAt = DateTime.UtcNow
                    };
                    project.Environments.Add(newEnv);
                    await _dbContext.ProjectEnvironments.AddAsync(newEnv);
                }
            }
        }

        // Handle Feature Flags (Add new flags if passed)
        if (req.FeatureFlags is not null && req.FeatureFlags.Count > 0)
        {
            foreach (CreateFeatureFlagDto flagDto in req.FeatureFlags)
            {
                bool exists = project.FeatureFlags.Any(f => f.Key.Equals(flagDto.Key, StringComparison.OrdinalIgnoreCase));
                if (!exists)
                {
                    FeatureFlag newFlag = new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = project.TenantId,
                        ProjectId = project.Id,
                        Name = flagDto.Name,
                        Key = flagDto.Key,
                        Type = flagDto.Type,
                        Description = flagDto.Description,
                        CreatedAt = DateTime.UtcNow
                    };
                    project.FeatureFlags.Add(newFlag);
                    await _dbContext.FeatureFlags.AddAsync(newFlag);
                }
            }
        }

        await _dbContext.SaveChangesAsync();

        ProjectResponse response = MapToResponse(project);

        return Ok(new ApiResponse<ProjectResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // Helper Mapper
    private static ProjectResponse MapToResponse(Project project) => new()
    {
        Id = project.Id,
        Name = project.Name,
        Slug = project.Slug,
        Description = project.Description,
        CreatedAt = project.CreatedAt,
        Environments = [.. project.Environments.Select(e => new ProjectEnvironmentResponse
        {
            Id = e.Id,
            Name = e.Name,
            Slug = e.Slug,
            CreatedAt = e.CreatedAt
        })],
        FeatureFlags = [.. project.FeatureFlags.Select(f => new FeatureFlagResponse
        {
            Id = f.Id,
            Key = f.Key,
            Name = f.Name,
            Description = f.Description,
            Type = f.Type
        })]
    };
}