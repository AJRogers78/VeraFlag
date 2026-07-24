using AisleBee.Domain.Interfaces;

namespace AisleBee.Domain.Entities;

public class ProductComponent : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ParentProductId { get; set; }
    public Product? ParentProduct { get; set; }
    public Guid? ComponentProductId { get; set; }
    public Product? ComponentProduct { get; set; }
    public string ComponentType { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long CostInCents { get; set; }
    public decimal Quantity { get; set; }
    public decimal ScrapFactor { get; set; }
}