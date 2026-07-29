using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using ToggleVault.Infrastructure.Interfaces;

namespace ToggleVault.Infrastructure.Data;

public class DesignTimeTenantProvider : ITenantProvider
{
    public Guid? GetTenantId() => Guid.Empty;
}

public class ToggleVaultDbContextFactory : IDesignTimeDbContextFactory<ToggleVaultDbContext>
{
    public ToggleVaultDbContext CreateDbContext(string[] args)
    {
        // Find the appsettings.json file in the WebApi directory
        string basePath = Path.Combine(Directory.GetCurrentDirectory(), "../ToggleVault.WebApi");

        IConfigurationRoot configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=ToggleVault_db;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<ToggleVaultDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(connectionString);

        return new ToggleVaultDbContext(optionsBuilder.Options, new DesignTimeTenantProvider());
    }
}
