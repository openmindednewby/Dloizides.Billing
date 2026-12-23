using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

/// <summary>The billing ledger store in schema billing; usage, seat and price rows are append-only in Postgres.</summary>
public sealed class BillingDbContext : DbContext
{
    public const string Schema = "billing";

    public BillingDbContext(DbContextOptions<BillingDbContext> options)
        : base(options)
    {
    }

    public DbSet<BillingAccount> Accounts => Set<BillingAccount>();

    public DbSet<PriceSchedule> PriceSchedules => Set<PriceSchedule>();

    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();

    public DbSet<SeatChange> SeatChanges => Set<SeatChange>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
    }
}
