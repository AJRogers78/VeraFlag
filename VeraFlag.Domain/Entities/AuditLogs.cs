using System;
using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class AuditLogs : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid? UserId { get; set; }
    public string PerformedBy { get; set; } = string.Empty; // Username, Email, or "API Key: <prefix>"

    public string Action { get; set; } = string.Empty; // e.g., "CREATE_SECRET", "TOGGLE_FLAG", "REVOKE_KEY"
    public string ResourceType { get; set; } = string.Empty; // "Project", "FeatureFlag", "EnvironmentSecret", etc
    public string ResourceId { get; set; } = string.Empty; // Target entity ID or key

    public string Details { get; set; } = string.Empty; // JSON or descriptive change summary
    public string IpAddress { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
