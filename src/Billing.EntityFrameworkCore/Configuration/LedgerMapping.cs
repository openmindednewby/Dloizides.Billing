using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.EntityFrameworkCore.Configuration;

internal static class LedgerMapping
{
    public const int AmountPrecision = 18;
    public const int UnitPriceScale = 4;
    public const int IdLength = 200;
    public const int CodeLength = 100;
    public const int ChannelLength = 50;
    public const string UnknownChannel = "unknown";

    public static PropertyBuilder<ChargeCode> MapChargeCode<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, ChargeCode>> code)
        where T : class =>
        builder.Property(code)
            .HasConversion(value => value.Value, stored => ChargeCode.Parse(stored))
            .HasMaxLength(CodeLength)
            .IsRequired();

    public static void MapActor<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, Actor?>> actor, string prefix)
        where T : class =>
        builder.ComplexProperty(actor, owned =>
        {
            owned.Property(value => value.UserId).HasColumnName(prefix + "UserId").HasMaxLength(IdLength).IsRequired();
            owned.Property(value => value.TenantId).HasColumnName(prefix + "TenantId").IsRequired();
        });
}
