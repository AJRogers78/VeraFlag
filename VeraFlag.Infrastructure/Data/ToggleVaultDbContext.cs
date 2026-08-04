using Microsoft.EntityFrameworkCore;
using VeraFlag.Domain.Entities;
using VeraFlag.Domain.Interfaces;
using VeraFlag.Domain.Exceptions;
using VeraFlag.Infrastructure.Interfaces;

namespace VeraFlag.Infrastructure.Data
{
    public class VeraFlagDbContext(DbContextOptions<VeraFlagDbContext> options, ITenantProvider tenantProvider) : DbContext(options)
    {
        private readonly ITenantProvider _tenantProvider = tenantProvider;

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<User> Users => Set<User>();
        public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
        public DbSet<Project> Projects => Set<Project>();
        public DbSet<ProjectEnvironment> ProjectEnvironments => Set<ProjectEnvironment>();
        public DbSet<EnvironmentSecret> EnvironmentSecrets => Set<EnvironmentSecret>();
        public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
        public DbSet<FeatureFlagEnvironmentValue> FeatureFlagEnvironmentValues => Set<FeatureFlagEnvironmentValue>();
        public DbSet<AuditLogs> AuditLogs => Set<AuditLogs>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ===============================
            // Global Tenant Query Filters
            // ===============================
            modelBuilder.Entity<ApiKey>().HasQueryFilter(k => k.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<User>().HasQueryFilter(u => u.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<Project>().HasQueryFilter(p => p.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<ProjectEnvironment>().HasQueryFilter(e => e.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<EnvironmentSecret>().HasQueryFilter(s => s.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<FeatureFlag>().HasQueryFilter(f => f.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<FeatureFlagEnvironmentValue>().HasQueryFilter(f => f.TenantId == _tenantProvider.GetTenantId());
            modelBuilder.Entity<AuditLogs>().HasQueryFilter(a => a.TenantId == _tenantProvider.GetTenantId());

            // ===============================
            // Relationships & Indexes
            // ===============================
            modelBuilder.Entity<Tenant>()
                .HasMany(t => t.Users)
                .WithOne(u => u.Tenant)
                .HasForeignKey(u => u.TenantId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Project>()
                .HasMany(p => p.Environments)
                .WithOne(e => e.Project)
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Project>()
                .HasMany(p => p.FeatureFlags)
                .WithOne(f => f.Project)
                .HasForeignKey(f => f.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FeatureFlag>()
                .HasMany(f => f.EnvironmentValues)
                .WithOne(v => v.FeatureFlag)
                .HasForeignKey(v => v.FeatureFlagId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProjectEnvironment>()
                .HasMany<FeatureFlagEnvironmentValue>()
                .WithOne(v => v.ProjectEnvironment)
                .HasForeignKey(v => v.ProjectEnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProjectEnvironment>()
                .HasMany(e => e.Secrets)
                .WithOne(s => s.ProjectEnvironment)
                .HasForeignKey(s => s.ProjectEnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===============================
            // Compound Unique Indexes
            // ===============================
            modelBuilder.Entity<User>()
                .HasIndex(u => new { u.TenantId, u.Email })
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => new { u.TenantId, u.Username })
                .IsUnique();

            modelBuilder.Entity<Project>()
                .HasIndex(p => new { p.TenantId, p.Slug })
                .IsUnique();

            modelBuilder.Entity<EnvironmentSecret>()
                .HasIndex(s => new { s.ProjectEnvironmentId, s.Key })
                .IsUnique();

            modelBuilder.Entity<FeatureFlag>()
                .HasIndex(f => new { f.ProjectId, f.Key })
                .IsUnique();

            modelBuilder.Entity<FeatureFlagEnvironmentValue>()
                .HasIndex(v => new { v.FeatureFlagId, v.ProjectEnvironmentId })
                .IsUnique();

            modelBuilder.Entity<ApiKey>()
                .HasIndex(k => k.KeyHash)
                .IsUnique();

            modelBuilder.Entity<AuditLogs>()
                .HasIndex(a => new { a.TenantId, a.Timestamp });

            modelBuilder.Entity<AuditLogs>()
                .HasIndex(a => new { a.TenantId, a.ResourceType, a.ResourceId });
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
            Guid? activeTenantId = _tenantProvider.GetTenantId();

            foreach (Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry in ChangeTracker.Entries())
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
