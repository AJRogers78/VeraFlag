namespace ToggleVault.WebApi.DTOs;

public class SecretResponse
{
    public Guid Id { get; set; }
    public Guid ProjectEnvironmentId { get; set; }
    public string Key { get; set; } = String.Empty;
    public string Value { get; set; } = string.Empty;
    public int Version { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class SetSecretRequest
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}

public class BulkSetSecretsRequest
{
    public List<SetSecretRequest> Secrets { get; set; } = [];
}