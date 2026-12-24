using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class AccessHoldEventConfiguration : IEntityTypeConfiguration<AccessHoldEvent>
{
    private const int EnumLength = 20;
    private const int NoteLength = 500;

    public void Configure(EntityTypeBuilder<AccessHoldEvent> builder)
    {
        builder.ToTable("AccessHoldEvents");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Kind).HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(row => row.Reason).HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(row => row.Note).HasMaxLength(NoteLength).IsRequired();
        builder.MapActor(row => row.Actor, "Actor");
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(row => new { row.AccountId, row.Id });
        builder.Property(row => row.OperationId).HasDefaultValueSql(LedgerMapping.NewOperationIdSql);
        builder.HasIndex(row => new { row.AccountId, row.Kind, row.OperationId }).IsUnique();
    }
}
