using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.Infrastructure.Services;
using VeraFlag.WebApi.Middleware;
using VeraFlag.Infrastructure.Interceptors;
using System.Text;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add standard API controllers
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Register our Multi-Tenant Infrastructure Dependencies
builder.Services.AddScoped<ITenantProvider, TenantProvider>();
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

string jwtSecret = builder.Configuration["JwtSettings:Secret"]
    ?? throw new InvalidOperationException("JWT Secret is missing in configuration.");
string jwtIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "VeraFlag.WebApi";
string jwtAudience = builder.Configuration["JwtSettings:Audience"] ?? "VeraFlag.Clients";

byte[] keyBytes = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = true;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30) // Low tolerance for expired tokens
    };

    // Support extracting JWT from HttpOnly cookie if Authorization header is absent
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.Request.Cookies.TryGetValue("accessToken", out var cookieToken))
            {
                context.Token = cookieToken;
            }
            return Task.CompletedTask;
        }
    };
});

// Register RBAC Authorization Policies
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("RequireOwner", policy => policy.RequireRole("Owner"))
    .AddPolicy("RequireAdmin", policy => policy.RequireRole("Owner", "Admin"))
    .AddPolicy("RequireDeveloper", policy => policy.RequireRole("Owner", "Admin", "Developer"))
    .AddPolicy("RequireMember", policy => policy.RequireRole("Owner", "Admin", "Developer", "Member"));

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
