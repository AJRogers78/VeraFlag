using AisleBee.Domain.Interfaces;

namespace AisleBee.Domain.Entities;

public class Product : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public long PriceInCents { get; set; } // Used for retail math
    public long CostInCents { get; set; } // Crucial for tracking profit margins automatically
    public int StockQuantity { get; set; }
    public List<ProductComponent> Components { get; set; } = [];
}
