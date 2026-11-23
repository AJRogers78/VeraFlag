using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.Infrastructure.Interfaces;
using VeraFlag.WebApi.Controllers;
using VeraFlag.WebApi.DTOs;
using VeraFlag.WebApi.Hubs;
using Xunit;

namespace VeraFlag.Tests.Controllers;

public class SecretsControllerTests
{
    // Helper method to create in-memory DbContext
    private static VeraFlagDbContext CreateDbContext(Guid? activeTenantId)
    {
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<VeraFlagDbContext> options = new DbContextOptionsBuilder<VeraFlagDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new VeraFlagDbContext(options, tenantProviderMock.Object);
    }

    private static Mock<ISecretEncryptionService> CreateEncryptionServiceMock()
    {
        Mock<ISecretEncryptionService> mock = new();
        mock.Setup(s => s.Encrypt(It.IsAny<string>())).Returns((string input) => $"encrypted_{input}");
        mock.Setup(s => s.Decrypt(It.IsAny<string>())).Returns((string input) => input.StartsWith("encrypted_", StringComparison.Ordinal) ? input["encrypted_".Length..] : input);
        return mock;
    }

    private static (Mock<IHubContext<FlagHub, IFlagUpdateClient>> HubContextMock, Mock<IFlagUpdateClient> ClientMock) CreateHubContextMock()
    {
        Mock<IHubContext<FlagHub, IFlagUpdateClient>> hubContextMock = new();
        Mock<IHubClients<IFlagUpdateClient>> mockClients = new();
        Mock<IFlagUpdateClient> mockClient = new();

        hubContextMock
            .Setup(x => x.Clients)
            .Returns(mockClients.Object);

        mockClients
            .Setup(x => x.Group(It.IsAny<string>()))
            .Returns(mockClient.Object);

        return (hubContextMock, mockClient);
    }

    private static SecretsController CreateController(
        VeraFlagDbContext dbContext,
        ISecretEncryptionService? encryptionService = null,
        IHubContext<FlagHub, IFlagUpdateClient>? hubContext = null)
    {
        ISecretEncryptionService resolvedEncryption = encryptionService ?? CreateEncryptionServiceMock().Object;
        IHubContext<FlagHub, IFlagUpdateClient> resolvedHubContext = hubContext ?? CreateHubContextMock().HubContextMock.Object;
        return new SecretsController(dbContext, resolvedEncryption, resolvedHubContext);
    }

    // ==================================================
    // GET: List Secrets for Environment
    // ==================================================
    [Fact]
    public async Task GetSecretsReturnsOkWithDecryptedSecretsForEnvironment()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production",
            Secrets =
            [
                new EnvironmentSecret
                {
                    Id = Guid.NewGuid(),
                    TenantId = activeTenantId,
                    Key = "API_KEY",
                    EncryptedValue = "encrypted_secret_123",
                    Version = 1,
                    UpdatedAt = DateTime.UtcNow
                },
                new EnvironmentSecret
                {
                    Id = Guid.NewGuid(),
                    TenantId = activeTenantId,
                    Key = "DB_PASS",
                    EncryptedValue = "encrypted_pass_456",
                    Version = 2,
                    UpdatedAt = DateTime.UtcNow
                }
            ]
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecrets(environment.Id);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<SecretResponse>> responsePayload = Assert.IsType<ApiResponse<List<SecretResponse>>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        List<SecretResponse> secrets = responsePayload.Payload;
        Assert.Equal(2, secrets.Count);
        Assert.Contains(secrets, s => s.Key == "API_KEY" && s.Value == "secret_123");
        Assert.Contains(secrets, s => s.Key == "DB_PASS" && s.Value == "pass_456");
    }

    [Fact]
    public async Task GetSecretsReturnsNotFoundWhenEnvironmentDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecrets(Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
        Assert.Equal("Environment not found.", errorPayload.Message);
    }

    [Fact]
    public async Task GetSecretsEnforcesTenantIsolation()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid foreignTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment foreignEnvironment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Name = "Foreign Env",
            Slug = "foreign-env"
        };

        await dbContext.ProjectEnvironments.AddAsync(foreignEnvironment);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecrets(foreignEnvironment.Id);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
    }

    // ==================================================
    // GET: Specific Secret By ID
    // ==================================================
    [Fact]
    public async Task GetSecretReturnsOkWhenSecretExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        Guid secretId = Guid.NewGuid();
        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Staging",
            Slug = "staging",
            Secrets =
            [
                new EnvironmentSecret
                {
                    Id = secretId,
                    TenantId = activeTenantId,
                    Key = "STRIPE_KEY",
                    EncryptedValue = "encrypted_sk_test_999",
                    Version = 1,
                    UpdatedAt = DateTime.UtcNow
                }
            ]
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecret(environment.Id, secretId);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<SecretResponse> responsePayload = Assert.IsType<ApiResponse<SecretResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        SecretResponse secret = responsePayload.Payload;
        Assert.Equal(secretId, secret.Id);
        Assert.Equal("STRIPE_KEY", secret.Key);
        Assert.Equal("sk_test_999", secret.Value);
    }

    [Fact]
    public async Task GetSecretReturnsNotFoundWhenEnvironmentNotFound()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecret(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Environment not found.", errorPayload.Message);
    }

    [Fact]
    public async Task GetSecretReturnsNotFoundWhenSecretNotFoundInEnvironment()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.GetSecret(environment.Id, Guid.NewGuid());

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Secret not found.", errorPayload.Message);
    }

    // ==================================================
    // POST: Set Secret (UPSERT)
    // ==================================================
    [Fact]
    public async Task SetSecretCreatesNewSecretWhenKeyDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        (Mock<IHubContext<FlagHub, IFlagUpdateClient>> hubContextMock, Mock<IFlagUpdateClient> clientMock) = CreateHubContextMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object, hubContextMock.Object);
        SetSecretRequest request = new()
        {
            Key = "jwt_secret_key",
            Value = "super-secret-jwt-token"
        };

        // Act
        IActionResult actionResult = await controller.SetSecret(environment.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<SecretResponse> responsePayload = Assert.IsType<ApiResponse<SecretResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        SecretResponse secret = responsePayload.Payload;
        Assert.Equal("JWT_SECRET_KEY", secret.Key);
        Assert.Equal("super-secret-jwt-token", secret.Value);
        Assert.Equal(1, secret.Version);

        EnvironmentSecret? dbSecret = await dbContext.EnvironmentSecrets.FirstOrDefaultAsync(s => s.Id == secret.Id);
        Assert.NotNull(dbSecret);
        Assert.Equal("encrypted_super-secret-jwt-token", dbSecret.EncryptedValue);

        clientMock.Verify(c => c.OnSecretUpdated(
            environment.Id,
            "JWT_SECRET_KEY",
            1
        ), Times.Once);
    }

    [Fact]
    public async Task SetSecretUpdatesExistingSecretWhenKeyExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        EnvironmentSecret existingSecret = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectEnvironmentId = environment.Id,
            Key = "DATABASE_URL",
            EncryptedValue = "encrypted_old_conn_string",
            Version = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.EnvironmentSecrets.AddAsync(existingSecret);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);
        SetSecretRequest request = new()
        {
            Key = "database_url",
            Value = "new_conn_string"
        };

        // Act
        IActionResult actionResult = await controller.SetSecret(environment.Id, request);

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<SecretResponse> responsePayload = Assert.IsType<ApiResponse<SecretResponse>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.NotNull(responsePayload.Payload);
        SecretResponse secret = responsePayload.Payload;
        Assert.Equal("DATABASE_URL", secret.Key);
        Assert.Equal(2, secret.Version);

        EnvironmentSecret? dbSecret = await dbContext.EnvironmentSecrets.FirstOrDefaultAsync(s => s.Id == existingSecret.Id);
        Assert.NotNull(dbSecret);
        Assert.Equal("encrypted_new_conn_string", dbSecret.EncryptedValue);
        Assert.Equal(2, dbSecret.Version);
    }

    [Fact]
    public async Task SetSecretReturnsNotFoundWhenEnvironmentDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        SetSecretRequest request = new()
        {
            Key = "NEW_KEY",
            Value = "val"
        };

        // Act
        IActionResult actionResult = await controller.SetSecret(Guid.NewGuid(), request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Environment not found.", errorPayload.Message);
    }

    [Fact]
    public async Task SetSecretReturnsNotFoundWhenTenantContextNotProvided()
    {
        // Arrange
        VeraFlagDbContext dbContext = CreateDbContext(null); // Blank tenant context
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        Guid environmentId = Guid.NewGuid();
        ProjectEnvironment environment = new()
        {
            Id = environmentId,
            TenantId = Guid.NewGuid(),
            Name = "Production",
            Slug = "production"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);
        SetSecretRequest request = new()
        {
            Key = "API_KEY",
            Value = "value"
        };

        // Act
        IActionResult actionResult = await controller.SetSecret(environmentId, request);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
    }

    // ==================================================
    // DELETE: Delete Secret
    // ==================================================
    [Fact]
    public async Task DeleteSecretReturnsOkWhenSecretExists()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment environment = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Production",
            Slug = "production"
        };

        EnvironmentSecret secret = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            ProjectEnvironmentId = environment.Id,
            Key = "API_KEY",
            EncryptedValue = "encrypted_val"
        };

        await dbContext.ProjectEnvironments.AddAsync(environment);
        await dbContext.EnvironmentSecrets.AddAsync(secret);
        await dbContext.SaveChangesWithoutGuardAsync();

        (Mock<IHubContext<FlagHub, IFlagUpdateClient>> hubContextMock, Mock<IFlagUpdateClient> clientMock) = CreateHubContextMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object, hubContextMock.Object);

        // Act
        IActionResult actionResult = await controller.DeleteSecret(environment.Id, "api_key");

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<string> responsePayload = Assert.IsType<ApiResponse<string>>(okResult.Value);
        Assert.True(responsePayload.Success);
        Assert.Contains("API_KEY", responsePayload.Payload);

        EnvironmentSecret? dbSecret = await dbContext.EnvironmentSecrets.FirstOrDefaultAsync(s => s.Id == secret.Id);
        Assert.Null(dbSecret);

        clientMock.Verify(c => c.OnSecretUpdated(
            environment.Id,
            "API_KEY",
            0
        ), Times.Once);
    }

    [Fact]
    public async Task DeleteSecretReturnsNotFoundWhenSecretDoesNotExist()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();
        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.DeleteSecret(Guid.NewGuid(), "NON_EXISTENT_KEY");

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.Equal("Secret not found.", errorPayload.Message);
    }

    [Fact]
    public async Task DeleteSecretEnforcesTenantIsolation()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Guid foreignTenantId = Guid.NewGuid();
        VeraFlagDbContext dbContext = CreateDbContext(activeTenantId);
        Mock<ISecretEncryptionService> encryptionMock = CreateEncryptionServiceMock();

        ProjectEnvironment foreignEnv = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Name = "Foreign Env",
            Slug = "foreign-env"
        };

        EnvironmentSecret foreignSecret = new()
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            ProjectEnvironmentId = foreignEnv.Id,
            Key = "SECRET_KEY",
            EncryptedValue = "enc"
        };

        await dbContext.ProjectEnvironments.AddAsync(foreignEnv);
        await dbContext.EnvironmentSecrets.AddAsync(foreignSecret);
        await dbContext.SaveChangesWithoutGuardAsync();

        SecretsController controller = CreateController(dbContext, encryptionMock.Object);

        // Act
        IActionResult actionResult = await controller.DeleteSecret(foreignEnv.Id, "SECRET_KEY");

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Success);
    }
}