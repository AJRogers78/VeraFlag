using ToggleVault.Domain.Interfaces;

namespace ToggleVault.Domain.Entities;

public class ProjectEnvironment : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Name { get; set; } = string.Empty; // "Development", "Production"
    public string Slug { get; set; } = string.Empty; // "dev", "prod"
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;  

    // Navigation Properties
    public List<EnvironmentSecret> Secrets { get; set; } = [];
    public List<ApiKey> ApiKeys { get; set; } = [];
}