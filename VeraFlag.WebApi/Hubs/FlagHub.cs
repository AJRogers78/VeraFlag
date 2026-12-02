using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace VeraFlag.WebApi.Hubs;

[Authorize(Policy = "RequireMember")]
public class FlagHub : Hub<IFlagUpdateClient>
{
    // Clients invoke this to subscribe to updates for a specific environment
    public async Task JoinEnvironment(Guid environmentId)
    {
        string? tenantId = Context.User?.FindFirstValue("TenantId");
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            Context.Abort();
            return;
        }

        // Isolate group by Tenant + Evironment so no tenant can snoop on another
        string groupName = $"tenant:{tenantId}:env:{environmentId}";
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
    }

    public async Task LeaveEnvironment(Guid environmentId)
    {
        string? tenantId = Context.User?.FindFirstValue("TenantId");
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            string groupName = $"tenant:{tenantId}:env:{environmentId}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        }
    }
}