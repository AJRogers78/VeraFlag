using System;

namespace ToggleVault.WebApi.DTOs;

public class ApiKeyResponse
{
    public Guid Id { get; set; }
    public Guid? ProjectEnvironmentId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

public class CreateApiKeyRequest
{
    public required string Description { get; set; }
    public Guid? ProjectEnvironmentId { get; set; }
    public int? ExpirationDays { get; set; } // Optional TTL
}

public class CreateApiKeyResponse
{
    public required ApiKeyResponse KeyInfo { get; set; }
    public required string RawApiKey { get; set; } // Displayed to the user ONCE
}
