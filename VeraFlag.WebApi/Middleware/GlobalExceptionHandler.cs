using Microsoft.AspNetCore.Diagnostics;
using VeraFlag.Domain.Exceptions;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Middleware;

public sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is TenantContextMissingException tenantException)
        {
            // Specifically log tenant security guard violation aggressively
            LogTenantGuardTripped(_logger, tenantException, httpContext.Request.Path);
            await WriteErrorResponseAsync(httpContext, StatusCodes.Status400BadRequest, tenantException.Message, cancellationToken);
            return true;
        }

        // Log full stack trace internally for debugging, but hide details from the user
        LogUnhandledException(_logger, exception, httpContext.Request.Path);

        const string userFriendlyMessage = "An unexpected error occurred while processing your request. Please try again later.";
        await WriteErrorResponseAsync(httpContext, StatusCodes.Status500InternalServerError, userFriendlyMessage, cancellationToken);
        return true;
    }

    private static Task WriteErrorResponseAsync(
        HttpContext httpContext,
        int statusCode,
        string clientMessage,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = statusCode;

        ApiErrorResponse errorResponse = new()
        {
            Success = false,
            Message = clientMessage
        };

        return httpContext.Response.WriteAsJsonAsync(errorResponse, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tenant security guard tripped at path: {Path}")]
    private static partial void LogTenantGuardTripped(ILogger logger, Exception exception, PathString path);

    [LoggerMessage(Level = LogLevel.Error, Message = "An unhandled exception occurred during request execution on path: {Path}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, PathString path);
}
