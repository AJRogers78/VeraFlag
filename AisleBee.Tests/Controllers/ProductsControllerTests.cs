using AisleBee.Domain.Entities;
using AisleBee.Domain.Exceptions;
using AisleBee.Infrastructure.Data;
using AisleBee.Infrastructure.Interfaces;
using AisleBee.WebApi.Controllers;
using AisleBee.WebApi.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace AisleBee.Tests.Controllers;

public class ProductsControllerTests
{
    [Fact]
    public async Task GetAllProducts_ReturnsOk_WithWrappedPayloadForActiveTenant()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new(options, tenantProviderMock.Object);

        Product product1 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Product A1",
            Sku = "SKU-A1",
            PriceInCents = 1000,
            CostInCents = 500,
            StockQuantity = 10
        };

        Product product2 = new()
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Product A2",
            Sku = "SKU-A2",
            PriceInCents = 2000,
            CostInCents = 1000,
            StockQuantity = 20
        };

        await context.Products.AddRangeAsync(product1, product2);
        await context.SaveChangesWithoutGuardAsync();

        ProductsController controller = new(context);

        // Act
        IActionResult actionResult = await controller.GetAllProducts();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProductResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProductResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProductResponse> products = responsePayload.Payload;
        Assert.Equal(2, products.Count);
        Assert.All(products, p => Assert.True(p.Id == product1.Id || p.Id == product2.Id));
    }

    [Fact]
    public async Task GetAllProducts_EnforcesTenantIsolation()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new(options, tenantProviderMock.Object);

        Product tenantAProduct = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            Name = "Tenant A Item",
            Sku = "TA-001",
            PriceInCents = 1500,
            CostInCents = 800,
            StockQuantity = 5
        };

        Product tenantBProduct = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantBId,
            Name = "Tenant B Item",
            Sku = "TB-001",
            PriceInCents = 2500,
            CostInCents = 1200,
            StockQuantity = 15
        };

        await context.Products.AddRangeAsync(tenantAProduct, tenantBProduct);
        await context.SaveChangesWithoutGuardAsync();

        ProductsController controller = new(context);

        // Act
        IActionResult actionResult = await controller.GetAllProducts();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProductResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProductResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProductResponse> products = responsePayload.Payload;

        Assert.Single(products);
        Assert.Equal(tenantAProduct.Id, products[0].Id);
        Assert.DoesNotContain(products, p => p.Id == tenantBProduct.Id);
    }

    [Fact]
    public async Task GetProductById_ReturnsNotFound_WhenProductBelongsToAnotherTenant()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new(options, tenantProviderMock.Object);

        Product tenantBProduct = new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantBId,
            Name = "Tenant B Product",
            Sku = "SKU-TB-999",
            PriceInCents = 3000,
            CostInCents = 1500,
            StockQuantity = 50
        };

        await context.Products.AddAsync(tenantBProduct);
        await context.SaveChangesWithoutGuardAsync();

        ProductsController controller = new(context);

        // Act
        IActionResult actionResult = await controller.GetProductById(tenantBProduct.Id);

        // Assert
        NotFoundObjectResult notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        ApiErrorResponse errorPayload = Assert.IsType<ApiErrorResponse>(notFoundResult.Value);
        Assert.False(errorPayload.Status);
        Assert.Equal("Product not found.", errorPayload.Message);
    }

    [Fact]
    public async Task CreateProduct_ThrowsTenantContextMissingException_WhenTenantContextIsNull()
    {
        // Arrange
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new(options, tenantProviderMock.Object);

        ProductsController controller = new(context);

        CreateProductRequest requestPayload = new()

        {
            Name = "Orphaned Product",
            Sku = "ORPH-123",
            PriceInCents = 1999,
            CostInCents = 999,
            StockQuantity = 100
        };

        // Act & Assert
        await Assert.ThrowsAsync<TenantContextMissingException>(async () =>
        {
            await controller.CreateProduct(requestPayload);
        });
    }

    [Fact]
    public async Task CreateProduct_WithComponents_ReturnsCreated_WithMappedComponentsAndTenantId()
    {
        // Arrange
        Guid activeTenantId = Guid.NewGuid();
        Mock<ITenantProvider> tenantProviderMock = new();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(activeTenantId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new(options, tenantProviderMock.Object);

        ProductsController controller = new(context);

        CreateProductRequest requestPayload = new()

        {
            Name = "Custom Oak Desk",
            Sku = "DSK-OAK-01",
            PriceInCents = 120000,
            CostInCents = 45000,
            StockQuantity = 5,
            Components =
            [
                new CreateProductComponentRequest
                {
                    ComponentType = "RawMaterial",
                    Name = "Oak Wood Plank",
                    CostInCents = 15000,
                    Quantity = 4.0m,
                    ScrapFactor = 0.05m
                },
                new CreateProductComponentRequest
                {
                    ComponentType = "Hardware",
                    Name = "Steel Desk Legs",
                    CostInCents = 20000,
                    Quantity = 2.0m,
                    ScrapFactor = 0.0m
                }
            ]
        };

        // Act
        IActionResult actionResult = await controller.CreateProduct(requestPayload);

        // Assert
        CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
        ApiResponse<ProductResponse> responsePayload = Assert.IsType<ApiResponse<ProductResponse>>(createdResult.Value);
        Assert.NotNull(responsePayload.Payload);

        ProductResponse product = responsePayload.Payload;
        Assert.Equal("Custom Oak Desk", product.Name);
        Assert.Equal(2, product.Components.Count);
        Assert.Equal("Oak Wood Plank", product.Components[0].Name);
        Assert.Equal(15000, product.Components[0].CostInCents);
        Assert.Equal(0.05m, product.Components[0].ScrapFactor);

        // Verify entity persisted in database has active TenantId auto-injected
        Product? dbProduct = await context.Products.Include(p => p.Components).FirstOrDefaultAsync(p => p.Id == product.Id);
        Assert.NotNull(dbProduct);
        Assert.Equal(activeTenantId, dbProduct.TenantId);
        Assert.All(dbProduct.Components, c => Assert.Equal(activeTenantId, c.TenantId));
    }
}
