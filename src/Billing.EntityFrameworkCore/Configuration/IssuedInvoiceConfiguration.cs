using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class IssuedInvoiceConfiguration : IEntityTypeConfiguration<IssuedInvoice>
{
    public void Configure(EntityTypeBuilder<IssuedInvoice> builder)
    {
        builder.ToTable("IssuedInvoices");
        builder.HasKey(invoice => invoice.Id);
        builder.Property(invoice => invoice.Number).HasMaxLength(LedgerMapping.NumberLength).IsRequired();
        builder.MapMonth(invoice => invoice.Month);
        builder.MapMoney(invoice => invoice.Net);
        builder.MapMoney(invoice => invoice.VatAmount);
        builder.MapMoney(invoice => invoice.Gross);
        builder.Property(invoice => invoice.Vat).HasJsonConversion().IsRequired();
        builder.MapActor(invoice => invoice.IssuedBy, "IssuedBy");
        builder.HasMany(invoice => invoice.Lines).WithOne().HasForeignKey(line => line.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(invoice => invoice.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InvoiceDraft>().WithMany().HasForeignKey(invoice => invoice.DraftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(invoice => invoice.Number).IsUnique();
        builder.HasIndex(invoice => invoice.DraftId).IsUnique();
        builder.HasIndex(invoice => new { invoice.AccountId, invoice.Month }).IsUnique();
    }
}
