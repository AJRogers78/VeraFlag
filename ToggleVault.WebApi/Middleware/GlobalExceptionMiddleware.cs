using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ToggleVault.Domain.Exceptions;
using ToggleVault.WebApi.DTOs;
using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace ToggleVault.WebApi.Middleware;
public class GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next = next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger = logger;

    public async Task InvokeAsync(HttpContext httpContext)
    {
        try
        {
            await _next(httpContext);
        }
        catch (TenantContextMissingException ex)
        {
            // Specifically log tenant security guard violation aggressively
            _logger.LogWarning(ex, "tenant security guard tripped at path: {path}", httpContext.Request.Path);
            await HandleExceptionAsync(httpContext, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (Exception ex)
        {
            // Log full stack trace internally for debugging, but hide details from the user
            _logger.LogError(ex, "An unhandled exception occured during request execution on path: {path}", httpContext.Request.Path);

            string userFriendlyMessage = "An unexpected error occured while processing yoru request. Please try again later.";
            await HandleExceptionAsync(httpContext, StatusCodes.Status500InternalServerError, userFriendlyMessage);
        }
    }

    private static Task HandleExceptionAsync(HttpContext httpContext, int statusCode, string clientMessage)
    {
        httpContext.Response.ContentType = "application/json";
        httpContext.Response.StatusCode = statusCode;

        ApiErrorResponse errorResponse = new()
        {
            Message = clientMessage
        };

        return httpContext.Response.WriteAsync(JsonSerializer.Serialize(errorResponse, _jsonOptions));
    }
}
