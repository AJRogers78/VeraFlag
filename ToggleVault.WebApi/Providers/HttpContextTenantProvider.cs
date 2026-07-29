using ToggleVault.Infrastructure.Interfaces;
using Microsoft.AspNetCore.Http;
using System;

namespace ToggleVault.WebApi.Providers;

public class HttpContextTenantProvider(IHttpContextAccessor httpContextAccessor) : ITenantProvider
{
    private readonly IHttpContextAccessor _httpContextAccess = httpContextAccessor;

    public Guid? GetTenantId()
    {
        var httpContext = _httpContextAccess.HttpContext;
        if (httpContext == null) return null;

        // Check if the API Key Middleware already found the TenantId and attached it to the request
        if (httpContext.Items.TryGetValue("TenantId", out var itemTenantId) && itemTenantId is Guid tenantGuid)
        {
            return tenantGuid;
        }

        // Fallback: Look for an administrative HTTP header sent by the application
        if (httpContext.Request.Headers.TryGetValue("X-Tenant-Id", out var tenantHeader))
        {
            if (Guid.TryParse(tenantHeader, out var tenantId))
            {
                return tenantId;
            }
        }

        return null; // Triggers the TenantContextMixxingException if a DB modification is attempted
    }
}
