using System.Diagnostics.CodeAnalysis;
using VeraFlag.WebApi.Hubs;

namespace VeraFlag.WebApi.Extensions;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "False positive for multiple C# 14 extension blocks in one static class.")]
public static class SignalRExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddVeraFlagSignalR()
        {
            services.AddSignalR();
            return services;
        }
    }

    extension(WebApplication app)
    {
        public WebApplication MapVeraFlagSignalR()
        {
            app.MapHub<FlagHub>("/hubs/flags");
            return app;
        }
    }
}
