using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class SeatChangeConfiguration : IEntityTypeConfiguration<SeatChange>
{
    private const int KindLength = 10;

    public void Configure(EntityTypeBuilder<SeatChange> builder)
    {
        builder.ToTable("SeatChanges");
        builder.HasKey(change => change.Id);
        builder.Property(change => change.SeatId).HasMaxLength(LedgerMapping.IdLength).IsRequired();
        builder.Property(change => change.Kind).HasConversion<string>().HasMaxLength(KindLength);
        builder.MapActor(change => change.Actor, "Actor");
        builder.Property(change => change.Channel).HasMaxLength(LedgerMapping.ChannelLength).IsRequired().HasDefaultValue(LedgerMapping.UnknownChannel);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(change => change.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(change => new { change.AccountId, change.SeatId, change.AtUtc });
    }
}
