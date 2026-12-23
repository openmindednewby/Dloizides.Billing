using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class PriceScheduleConfiguration : IEntityTypeConfiguration<PriceSchedule>
{
    private const int CurrencyLength = 3;

    public void Configure(EntityTypeBuilder<PriceSchedule> builder)
    {
        builder.ToTable("PriceSchedules");
        builder.HasKey(price => price.Id);
        builder.MapChargeCode(price => price.Code);
        builder.Property(price => price.UnitAmount).HasPrecision(LedgerMapping.AmountPrecision, LedgerMapping.UnitPriceScale);
        builder.Property(price => price.Currency).HasMaxLength(CurrencyLength).IsRequired();
        builder.MapActor(price => price.SetBy, "SetBy");
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(price => price.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(price => new { price.AccountId, price.Code, price.EffectiveFrom });
    }
}
