using AisleBee.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace AisleBee.Domain.Entities;
    public class ApiKey : ITenantEntity
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public Tenant? Tenant { get; set; }
        public string KeyHash { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ExpiresAt { get; set; }
        public bool IsActive { get; set; }
    }

    public class Product : ITenantEntity
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Sku { get; set; } = string.Empty;
        public long PriceInCents { get; set; } // Used for retail math
        public long CostInCents { get; set; } // Crucial for tracking profit margins automatically
        public int StockQuantity { get; set; }
    }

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

