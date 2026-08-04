using System;

namespace VeraFlag.WebApi.DTOs;

public class ProjectEnvironmentResponse
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int SecretCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateProjectEnvironmentRequest
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
}

public class UpdateProjectEnvironmentRequest
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
}
