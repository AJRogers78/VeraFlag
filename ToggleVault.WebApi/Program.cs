using Microsoft.EntityFrameworkCore;
using ToggleVault.Infrastructure.Data;
using ToggleVault.Infrastructure.Interfaces;
using ToggleVault.Infrastructure.Services;
using ToggleVault.WebApi.Providers;
using ToggleVault.WebApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add standard API controllers
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Register our Multi-Tenant Infrastructure Dependencies
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();

// Configure PostgreSQLConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection String 'DefaultConnection' was not found.");
builder.Services.AddDbContext<ToggleVaultDbContext>((sp, options) => {
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

builder.Services.AddSingleton<ISecretEncryptionService, AesSecretEncryptionService>();

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();
