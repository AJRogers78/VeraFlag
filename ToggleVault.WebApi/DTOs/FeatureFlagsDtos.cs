using System;
using System.Collections.Generic;
using ToggleVault.Domain.Entities;

namespace ToggleVault.WebApi.DTOs;

public class FeatureFlagResponse
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<FeatureFlagEnvironmentValueResponse> EnvironmentValues { get; set; } = [];
}

public class FeatureFlagEnvironmentValueResponse
{
    public Guid Id { get; set; }
    public Guid ProjectEnvironmentId { get; set; }
    public string EnvironmentName { get; set; } = string.Empty;
    public string EnvironmentSlug { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Value { get; set; } = string.Empty;
    public string TargetRulesJson { get; set; } = "[]";
    public DateTime UpdatedAt { get; set; }
}

public class CreateFeatureFlagRequest
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; } = FlagType.Boolean;
}

public class UpdateFeatureFlagRequest
{
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; }
}

public class SetEnvironmentFlagValueRequest
{
    public bool IsEnabled { get; set; }
    public string Value { get; set; } = string.Empty;
    public string TargetRulesJson { get; set; } = "[]";
}

public class FlagEvaluationResponse
{
    public string Key { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Value { get; set; } = "true";
    public FlagType Type { get; set; } = FlagType.Boolean;
}
