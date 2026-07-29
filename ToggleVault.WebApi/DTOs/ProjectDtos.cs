using System;
using System.Collections.Generic;
using ToggleVault.Domain.Entities;

namespace ToggleVault.WebApi.DTOs;

public class ProjectResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<ProjectEnvironmentResponse> Environments { get; set; } = [];
    public List<FeatureFlagResponse> FeatureFlags { get; set; } = [];
}

public class ProjectEnvironmentResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class FeatureFlagResponse
{
    public Guid Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; }
}

public class CreateProjectRequest
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<ProjectEnvironmentDto>? Environments { get; set; }
    public List<FeatureFlag>? FeatureFlags { get; set; }
}

public class ProjectEnvironmentDto
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
}

public class UpdateProjectEnvironmentDto
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
}

public class EnvironmentSecretDto
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}

public class CreateFeatureFlagDto
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public FlagType Type { get; set; } = FlagType.Boolean;
}

public class UpdateFeatureFlagDto
{
    public required string Key { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    public FlagType Type { get; set; } = FlagType.Boolean;
}

public class UpdateProjectRequest
{
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<UpdateProjectEnvironmentDto>? Environments { get; set; }
    public List<UpdateFeatureFlagDto>? FeatureFlags { get; set; }
}