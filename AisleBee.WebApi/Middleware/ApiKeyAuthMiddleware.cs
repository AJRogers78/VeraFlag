using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using AisleBee.Infrastructure.Data;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace AisleBee.WebApi.Middleware;

public class ApiKeyAuthMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;
    private const string ApiKeyHeaderName = "X-API-Key";

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider)
    {
        // If the request doesn't provide an API Key header, skip authentication and pass down the chain
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey))
        {
            Console.WriteLine($"Extracted API Key {extractedApiKey}");
            await _next(context);
            return;
        }

        // Breaks circular dependency here by creatiing a localized database scope manually
        using (var scope = serviceProvider.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AisleBeeDbContext>();

            string rawIncomingKey = extractedApiKey.ToString().Trim();
            rawIncomingKey = rawIncomingKey.Trim('"');

            // Hash the raw incoming key using SHA256 (Never compare raw strings against the database
            string hashedKey = ComputeSha256Hash(rawIncomingKey);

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
        }

        await _next(context);
    }

    private static string ComputeSha256Hash(string rawData)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new();
        for (int i = 0; i < bytes.Length; i++)
        {
            builder.Append(bytes[i].ToString("x2"));
        }
        return builder.ToString();
    }
}