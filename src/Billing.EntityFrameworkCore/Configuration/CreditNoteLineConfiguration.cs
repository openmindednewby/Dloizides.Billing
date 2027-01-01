using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class CreditNoteLineConfiguration : IEntityTypeConfiguration<CreditNoteLine>
{
    public void Configure(EntityTypeBuilder<CreditNoteLine> builder)
    {
        builder.ToTable("CreditNoteLines");
        builder.HasKey(line => line.Id);
        builder.MapChargeCode(line => line.Code);
        builder.Property(line => line.Name).HasMaxLength(LedgerMapping.LineNameLength);
        builder.Property(line => line.Quantity).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.Property(line => line.UnitAmount).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.MapMoney(line => line.Net);
        builder.HasOne<InvoiceLine>().WithMany().HasForeignKey(line => line.InvoiceLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(line => new { line.CreditNoteId, line.Position }).IsUnique();
    }
}
