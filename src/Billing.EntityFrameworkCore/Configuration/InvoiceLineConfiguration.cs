using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.HasKey(line => line.Id);
        builder.MapChargeCode(line => line.Code);
        builder.Property(line => line.Name).HasMaxLength(LedgerMapping.LineNameLength);
        builder.Property(line => line.Quantity).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.Property(line => line.UnitAmount).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.MapMoney(line => line.Net);
        builder.Property(line => line.LedgerRowIds).IsRequired();
        builder.HasIndex(line => new { line.InvoiceId, line.Position }).IsUnique();
    }
}
