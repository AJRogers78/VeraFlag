using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using VeraFlag.Domain.Exceptions;
using VeraFlag.WebApi.DTOs;
using VeraFlag.WebApi.Middleware;
using Xunit;

namespace VeraFlag.Tests.Middleware;

public class GlobalExceptionHandlerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task TryHandleAsyncTenantContextMissingExceptionReturns400WithApiErrorResponse()
    {
        // Arrange
        Mock<ILogger<GlobalExceptionHandler>> loggerMock = new();
        GlobalExceptionHandler handler = new(loggerMock.Object);

        DefaultHttpContext httpContext = new();
        httpContext.Request.Path = "/api/projects";
        using MemoryStream responseBody = new();
        httpContext.Response.Body = responseBody;

        TenantContextMissingException exception = new();

        // Act
        bool handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);

        responseBody.Seek(0, SeekOrigin.Begin);
        ApiErrorResponse? payload = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(responseBody, JsonOptions);
        Assert.NotNull(payload);
        Assert.False(payload.Success);
        Assert.Equal(exception.Message, payload.Message);
    }

    [Fact]
    public async Task TryHandleAsyncUnhandledExceptionReturns500WithGenericApiErrorResponse()
    {
        // Arrange
        Mock<ILogger<GlobalExceptionHandler>> loggerMock = new();
        GlobalExceptionHandler handler = new(loggerMock.Object);

        DefaultHttpContext httpContext = new();
        httpContext.Request.Path = "/api/projects";
        using MemoryStream responseBody = new();
        httpContext.Response.Body = responseBody;

        InvalidOperationException exception = new("Sensitive internal database failure");

        // Act
        bool handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);

        responseBody.Seek(0, SeekOrigin.Begin);
        ApiErrorResponse? payload = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(responseBody, JsonOptions);
        Assert.NotNull(payload);
        Assert.False(payload.Success);
        Assert.DoesNotContain("Sensitive internal database failure", payload.Message);
        Assert.Contains("unexpected error occurred", payload.Message);
    }
}
