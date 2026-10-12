using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class ApiKey : ITenantEntity, IAuditable
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    // Nullable so Admin keys can access all environments, while SDK keys are restricted to one Environment
    public Guid? ProjectEnvironmentId { get; set; }
    public ProjectEnvironment? ProjectEnvironment { get; set; }

    public string KeyHash { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public bool IsActive { get; set; }

    // IAuditable interface requirement
    public string AuditIdentifier => $"ApiKey:{Id} (EnvId:{ProjectEnvironmentId?.ToString() ?? "Global"}, Description:{Description})";
}