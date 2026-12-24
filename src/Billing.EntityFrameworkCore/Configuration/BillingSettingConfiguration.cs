using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class BillingSettingConfiguration : IEntityTypeConfiguration<BillingSetting>
{
    private const int ScopeLength = 10;

    public void Configure(EntityTypeBuilder<BillingSetting> builder)
    {
        builder.ToTable("BillingSettings");
        builder.HasKey(setting => setting.Id);
        builder.Property(setting => setting.Key).HasMaxLength(LedgerMapping.CodeLength).IsRequired();
        builder.Property(setting => setting.ValueJson).HasColumnType("jsonb").IsRequired();
        builder.Property(setting => setting.Scope).HasConversion<string>().HasMaxLength(ScopeLength);
        builder.MapActor(setting => setting.SetBy, "SetBy");
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(setting => setting.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(setting => new { setting.Key, setting.EffectiveFrom });
    }
}
