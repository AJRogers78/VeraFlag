using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class FeatureFlagEnvironmentValue : ITenantEntity, IAuditable
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    
    public Guid FeatureFlagId { get; set; }
    public FeatureFlag? FeatureFlag { get; set; }

    public Guid ProjectEnvironmentId { get; set; }
    public ProjectEnvironment? ProjectEnvironment { get; set; }

    public bool IsEnabled { get; set; } = false;

    // For non-boolean flags or targeted rules (stored as JSON)
    public string Value { get; set; } = "true";
    public string TargetRulesJson { get; set; } = "[]";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string AuditIdentifier => $"FlagValue (FlagId:{FeatureFlagId}, EnvId:{ProjectEnvironmentId}, Enabled:{IsEnabled})";
}