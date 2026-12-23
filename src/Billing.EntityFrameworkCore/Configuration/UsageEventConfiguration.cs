using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class UsageEventConfiguration : IEntityTypeConfiguration<UsageEvent>
{
    public void Configure(EntityTypeBuilder<UsageEvent> builder)
    {
        builder.ToTable("UsageEvents");
        builder.HasKey(usage => usage.Id);
        builder.MapChargeCode(usage => usage.Code);
        builder.Property(usage => usage.SubjectId).HasMaxLength(LedgerMapping.IdLength).IsRequired();
        builder.Property(usage => usage.Channel).HasMaxLength(LedgerMapping.ChannelLength).IsRequired();
        builder.Property(usage => usage.UnitPriceInForce).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.MapActor(usage => usage.Actor, "Actor");
        builder.Property(usage => usage.ActorIsParent).HasDefaultValue(value: false);
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(usage => usage.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(usage => new { usage.AccountId, usage.Code, usage.SubjectId }).IsUnique();
    }
}
