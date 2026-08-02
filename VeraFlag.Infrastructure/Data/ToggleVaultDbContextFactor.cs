using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using VeraFlag.Infrastructure.Interfaces;

namespace VeraFlag.Infrastructure.Data;

public class DesignTimeTenantProvider : ITenantProvider
{
    public Guid? GetTenantId() => Guid.Empty;
}

public class VeraFlagDbContextFactory : IDesignTimeDbContextFactory<VeraFlagDbContext>
{
    public VeraFlagDbContext CreateDbContext(string[] args)
    {
        // Find the appsettings.json file in the WebApi directory
        string basePath = Path.Combine(Directory.GetCurrentDirectory(), "../VeraFlag.WebApi");

        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=VeraFlag_db;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<VeraFlagDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(connectionString);

        return new VeraFlagDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());
    }
}
