using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class ExtraChargeConfiguration : IEntityTypeConfiguration<ExtraCharge>
{
    private const int KindLength = 20;

    public void Configure(EntityTypeBuilder<ExtraCharge> builder)
    {
        builder.ToTable("ExtraCharges", table =>
        {
            table.HasCheckConstraint("CK_ExtraCharges_Amount", "\"Amount\" > 0");
            table.HasCheckConstraint("CK_ExtraCharges_Kind", "\"Kind\" = 'PerPeriod' OR (\"Kind\" = 'OneOff' AND \"LastMonth\" IS NULL)");
            table.HasCheckConstraint("CK_ExtraCharges_Months", "\"LastMonth\" IS NULL OR \"LastMonth\" >= \"FirstMonth\"");
        });
        builder.HasKey(charge => charge.Id);
        builder.Ignore(charge => charge.Code);
        builder.Property(charge => charge.Name).HasMaxLength(ExtraChargeLimits.NameLength).IsRequired();
        builder.MapMoney(charge => charge.Amount);
        builder.Property(charge => charge.Kind).HasConversion<string>().HasMaxLength(KindLength);
        builder.MapMonth(charge => charge.FirstMonth);
        builder.MapOptionalMonth(charge => charge.LastMonth);
        builder.MapOptionalMonth(charge => charge.AddedLastMonth);
        builder.MapActor(charge => charge.AddedBy, "AddedBy");
        builder.HasOne<BillingAccount>().WithMany().HasForeignKey(charge => charge.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExtraCharge>().WithMany().HasForeignKey(charge => charge.ReplacesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(charge => new { charge.AccountId, charge.OperationId }).IsUnique();
    }
}
