using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace VeraFlag.WebApi.Extensions;

public static class HealthCheckExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private sealed record PingResponse(string Status, DateTime Timestamp);

    private sealed record HealthCheckEntryResponse(
        string Dependency,
        string Status,
        double DurationMs,
        string? Error);

    private sealed record HealthCheckResponse(
        string Status,
        double TotalDurationMs,
        IEnumerable<HealthCheckEntryResponse> Entries);

    extension(WebApplication app)
    {
        public WebApplication MapApplicationHealthChecks()
        {
            app.MapGet("/ping", (TimeProvider timeProvider) =>
                Results.Ok(new PingResponse("pong", timeProvider.GetUtcNow().UtcDateTime)))
                .AllowAnonymous();

            app.MapHealthChecks("/health", new HealthCheckOptions
            {
                AllowCachingResponses = false,
                ResponseWriter = async (context, report) =>
                {
                    context.Response.ContentType = "application/json";

                    HealthCheckResponse payload = new(
                        Status: report.Status.ToString(),
                        TotalDurationMs: report.TotalDuration.TotalMilliseconds,
                        Entries: report.Entries.Select(e => new HealthCheckEntryResponse(
                            Dependency: e.Key,
                            Status: e.Value.Status.ToString(),
                            DurationMs: e.Value.Duration.TotalMilliseconds,
                            Error: e.Value.Exception?.Message)));

                    await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
                }
            }).AllowAnonymous();

            return app;
        }
    }
}
