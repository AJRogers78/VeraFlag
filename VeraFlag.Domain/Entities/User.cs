using VeraFlag.Domain.Interfaces;

namespace VeraFlag.Domain.Entities;

public class User : ITenantEntity, IAuditable
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } =string.Empty;

    // Password management & authentication placeholders
    public string PasswordHash { get; set; } = string.Empty;

    // Optional Contact & Profile Metadata
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }

    public string Role { get; set; } = "Member"; // "Owner", "Admin", "Developer", "Member"
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    // Audit metadata
    public DateTime? LastUpdatedAt { get; set; }

    public string AuditIdentifier => $"User:{Email} ({FirstName} {LastName}, Role:{Role})";
}