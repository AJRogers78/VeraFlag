using System;

namespace AisleBee.WebApi.DTOs;

// What the user can send when creating a product
public class CreateProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public long PriceInCents { get; set; }
    public long CostInCents { get; set; }
    public int StockQuantity { get; set; }
}

// What we areturn to the user
public class ProductResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public long PriceInCents { get; set; }
    public long CostInCents { get; set; }
    public int StockQuantity { get; set; }
}