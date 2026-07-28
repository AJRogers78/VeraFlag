using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using NexusEnv.Infrastructure.Interfaces;

namespace NexusEnv.Infrastructure.Data;

public class DesignTimeTenantProvider : ITenantProvider
{
    public Guid? GetTenantId() => Guid.Empty;
}

public class NexusEnvDbContextFactory : IDesignTimeDbContextFactory<NexusEnvDbContext>
{
    public NexusEnvDbContext CreateDbContext(string[] args)
    {
        // Find the appsettings.json file in the WebApi directory
        string basePath = Path.Combine(Directory.GetCurrentDirectory(), "../NexusEnv.WebApi");

        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=NexusEnv_db;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<NexusEnvDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(connectionString);

        return new NexusEnvDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());
    }
}
