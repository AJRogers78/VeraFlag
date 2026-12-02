using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace VeraFlag.WebApi.Extensions;

public static class TelemetryExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddOpenTelemetryTracing()
        {
            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(serviceName: "VeraFlag.WebApi"))
                .WithTracing(tracing =>
                {
                    tracing
                        .AddAspNetCoreInstrumentation(options =>
                        {
                            // Filter out chatty polling paths from tracing
                            options.Filter = httpContext => !httpContext.Request.Path.StartsWithSegments("/health") &&
                                !httpContext.Request.Path.StartsWithSegments("/ping") &&
                                !httpContext.Request.Path.StartsWithSegments("/swagger") &&
                                !httpContext.Request.Path.StartsWithSegments("/openapi");
                        })
                        .AddEntityFrameworkCoreInstrumentation()
                        .AddConsoleExporter(); // Prints structured trace trees to console in Dev
                });

            return services;
        }
    }
}
