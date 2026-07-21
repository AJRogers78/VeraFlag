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

        AisleBeeDbContext context = new AisleBeeDbContext(options, tenantProviderMock.Object);

        Product product1 = new Product
        {
            Id = Guid.NewGuid(),
            TenantId = activeTenantId,
            Name = "Product A1",
            Sku = "SKU-A1",
            PriceInCents = 1000,
            CostInCents = 500,
            StockQuantity = 10
        };

        Product product2 = new Product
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

        ProductsController controller = new ProductsController(context);

        // Act
        IActionResult actionResult = await controller.GetAllProducts();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProductResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProductResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProductResponse> products = responsePayload.Payload;
        Assert.Equal(2, products.Count);
        Assert.All(products, (ProductResponse p) => Assert.True(p.Id == product1.Id || p.Id == product2.Id));
    }

    [Fact]
    public async Task GetAllProducts_EnforcesTenantIsolation()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new Mock<ITenantProvider>();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new AisleBeeDbContext(options, tenantProviderMock.Object);

        Product tenantAProduct = new Product
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            Name = "Tenant A Item",
            Sku = "TA-001",
            PriceInCents = 1500,
            CostInCents = 800,
            StockQuantity = 5
        };

        Product tenantBProduct = new Product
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

        ProductsController controller = new ProductsController(context);

        // Act
        IActionResult actionResult = await controller.GetAllProducts();

        // Assert
        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
        ApiResponse<List<ProductResponse>> responsePayload = Assert.IsType<ApiResponse<List<ProductResponse>>>(okResult.Value);
        Assert.NotNull(responsePayload.Payload);
        List<ProductResponse> products = responsePayload.Payload;

        Assert.Single(products);
        Assert.Equal(tenantAProduct.Id, products[0].Id);
        Assert.DoesNotContain(products, (ProductResponse p) => p.Id == tenantBProduct.Id);
    }

    [Fact]
    public async Task GetProductById_ReturnsNotFound_WhenProductBelongsToAnotherTenant()
    {
        // Arrange
        Guid tenantAId = Guid.NewGuid();
        Guid tenantBId = Guid.NewGuid();

        Mock<ITenantProvider> tenantProviderMock = new Mock<ITenantProvider>();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns(tenantAId);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new AisleBeeDbContext(options, tenantProviderMock.Object);

        Product tenantBProduct = new Product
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

        ProductsController controller = new ProductsController(context);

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
        Mock<ITenantProvider> tenantProviderMock = new Mock<ITenantProvider>();
        tenantProviderMock.Setup(tp => tp.GetTenantId()).Returns((Guid?)null);

        DbContextOptions<AisleBeeDbContext> options = new DbContextOptionsBuilder<AisleBeeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        AisleBeeDbContext context = new AisleBeeDbContext(options, tenantProviderMock.Object);

        ProductsController controller = new ProductsController(context);

        CreateProductRequest requestPayload = new CreateProductRequest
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
}
