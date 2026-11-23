using System.Reflection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.Extensions;
using Xunit;

namespace VeraFlag.Tests.Extensions;

public class AuthenticationExtensionsTests
{
    [Fact]
    public async Task JwtBearerOnMessageReceivedUsesQueryStringAccessTokenForHubsPath()
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            ["JwtSettings:Secret"] = "SuperSecretJwtSigningKeyForTestingOnly12345!",
            ["JwtSettings:Issuer"] = "VeraFlag.TestIssuer",
            ["JwtSettings:Audience"] = "VeraFlag.TestAudience"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        ServiceCollection services = new();
        services.AddJwtAuthentication(configuration);

        using ServiceProvider provider = services.BuildServiceProvider();
        IOptionsMonitor<JwtBearerOptions> optionsMonitor = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>();
        JwtBearerOptions options = optionsMonitor.Get(JwtBearerDefaults.AuthenticationScheme);

        DefaultHttpContext httpContext = new();
        httpContext.Request.Path = "/hubs/flags";
        httpContext.Request.QueryString = new QueryString("?access_token=signalr_query_jwt");

        AuthenticationScheme scheme = new(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
        MessageReceivedContext messageContext = new(httpContext, scheme, options);

        // Act
        await options.Events.OnMessageReceived(messageContext);

        // Assert
        Assert.Equal("signalr_query_jwt", messageContext.Token);
    }

    [Fact]
    public void DeleteFlagRouteTemplateDoesNotStartWithLeadingSlash()
    {
        // Arrange
        MethodInfo? method = typeof(FeatureFlagsController).GetMethod(nameof(FeatureFlagsController.DeleteFlag));
        Assert.NotNull(method);

        HttpDeleteAttribute? deleteAttribute = method.GetCustomAttribute<HttpDeleteAttribute>();

        // Assert
        Assert.NotNull(deleteAttribute);
        Assert.Equal("{id:guid}", deleteAttribute.Template);
    }
}
