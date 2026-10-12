using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class Project : ITenantEntity, IAuditable
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty; // e.g., "storefront-app"
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    public List<ProjectEnvironment> Environments { get; set; } = [];
    public List<FeatureFlag> FeatureFlags { get; set; } = [];

    public string AuditIdentifier => $"Project:{Slug} ({Name}, Id:{Id})";
}