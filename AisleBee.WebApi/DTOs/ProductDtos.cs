using System;
using System.Collections.Generic;

namespace AisleBee.WebApi.DTOs;

public class CreateProductComponentRequest
{
    public Guid? ComponentProductId { get; set; }
    public string ComponentType { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long CostInCents { get; set; }
    public decimal Quantity { get; set; }
    public decimal ScrapFactor { get; set; }
}

public class ProductComponentResponse
{
    public Guid Id { get; set; }
    public Guid ParentProductId { get; set; }
    public Guid? ComponentProductId { get; set; }
    public string ComponentType { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long CostInCents { get; set; }
    public decimal Quantity { get; set; }
    public decimal ScrapFactor { get; set; }
}

// What the user can send when creating a product
public class CreateProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public long PriceInCents { get; set; }
    public long CostInCents { get; set; }
    public int StockQuantity { get; set; }
    public List<CreateProductComponentRequest> Components { get; set; } = [];
}

// What we return to the user
public class ProductResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public long PriceInCents { get; set; }
    public long CostInCents { get; set; }
    public int StockQuantity { get; set; }
    public List<ProductComponentResponse> Components { get; set; } = [];
}