using Microsoft.EntityFrameworkCore;
using AisleBee.Domain.Entities;
using AisleBee.Domain.Interfaces;
using AisleBee.Domain.Exceptions;
using AisleBee.Infrastructure.Interfaces;


namespace AisleBee.Infrastructure.Data
{
    public class AisleBeeDbContext(DbContextOptions<AisleBeeDbContext> options, ITenantProvider tenantProvider) : DbContext(options)
    {
        private readonly ITenantProvider _tenantProvider = tenantProvider;

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ==================================
            // Configure Core Tenant Hierarchy
            // ==================================
            modelBuilder.Entity<Tenant>()
                .HasMany(t => t.ApiKeys)
                .WithOne(t => t.Tenant)
                .HasForeignKey(k => k.TenantId)
                .OnDelete(DeleteBehavior.Restrict); // Prevents accidental deletion of a tenant if they have active keys

            // Enforce multi-tenant query layers automatically
            modelBuilder.Entity<ApiKey>().HasQueryFilter(k => k.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<Product>().HasQueryFilter(p => p.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<Order>().HasQueryFilter(o => o.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<OrderItem>().HasQueryFilter(oi => oi.TenantId == _tenantProvider.GetTenantId());

            // Compound indexes keep lookups fast across thousands of tenants
            modelBuilder.Entity<ApiKey>().HasIndex(k => new { k.TenantId, k.Id });
            modelBuilder.Entity<ApiKey>().HasIndex(k => k.KeyHash).IsUnique(); // Speeds up API middleware lookup
            modelBuilder.Entity<Product>().HasIndex(p => new { p.TenantId, p.Id });
            modelBuilder.Entity<Order>().HasIndex(o => new { o.TenantId, o.Id });
        }

        public override int SaveChanges()
        {
            EnforceTenantGuard();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            EnforceTenantGuard();
            return base.SaveChangesAsync(cancellationToken);
        }

        public Task<int> SaveChangesWithoutGuardAsync(CancellationToken cancellationToken = default)
        {
            return base.SaveChangesAsync(cancellationToken);
        }

        private void EnforceTenantGuard()
        {
            var activeTenantId = _tenantProvider.GetTenantId();

            foreach (var entry in ChangeTracker.Entries())
            {   
                if (entry.Entity is ITenantEntity tenantEntity)
                {
                    // Catch reads/writes attempts to execute on a blank context
                    if (activeTenantId == null || activeTenantId == Guid.Empty)
                    {
                        throw new TenantContextMissingException();
                    }

                    // On Creation, automatically inject the TenantId so the dev doesn't have to manually specify it
                    if (entry.State == EntityState.Added)
                    {
                        tenantEntity.TenantId = activeTenantId.Value;
                    }
                }
            }
        }
    }
}
