using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json;
using VeraFlag.Domain.Entities;
using VeraFlag.Domain.Interfaces;
using VeraFlag.Infrastructure.Interfaces;

namespace VeraFlag.Infrastructure.Interceptors;

public class AuditInterceptor(
    IHttpContextAccessor httpContextAccessor,
    ITenantProvider tenantProvider,
    TimeProvider? timeProvider = null) : SaveChangesInterceptor
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly ITenantProvider _tenantProvider = tenantProvider;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ProcessAuditEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ProcessAuditEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ProcessAuditEntries(DbContext? dbContext)
    {
        if (dbContext is null) return;

        Guid? activeTenantId = _tenantProvider.GetTenantId();
        if (activeTenantId is null || activeTenantId == Guid.Empty)
        {
            return;
        }

        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        string ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        
        string performedBy = httpContext?.User?.Identity?.Name 
            ?? httpContext?.Request.Headers["X-API-Key"].FirstOrDefault()?[..Math.Min(12, httpContext.Request.Headers["X-API-Key"].FirstOrDefault()?.Length ?? 0)] 
            ?? "System";

        List<AuditLogs> auditEntries = [];

        foreach (EntityEntry entry in dbContext.ChangeTracker.Entries())
        {
            // Skip non-auditable entities, unmodified entities, and AuditLog entries themselves
            if (entry.Entity is not IAuditable auditableEntity || 
                entry.State is EntityState.Detached or EntityState.Unchanged || 
                entry.Entity is AuditLogs)
            {
                continue;
            }

            string action = entry.State switch
            {
                EntityState.Added => "CREATE",
                EntityState.Modified => "UPDATE",
                EntityState.Deleted => "DELETE",
                _ => "UNKNOWN"
            };

            // Capture changed properties for updates, or summary for creates/deletes
            Dictionary<string, object?> changes = [];

            if (entry.State == EntityState.Modified)
            {
                foreach (PropertyEntry property in entry.Properties)
                {
                    if (property.IsModified && !property.Metadata.IsPrimaryKey())
                    {
                        // Mask sensitive properties like hashes/secrets
                        string propName = property.Metadata.Name;
                        if (propName.Contains("Secret", StringComparison.OrdinalIgnoreCase) || 
                            propName.Contains("Hash", StringComparison.OrdinalIgnoreCase) || 
                            propName.Contains("Password", StringComparison.OrdinalIgnoreCase))
                        {
                            changes[propName] = "[REDACTED]";
                        }
                        else
                        {
                            Dictionary<string, object?> changeValue = new()
                            {
                                ["Old"] = property.OriginalValue,
                                ["New"] = property.CurrentValue
                            };
                            changes[propName] = changeValue;
                        }
                    }
                }
            }

            string detailsJson = changes.Count > 0 
                ? JsonSerializer.Serialize(changes) 
                : $"{action} action performed on {entry.Entity.GetType().Name}.";

            auditEntries.Add(new AuditLogs
            {
                Id = Guid.CreateVersion7(),
                TenantId = activeTenantId.Value,
                PerformedBy = performedBy,
                Action = $"{action}_{entry.Entity.GetType().Name.ToUpperInvariant()}",
                ResourceType = entry.Entity.GetType().Name,
                ResourceId = auditableEntity.AuditIdentifier,
                Details = detailsJson,
                IpAddress = ipAddress,
                Timestamp = _timeProvider.GetUtcNow().UtcDateTime
            });
        }

        if (auditEntries.Count > 0)
        {
            dbContext.Set<AuditLogs>().AddRange(auditEntries);
        }
    }
}