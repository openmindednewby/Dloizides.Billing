using System.Globalization;

namespace Billing;

/// <summary>A charge code: setup, fee, seat, unit:kind with the product's own kind, or once:id and monthly:id for an extra charge.</summary>
public sealed record ChargeCode
{
    private const string SetupValue = "setup";
    private const string FeeValue = "fee";
    private const string SeatValue = "seat";
    private const string UnitPrefix = "unit:";
    private const string OncePrefix = "once:";
    private const string MonthlyPrefix = "monthly:";

    private ChargeCode(string value, ChargeKind kind, long? extraChargeId = null)
    {
        Value = value;
        Kind = kind;
        ExtraChargeId = extraChargeId;
    }

    public static ChargeCode Setup { get; } = new(SetupValue, ChargeKind.OneOff);

    public static ChargeCode Fee { get; } = new(FeeValue, ChargeKind.PerPeriod);

    public static ChargeCode Seat { get; } = new(SeatValue, ChargeKind.PerSeatDay);

    public string Value { get; }

    public ChargeKind Kind { get; }

    public long? ExtraChargeId { get; }

    public ChargeKind? ExtraChargeKind => ExtraChargeId is null ? null : Kind;

    /// <summary>A per-unit code for the product's own unit kind, stored as unit:kind.</summary>
    public static ChargeCode Unit(string unitKind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unitKind);
        return new ChargeCode(UnitPrefix + unitKind, ChargeKind.PerUnit);
    }

    /// <summary>The code of an extra charge billed in one month only, stored as once:id.</summary>
    public static ChargeCode Once(long extraChargeId) => new(Extra(OncePrefix, extraChargeId), ChargeKind.OneOff, extraChargeId);

    /// <summary>The code of an extra charge billed every month, stored as monthly:id.</summary>
    public static ChargeCode Monthly(long extraChargeId) => new(Extra(MonthlyPrefix, extraChargeId), ChargeKind.PerPeriod, extraChargeId);

    /// <summary>Reads a stored code back; throws FormatException for an unknown code.</summary>
    public static ChargeCode Parse(string value) => value switch
    {
        SetupValue => Setup,
        FeeValue => Fee,
        SeatValue => Seat,
        _ when value.StartsWith(UnitPrefix, StringComparison.Ordinal) && value.Length > UnitPrefix.Length => Unit(value[UnitPrefix.Length..]),
        _ when ExtraIdIn(value, OncePrefix) is { } onceId => Once(onceId),
        _ when ExtraIdIn(value, MonthlyPrefix) is { } monthlyId => Monthly(monthlyId),
        _ => throw new FormatException($"Unknown charge code '{value}'."),
    };

    public override string ToString() => Value;

    private static string Extra(string prefix, long extraChargeId) => prefix + extraChargeId.ToString(CultureInfo.InvariantCulture);

    private static long? ExtraIdIn(string value, string prefix) =>
        value.StartsWith(prefix, StringComparison.Ordinal)
        && long.TryParse(value.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;
}
