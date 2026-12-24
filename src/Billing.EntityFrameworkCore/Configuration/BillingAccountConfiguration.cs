using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal sealed class BillingAccountConfiguration : IEntityTypeConfiguration<BillingAccount>
{
    private const int EmailLength = 320;
    private const int StatusLength = 20;

    public void Configure(EntityTypeBuilder<BillingAccount> builder)
    {
        builder.ToTable("Accounts");
        builder.HasKey(account => account.AccountId);
        builder.Property(account => account.AccountId).ValueGeneratedNever();
        builder.Property(account => account.BillingEmail).HasMaxLength(EmailLength);
        builder.Property(account => account.Status).HasConversion<string>().HasMaxLength(StatusLength);
        builder.Property(account => account.Vat).HasJsonConversion();
        builder.Property(account => account.Mode).HasConversion<string>().HasMaxLength(StatusLength).HasDefaultValue(PartMonthMode.FullMonth);
    }
}
