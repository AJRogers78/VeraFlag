using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using VeraFlag.Infrastructure.Interfaces;

namespace VeraFlag.Infrastructure.Services;

public class TenantProvider(IHttpContextAccessor httpContextAccessor) : ITenantProvider
{
    private readonly IHttpContextAccessor _httpContextAccess = httpContextAccessor;

    public Guid? GetTenantId()
    {
        HttpContext? httpContext = _httpContextAccess.HttpContext;
        if (httpContext is null) return null;

        // Check if the API Key Middleware already found the TenantId and attached it to the request
        if (httpContext.Items.TryGetValue("TenantId", out object? itemTenantId) && itemTenantId is Guid tenantGuid)
        {
            return tenantGuid;
        }

        // Check for TenantId embedded in JWT Claims
        string? claimTenantId = httpContext.User.FindFirstValue("TenantId");
        if (!string.IsNullOrWhiteSpace(claimTenantId) && Guid.TryParse(claimTenantId, out Guid jwtTenantGuid))
        {
            return jwtTenantGuid;
        }

        // Fallback: Look for an administrative HTTP header sent by the application
        if (httpContext.Request.Headers.TryGetValue("X-Tenant-Id", out StringValues tenantHeader))
        {
            if (Guid.TryParse(tenantHeader, out Guid tenantId))
            {
                return tenantId;
            }
        }

        return null; // Triggers TenantContextMissingException if a DB modification is attempted
    }
}
