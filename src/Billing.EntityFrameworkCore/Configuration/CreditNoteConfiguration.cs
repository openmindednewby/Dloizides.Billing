using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    private const int ReasonLength = 500;

    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        builder.ToTable("CreditNotes");
        builder.HasKey(note => note.Id);
        builder.Property(note => note.Number).HasMaxLength(LedgerMapping.NumberLength).IsRequired();
        builder.Property(note => note.Reason).HasMaxLength(ReasonLength).IsRequired();
        builder.MapMoney(note => note.Net);
        builder.MapMoney(note => note.VatAmount);
        builder.MapMoney(note => note.Gross);
        builder.Property(note => note.Vat).HasJsonConversion().IsRequired();
        builder.MapActor(note => note.IssuedBy, "IssuedBy");
        builder.HasMany(note => note.Lines).WithOne().HasForeignKey(line => line.CreditNoteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IssuedInvoice>().WithMany().HasForeignKey(note => note.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(note => note.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(note => note.Number).IsUnique();
        builder.HasIndex(note => note.InvoiceId);
        builder.Property(note => note.OperationId).HasDefaultValueSql(LedgerMapping.NewOperationIdSql);
        builder.HasIndex(note => new { note.AccountId, note.OperationId }).IsUnique();
    }
}
