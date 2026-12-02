using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Tokens;

namespace VeraFlag.WebApi.Extensions;

public static class AuthenticationExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddJwtAuthentication(IConfiguration configuration)
        {
            string jwtSecret = configuration["JwtSettings:Secret"]
                ?? throw new InvalidOperationException("JWT Secret is missing in configuration.");
            string jwtIssuer = configuration["JwtSettings:Issuer"] ?? "VeraFlag.WebApi";
            string jwtAudience = configuration["JwtSettings:Audience"] ?? "VeraFlag.Clients";

            byte[] keyBytes = Encoding.UTF8.GetBytes(jwtSecret);

            services.AddAuthentication(options =>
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
                        // Check HttpOnly Cookie for JWT
                        if (context.Request.Cookies.TryGetValue("accessToken", out string? cookieToken))
                        {
                            context.Token = cookieToken;
                        }

                        // Check query string for SignalR WebSocket handshakes
                        StringValues accessToken = context.Request.Query["access_token"];
                        PathString path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrWhiteSpace(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

            // Register RBAC Authorization Policies
            services.AddAuthorizationBuilder()
                .AddPolicy("RequireOwner", policy => policy.RequireRole("Owner"))
                .AddPolicy("RequireAdmin", policy => policy.RequireRole("Owner", "Admin"))
                .AddPolicy("RequireDeveloper", policy => policy.RequireRole("Owner", "Admin", "Developer"))
                .AddPolicy("RequireMember", policy => policy.RequireRole("Owner", "Admin", "Developer", "Member"));

            return services;
        }
    }
}
