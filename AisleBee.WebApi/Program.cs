using Microsoft.EntityFrameworkCore;
using AisleBee.Infrastructure.Data;
using AisleBee.Infrastructure.Interfaces;
using AisleBee.WebApi.Providers;
using AisleBee.WebApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add standard API controllers
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Register our Multi-Tenant Infrastructure Dependencies
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();

// Configure PostgreSQLConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection String 'DefaultConnection' was not found.");
builder.Services.AddDbContext<AisleBeeDbContext>((sp, options) => {
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();
