using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using AisleBee.Domain.Exceptions;
using AisleBee.WebApi.DTOs;
using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace AisleBee.WebApi.Middleware;
public class GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
{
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

        var errorResponse = new ApiErrorResponse
        {
            Message = clientMessage
        };

        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        return httpContext.Response.WriteAsync(JsonSerializer.Serialize(errorResponse, jsonOptions));
    }
}
