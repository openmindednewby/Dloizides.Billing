using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class PaymentRecordConfiguration : IEntityTypeConfiguration<PaymentRecord>
{
    private const int ReferenceLength = 200;

    public void Configure(EntityTypeBuilder<PaymentRecord> builder)
    {
        builder.ToTable("PaymentRecords");
        builder.HasKey(payment => payment.Id);
        builder.MapMoney(payment => payment.Amount);
        builder.Property(payment => payment.Reference).HasMaxLength(ReferenceLength).IsRequired();
        builder.MapActor(payment => payment.RecordedBy, "RecordedBy");
        builder.HasOne<IssuedInvoice>().WithMany().HasForeignKey(payment => payment.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(payment => payment.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(payment => payment.InvoiceId);
        builder.Property(payment => payment.OperationId).HasDefaultValueSql(LedgerMapping.NewOperationIdSql);
        builder.HasIndex(payment => new { payment.AccountId, payment.OperationId }).IsUnique();
    }
}
