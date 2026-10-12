using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace VeraFlag.WebApi.Extensions;

public static class HealthCheckExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static WebApplication MapApplicationHealthChecks(this WebApplication app)
    {
        app.MapGet("/ping", () => Results.Ok(new { status = "pong", timestamp = DateTime.UtcNow }))
            .AllowAnonymous();

        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            AllowCachingResponses = false,
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";

                var payload = new
                {
                    status = report.Status.ToString(),
                    totalDurationMs = report.TotalDuration.TotalMilliseconds,
                    entries = report.Entries.Select(e => new
                    {
                        dependency = e.Key,
                        status = e.Value.Status.ToString(),
                        durationMs = e.Value.Duration.TotalMilliseconds,
                        error = e.Value.Exception?.Message
                    })
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
            }
        }).AllowAnonymous();

        return app;
    }
}
