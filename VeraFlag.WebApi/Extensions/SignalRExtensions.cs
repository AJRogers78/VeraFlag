using Microsoft.AspNetCore.Authentication.JwtBearer;
using VeraFlag.WebApi.Hubs;

namespace VeraFlag.WebApi.Extensions;

public static class SignalRExtensions
{
    public static IServiceCollection AddVeraFlagSignalR(this IServiceCollection services)
    {
        services.AddSignalR();
        return services;
    }

    public static WebApplication MapVeraFlagSignalR(this WebApplication app)
    {
        app.MapHub<FlagHub>("/hubs/flags");
        return app;
    }
}
