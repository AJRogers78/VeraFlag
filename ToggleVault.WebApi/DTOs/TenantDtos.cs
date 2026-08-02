using System;

namespace ToggleVault.WebApi.DTOs;

public class TenantResponse
{
    public Guid Id { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string SubscriptionTier { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalUsers { get; set; }
    public int TotalProjects { get; set; }
}

public class UpdateTenantRequest
{
    public required string OrganizationName { get; set; }
}

public class UpdateSubscriptionRequest
{
    public required string SubscriptionTier { get; set; } // "Free", "Team", "Enterprise"
}

public class RegisterTenantRequest
{
    // Tenant Details
    public required string OrganizationName { get; set; }

    // Initial Owner User Details
    public required string FirstName { get; set; }
    public string? MiddleName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public required string Username { get; set; }
    public required string Password { get; set; }
    public string? PhoneNumber { get; set; }
}

public class RegisterTenantResponse
{
    public Guid TenantId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string SubscriptionTier { get; set; } = string.Empty;
    public UserResponse OwnerUser { get; set; } = null!;
    public string RootApiKey { get; set; } = string.Empty; // Initial API key displayed ONCE upon signup
}
