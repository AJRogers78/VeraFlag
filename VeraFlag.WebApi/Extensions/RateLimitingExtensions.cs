using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace VeraFlag.WebApi.Extensions;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Strict IP limit for unauthenticated login/register routes (10 requests per minute)
            options.AddPolicy("auth-strict", (HttpContext httpContext) =>
            {
                string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0 // Reject immediately when exhausted
                });
            });

            // Tenant / Key Token Bucket for General API & SDK Eval (burst up to 100, refills 20/sec)
            options.AddPolicy("api-token-bucket", (HttpContext httpContext) =>
            {
                string partitionKey = httpContext.Items["TenantId"]?.ToString()
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anonymous";

                return RateLimitPartition.GetTokenBucketLimiter(partitionKey, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = 100,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                    TokensPerPeriod = 20,
                    AutoReplenishment = true,
                    QueueLimit = 2
                });
            });

            // Custom 429 JSON response payload
            options.OnRejected = async (OnRejectedContext context, CancellationToken token) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    "{\"success\": false, \"message\": \"Rate limit exceeded. Please throttle your requests.\"}",

                    token);
            };
        });

        return services;
    }
}
