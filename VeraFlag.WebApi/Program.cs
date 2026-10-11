using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.Infrastructure.Services;
using VeraFlag.WebApi.Middleware;
using VeraFlag.Infrastructure.Interceptors;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using System.Text.Json;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

var jsonOpts = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true
};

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
string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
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
            if (context.Request.Cookies.TryGetValue("accessToken", out string? cookieToken))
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

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Strict IP limit for unauthenticated login/register routes (10 requests per minute)
    options.AddPolicy("auth-strict", httpContext =>
    {
        string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0 // Reject immediately when exhausted
        });
    });

    // Tenant / Key Token Bucket for General API & SDK Eval (burst up to 100, refills 20/sec)
    options.AddPolicy("api-token-bucket", httpContext =>
    {
        string partitionKey = httpContext.Items["TenantId"]?.ToString()
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetTokenBucketLimiter(partitionKey, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            TokensPerPeriod = 20,
            AutoReplenishment = true,
            QueueLimit = 2
        });
    });

    // Custom 429 JSON response payload
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            "{\"success\": false, \"message\": \"Rate limit exceeded. Please throttle your requests.\"}", 
            token);
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "VeraFlag Engine API",
        Version = "v1",
        Description = "Multi-tenant feature flag and secrets management API."
    });

    // Define JWT Bearer Scheme
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your valid JWT access token. Example: 'eyJhbGciDi..'"
    });

    // Define API Key Scheme
    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Name = "X-Api-Key",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Enter your raw environment or root API key. Example: 'vf_live'"
    });

    // Add Global Security Requirements
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document),
            new List<string>()
        },
        {
            new OpenApiSecuritySchemeReference("ApiKey", document),
            new List<string>()
        }
    });
});

WebApplication app = builder.Build();

// Set environment-based Routing and Swagger Behavior
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "VeraFlag API v1");
        c.DisplayRequestDuration();
    });

    // Force non-HTTPS in local dev for easy testing
    app.UseHttpsRedirection();
} else
{
    // In Staging/Production,force HTTPS
    app.UseHttpsRedirection();
}

app.UseMiddleware<GlobalExceptionMiddleware>();
// Activates the custom API Key validation layer
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/health", async () => Results.Ok(new
{
    Status = "healthy",
    Message = "VeraFlag Engine is online and ready to serve requests.",
    Timestamp = DateTime.UtcNow,
    Environment = app.Environment.EnvironmentName
}))
    .AllowAnonymous();
app.MapGet("/ping", async () => Results.Ok(new
{
    Status = "pong",
    Timestamp = DateTime.UtcNow,
    Environment = app.Environment.EnvironmentName
}))
    .AllowAnonymous();

app.Run();
