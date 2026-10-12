namespace VeraFlag.WebApi.Middleware;

public class CorrelationMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;
    private const string CorrelationHeader = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationMiddleware> logger)
    {
        // Use client provided correlation ID or generate a fresh GUID
        string correlationId = context.Request.Headers[CorrelationHeader].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");

        // Echo is back in the response headers
        context.Response.Headers[CorrelationHeader] = correlationId;

        // Push into the logger scope so every subsequent log line includes this CorrelationId
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }
}