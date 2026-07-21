using AisleBee.Domain.Interfaces;

namespace AisleBee.Domain.Entities;

public class Order : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public long TotalAmountInCents { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<OrderItem> Items { get; set; } = [];
}

public class OrderItem : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public long PriceAtSaleInCents { get; set; } // Protects historical data if price changes later
}

public enum OrderStatus
{
    Pending,
    Paid,
    Processing,
    Shipped,
    Cancelled
}
