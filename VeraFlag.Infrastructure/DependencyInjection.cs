using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interceptors;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.Infrastructure.Services;

namespace VeraFlag.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureServices(IConfiguration configuration)
        {
            string connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection String 'DefaultConnection' was not found.");

            // System Time Provider (.NET 8+ / .NET 10 standard)
            services.AddSingleton(TimeProvider.System);

            // Multi-Tenant & Interceptor Services
            services.AddScoped<ITenantProvider, TenantProvider>();
            services.AddScoped<AuditInterceptor>();

            // Secret Encryption & Authentication Services
            services.AddSingleton<ISecretEncryptionService, AesSecretEncryptionService>();
            services.AddScoped<IAuthService, AuthService>();

            // Database Context
            services.AddDbContext<VeraFlagDbContext>((IServiceProvider sp, DbContextOptionsBuilder options) =>
            {
                options.UseNpgsql(connectionString);
                options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
            });

            // Infrastructure Health Checks (Database)
            services.AddHealthChecks()
                .AddNpgSql(
                    connectionString: connectionString,
                    name: "postgresql",
                    failureStatus: HealthStatus.Unhealthy,
                    tags: ["db", "data"]);

            return services;
        }
    }
}
