using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class InvoiceDraftConfiguration : IEntityTypeConfiguration<InvoiceDraft>
{
    public void Configure(EntityTypeBuilder<InvoiceDraft> builder)
    {
        builder.ToTable("InvoiceDrafts");
        builder.HasKey(draft => draft.Id);
        builder.MapMonth(draft => draft.Month);
        builder.Property(draft => draft.Lines).HasJsonConversion().IsRequired();
        builder.Property(draft => draft.Warnings).HasJsonConversion().IsRequired();
        builder.MapMoney(draft => draft.Net);
        builder.MapMoney(draft => draft.VatAmount);
        builder.MapMoney(draft => draft.Gross);
        builder.Property(draft => draft.IssuedInvoiceNumber).HasMaxLength(LedgerMapping.NumberLength);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(draft => draft.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(draft => new { draft.AccountId, draft.Month }).IsUnique();
    }
}
