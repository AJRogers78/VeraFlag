using Microsoft.EntityFrameworkCore;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.Infrastructure.Services;
using VeraFlag.WebApi.Providers;
using VeraFlag.WebApi.Middleware;
using VeraFlag.Infrastructure.Interceptors;

var builder = WebApplication.CreateBuilder(args);

// Add standard API controllers
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Register our Multi-Tenant Infrastructure Dependencies
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();
builder.Services.AddScoped<AuditInterceptor>();

// Register our Secret Encryption Service
builder.Services.AddSingleton<ISecretEncryptionService, AesSecretEncryptionService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// Configure PostgreSQLConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection String 'DefaultConnection' was not found.");
builder.Services.AddDbContext<VeraFlagDbContext>((sp, options) => {
    options.UseNpgsql(connectionString);
    options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
});


var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();
