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

    public DbSet<ExtraCharge> ExtraCharges => Set<ExtraCharge>();

    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();

    public DbSet<SeatChange> SeatChanges => Set<SeatChange>();

    public DbSet<BillingSetting> BillingSettings => Set<BillingSetting>();

    public DbSet<InvoiceDraft> InvoiceDrafts => Set<InvoiceDraft>();

    public DbSet<IssuedInvoice> IssuedInvoices => Set<IssuedInvoice>();

    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    public DbSet<DocumentSeries> DocumentSeries => Set<DocumentSeries>();

    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();

    public DbSet<CreditNoteLine> CreditNoteLines => Set<CreditNoteLine>();

    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();

    public DbSet<AccessHoldEvent> AccessHoldEvents => Set<AccessHoldEvent>();

    public DbSet<SentReminder> SentReminders => Set<SentReminder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
    }
}
