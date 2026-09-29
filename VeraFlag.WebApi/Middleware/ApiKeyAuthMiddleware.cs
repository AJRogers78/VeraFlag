using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using VeraFlag.Infrastructure.Data;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Security.Claims;

namespace VeraFlag.WebApi.Middleware;

public class ApiKeyAuthMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;
    private const string ApiKeyHeaderName = "X-API-Key";

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider)
    {
        // If the request doesn't provide an API Key header, skip authentication and pass down the chain
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey))
        {
            await _next(context);
            return;
        }

        // Breaks circular dependency here by creatiing a localized database scope manually
        using (var scope = serviceProvider.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<VeraFlagDbContext>();

            string rawIncomingKey = extractedApiKey.ToString().Trim();
            rawIncomingKey = rawIncomingKey.Trim('"');

            // Hash the raw incoming key using SHA256 (Never compare raw strings against the database
            string hashedKey = ComputeSha512Hash(rawIncomingKey);

            // Query the database directly, bypassing the global query filter for this internal check
            var apiKeyRecord = await dbContext.ApiKeys
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(k => k.KeyHash == hashedKey && k.IsActive);

            if (apiKeyRecord == null || (apiKeyRecord.ExpiresAt.HasValue && apiKeyRecord.ExpiresAt.Value < DateTime.UtcNow))
            {
                context.Response.StatusCode = 401; // Unauthorized
                await context.Response.WriteAsync("Invalid or expired API Key.");
                return;
            }

            // Bind the matche TenantId to the request context items dictonary
            context.Items["TenantId"] = apiKeyRecord.TenantId;
            if (apiKeyRecord.ProjectEnvironmentId.HasValue)
            {
                context.Items["ProjectEnvironmentId"] = apiKeyRecord.ProjectEnvironmentId.Value;
            }

            // Construct a synthetic ClaimPrincipal for the API Key so [Authorize] atributes pass
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, apiKeyRecord.Id.ToString()),
                new(ClaimTypes.Name, $"ApiKey:{apiKeyRecord.KeyHash[..8]}"),
                new("TenantId", apiKeyRecord.TenantId.ToString()),
                // API Keys act as automated machine identities; assign Developer role for flag/secret reads
                new(ClaimTypes.Role, "Developer"),
                new("AuthMethod", "ApiKey")
            };

            var identity = new ClaimsIdentity(claims, "ApiKey");
            context.User = new ClaimsPrincipal(identity);
        }

        await _next(context);
    }

    private static string ComputeSha512Hash(string rawData)
    {
        byte[] bytes = SHA512.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new();
        foreach (byte b in bytes)
        {
            builder.Append(b.ToString("X2"));
        }
        return builder.ToString();
    }
}