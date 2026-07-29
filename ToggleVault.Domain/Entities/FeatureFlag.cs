using ToggleVault.Domain.Interfaces;

namespace ToggleVault.Domain.Entities;

public enum FlagType
{
    Boolean, // True/Flase,
    String, // Custom String Config
    Json // JSON Configuration Object
}

public class FeatureFlag : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Key { get; set; } = string.Empty; // e.g., "use_v2_checkout"
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; } = FlagType.Boolean;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties\
    public List<FeatureFlagEnvironmentValue> EnvironmentValues { get; set; } = [];
}