using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class EnvironmentSecret : ITenantEntity, IAuditable
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid ProjectEnvironmentId { get; set; }
    public ProjectEnvironment? ProjectEnvironment { get; set; }

    public string Key { get; set; } = string.Empty; // e.g., "DATABASE_URL" or "STRIPE_SECRET_KEY"
    public string EncryptedValue { get; set; } = string.Empty; // Encrypted ciphertext
    public int Version { get; set; } = 1;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string AuditIdentifier => $"Secret:{Key} (EnvId:{ProjectEnvironmentId}, v{Version})";
}