using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AisleBee.Infrastructure.Data;
using AisleBee.Domain.Entities;
using AisleBee.WebApi.DTOs;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.IdentityModel.Tokens.Jwt;

namespace AisleBee.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(AisleBeeDbContext context) : ControllerBase
{
    private readonly AisleBeeDbContext _context = context;

    // =====================================================
    // GET: api/products
    // Retrives all Products for the authenticated tenant.
    // =====================================================
    [HttpGet]
    public async Task<IActionResult> GetAllProducts()
    {
        // The EF Core Global Query filter applies the WHERE Clause automatically based on the API key
        var products = await _context.Products
            .Select(p => new ProductResponse
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                PriceInCents = p.PriceInCents,
                CostInCents = p.CostInCents,
                StockQuantity = p.StockQuantity
            })
            .ToListAsync();

        return Ok(new ApiResponse<List<ProductResponse>> { Payload = products });
    }

    // =====================================================
    // GET: api/products/{id}
    // Retrieves a specific product by its ID.
    // =====================================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetProductById([FromRoute] Guid id)
    {
        // If a user guesses an ID belonging to another tenant, this returns null
        // because the global filter prevents records from being found.
        Product? product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return NotFound(new ApiErrorResponse { Status = false, Message = "Product not found." });
        }

        var response = new ProductResponse
        {
            Id = product.Id,
            Name = product.Name,
            Sku = product.Sku,
            PriceInCents = product.PriceInCents,
            CostInCents = product.CostInCents,
            StockQuantity = product.StockQuantity
        };

        return Ok(new ApiResponse<ProductResponse> { Payload = response });
    }

    // =====================================================
    // POST: api/products
    // Creates a new product mapped to the current tenant.
    // =====================================================
    [HttpPost]
    public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest req)
    {
        // Map the safe DTO to our secure database entity
        var newProduct = new Product
        {
            Id = Guid.NewGuid(),
            Name = req.Name,
            Sku = req.Sku,
            PriceInCents = req.PriceInCents,
            CostInCents = req.CostInCents,
            StockQuantity = req.StockQuantity
        };

        await _context.Products.AddAsync(newProduct);
        await _context.SaveChangesAsync(); // This triggers the guard, injecting the TenantId

        var responsePayload = new ProductResponse
        {
            Id = newProduct.Id,
            Name = newProduct.Name,
            Sku = newProduct.Sku,
            PriceInCents = newProduct.PriceInCents,
            CostInCents = newProduct.CostInCents,
            StockQuantity = newProduct.StockQuantity
        };

        // Return a 201 Created Response with the URL to fetch the new resource
        return CreatedAtAction(
            nameof(GetProductById),
            new { id = newProduct.Id },
            new ApiResponse<ProductResponse> { Payload = responsePayload });
    }
}
