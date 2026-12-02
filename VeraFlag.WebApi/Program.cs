using VeraFlag.Infrastructure;
using VeraFlag.WebApi.Extensions;
using VeraFlag.WebApi.Middleware;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add standard API controllers, HttpContextAccessor, and global exception handling
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Layer & Feature Registrations
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddApiRateLimiting();
builder.Services.AddVeraFlagSignalR();
builder.Services.AddOpenTelemetryTracing();
builder.Services.AddSwaggerDocumentation();

WebApplication app = builder.Build();

// Swagger UI & OpenAPI 3.1 document in Development
if (app.Environment.IsDevelopment())
{
    app.UseSwaggerDocumentation();
}

app.UseHttpsRedirection();

// Observability Endpoints: Ping & Health Checks
app.MapApplicationHealthChecks();

// Middleware Pipeline
app.UseExceptionHandler();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapVeraFlagSignalR();

app.Run();
