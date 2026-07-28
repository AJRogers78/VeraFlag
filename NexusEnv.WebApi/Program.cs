using Microsoft.EntityFrameworkCore;
using NexusEnv.Infrastructure.Data;
using NexusEnv.Infrastructure.Interfaces;
using NexusEnv.WebApi.Providers;
using NexusEnv.WebApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add standard API controllers
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Register our Multi-Tenant Infrastructure Dependencies
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();

// Configure PostgreSQLConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection String 'DefaultConnection' was not found.");
builder.Services.AddDbContext<NexusEnvDbContext>((sp, options) => {
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();
