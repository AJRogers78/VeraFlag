using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using AisleBee.Infrastructure.Interfaces;

namespace AisleBee.Infrastructure.Data;

public class DesignTimeTenantProvider : ITenantProvider
{
    public Guid? GetTenantId() => Guid.Empty;
}

public class AisleBeeDbContextFactory : IDesignTimeDbContextFactory<AisleBeeDbContext>
{
    public AisleBeeDbContext CreateDbContext(string[] args)
    {
        // Find the appsettings.json file in the WebApi directory
        string basePath = Path.Combine(Directory.GetCurrentDirectory(), "../AisleBee.WebApi");

        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=aislebee_db;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<AisleBeeDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(connectionString);

        return new AisleBeeDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());
    }
}
