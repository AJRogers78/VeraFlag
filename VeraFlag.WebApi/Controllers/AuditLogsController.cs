using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[Controller]")]
[Authorize(Policy = "RequireAdmin")]
public class AuditLogsController(VeraFlagDbContext dbContext) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;

    // =============================================
    // GET: Query Paginated Audit Logs for Tenant
    // =============================================
    [HttpGet]
    public async Task<IActionResult> GetAuditLogs([FromQuery] AuditLogFilterRequest filter)
    {
        IQueryable<AuditLogs> query = _dbContext.AuditLogs.AsNoTracking();

        // Apply optional filters
        if (!string.IsNullOrWhiteSpace(filter.ResourceType))
        {
            string cleanType = filter.ResourceType.Trim();
            query = query.Where(a => a.ResourceType == cleanType);
        }

        if (!string.IsNullOrWhiteSpace(filter.ResourceId))
        {
            string cleanId = filter.ResourceId.Trim();
            query = query.Where(a => a.ResourceId == cleanId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            string cleanAction = filter.Action.Trim().ToUpperInvariant();
            query = query.Where(a => a.Action == cleanAction);
        }

        // Clamp pagination parameters
        int page = Math.Max(1, filter.Page);
        int pageSize = Math.Clamp(filter.PageSize, 1, 100);

        int totalCount = await query.CountAsync();

        // Query sorted by newest entries first
        List<AuditLogResponse> logs = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((page -1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogResponse
            {
                Id = a.Id,
                PerformedBy = a.PerformedBy,
                Action = a.Action,
                ResourceType = a.ResourceType,
                ResourceId = a.ResourceId,
                Details = a.Details,
                IpAddress = a.IpAddress,
                Timestamp = a.Timestamp
            })
            .ToListAsync();

        return Ok(new ApiResponse<object>
        {
            Success = true,
            Payload = new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Logs = logs
            }
        });
    }

    // =============================================
    // GET: Get Single Audit Log Details
    // =============================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetAuditLogById([FromRoute] Guid id)
    {
        AuditLogs? log = await _dbContext.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id);

        if (log is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "Audit log entry not found."
            });
        }
        
        AuditLogResponse response = new()
        {
            Id = log.Id,
            PerformedBy = log.PerformedBy,
            Action = log.Action,
            ResourceType = log.ResourceType,
            ResourceId = log.ResourceId,
            Details = log.Details,
            IpAddress = log.IpAddress,
            Timestamp = log.Timestamp
        };

        return Ok(new ApiResponse<AuditLogResponse>
        {
            Success = true,
            Payload = response
        });
    }
}
