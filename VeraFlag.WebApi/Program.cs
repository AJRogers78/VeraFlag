using VeraFlag.Infrastructure;
using VeraFlag.WebApi.Extensions;
using VeraFlag.WebApi.Middleware;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add standard API controllers & HttpContextAccessor
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Layer & Feature Registrations
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddApiRateLimiting();
builder.Services.AddOpenTelemetryTracing();
builder.Services.AddSwaggerDocumentation();

WebApplication app = builder.Build();

// Swagger UI in Development
if (app.Environment.IsDevelopment())
{
    app.UseSwaggerDocumentation();
    app.UseHttpsRedirection();
}
else
{
    app.UseHttpsRedirection();
}

// Observability Endpoints: Ping & Health Checks
app.MapApplicationHealthChecks();

// Middleware Pipeline
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
