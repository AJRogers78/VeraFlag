using System;
using System.Collections.Generic;
using System.Text;

namespace AisleBee.Domain.Entities;

public class Tenant
{
    public Guid Id { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string SubscriptionTier { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; }
    // Navigation Properties (EF Core uses these to understand database relationships)
    public List<ApiKey> ApiKeys { get; set; } = [];
}
