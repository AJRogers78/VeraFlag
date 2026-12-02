using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace VeraFlag.WebApi.Extensions;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "False positive for multiple C# 14 extension blocks in one static class.")]
public static class SwaggerExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSwaggerDocumentation()
        {
            services.AddOpenApi("v1", options =>
            {
                options.AddDocumentTransformer((document, _, _) =>
                {
                    document.Info = new OpenApiInfo
                    {
                        Title = "VeraFlag Engine API",
                        Version = "v1",
                        Description = "Multi-tenant feature flag and secrets management API."
                    };

                    document.Components ??= new OpenApiComponents();
                    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

                    // Define JWT Bearer Scheme
                    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
                    {
                        Name = "Authorization",
                        Type = SecuritySchemeType.Http,
                        Scheme = "Bearer",
                        BearerFormat = "JWT",
                        In = ParameterLocation.Header,
                        Description = "Enter your valid JWT access token. Example: 'eyJhbGciDi..'"
                    };

                    // Define API Key Scheme
                    document.Components.SecuritySchemes["ApiKey"] = new OpenApiSecurityScheme
                    {
                        Name = "X-Api-Key",
                        Type = SecuritySchemeType.ApiKey,
                        In = ParameterLocation.Header,
                        Description = "Enter your raw environment or root API key. Example: 'vf_live'"
                    };

                    // Add Global Security Requirements
                    document.Security ??= [];
                    document.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
                        [new OpenApiSecuritySchemeReference("ApiKey", document)] = []
                    });

                    return Task.CompletedTask;
                });
            });

            return services;
        }
    }

    extension(WebApplication app)
    {
        public WebApplication UseSwaggerDocumentation()
        {
            app.MapOpenApi();
            app.UseSwaggerUI(c =>

            {
                c.SwaggerEndpoint("/openapi/v1.json", "VeraFlag API v1");
                c.DisplayRequestDuration();
            });

            return app;
        }
    }
}
