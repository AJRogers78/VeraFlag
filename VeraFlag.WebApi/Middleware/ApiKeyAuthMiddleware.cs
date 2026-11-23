using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;

namespace VeraFlag.WebApi.Middleware;

public class ApiKeyAuthMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;
    private const string ApiKeyHeaderName = "X-API-Key";

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider, TimeProvider timeProvider)
    {
        // If the request doesn't provide an API Key header, skip authentication and pass down the chain
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out StringValues extractedApiKey))
        {
            await _next(context);
            return;
        }

        // Breaks circular dependency here by creating a localized database scope manually
        using (IServiceScope scope = serviceProvider.CreateScope())
        {
            VeraFlagDbContext dbContext = scope.ServiceProvider.GetRequiredService<VeraFlagDbContext>();

            string rawIncomingKey = extractedApiKey.ToString().Trim().Trim('"');

            // Hash the raw incoming key using SHA512 (Never compare raw strings against the database)
            string hashedKey = ComputeSha512Hash(rawIncomingKey);

            // Query the database directly, bypassing only the tenant query filter for this internal check
            ApiKey? apiKeyRecord = await dbContext.ApiKeys
                .IgnoreQueryFilters([VeraFlagDbContext.TenantFilterName])
                .FirstOrDefaultAsync(k => k.KeyHash == hashedKey && k.IsActive);

            DateTime utcNow = timeProvider.GetUtcNow().UtcDateTime;
            if (apiKeyRecord is null || (apiKeyRecord.ExpiresAt.HasValue && apiKeyRecord.ExpiresAt.Value < utcNow))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Invalid or expired API Key.");
                return;
            }

            // Bind the matched TenantId to the request context items dictionary
            context.Items["TenantId"] = apiKeyRecord.TenantId;
            if (apiKeyRecord.ProjectEnvironmentId.HasValue)
            {
                context.Items["ProjectEnvironmentId"] = apiKeyRecord.ProjectEnvironmentId.Value;
            }

            // Construct a synthetic ClaimsPrincipal for the API Key so [Authorize] attributes pass
            List<Claim> claims =
            [
                new Claim(ClaimTypes.NameIdentifier, apiKeyRecord.Id.ToString()),
                new Claim(ClaimTypes.Name, $"ApiKey:{apiKeyRecord.KeyHash[..8]}"),
                new Claim("TenantId", apiKeyRecord.TenantId.ToString()),
                // API Keys act as automated machine identities; assign Developer role for flag/secret reads
                new Claim(ClaimTypes.Role, "Developer"),
                new Claim("AuthMethod", "ApiKey")
            ];

            ClaimsIdentity identity = new(claims, "ApiKey");
            context.User = new ClaimsPrincipal(identity);
        }

        await _next(context);
    }

    private static string ComputeSha512Hash(string rawData)
    {
        return Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(rawData)));
    }
}
