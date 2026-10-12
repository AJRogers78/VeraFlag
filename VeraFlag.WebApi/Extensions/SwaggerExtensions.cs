using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace VeraFlag.WebApi.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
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

        return services;
    }

    public static IApplicationBuilder UseSwaggerDocumentation(this IApplicationBuilder app)
    {
        app.UseSwagger();
        app.UseSwaggerUI((SwaggerUIOptions c) =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "VeraFlag API v1");
            c.DisplayRequestDuration();
        });

        return app;
    }
}
