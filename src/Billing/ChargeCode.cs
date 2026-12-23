namespace Billing;

/// <summary>A charge code: setup, fee, seat or unit:kind, the unit kind supplied by the product.</summary>
public sealed record ChargeCode
{
    private const string SetupValue = "setup";
    private const string FeeValue = "fee";
    private const string SeatValue = "seat";
    private const string UnitPrefix = "unit:";

    private ChargeCode(string value, ChargeKind kind)
    {
        Value = value;
        Kind = kind;
    }

    public static ChargeCode Setup { get; } = new(SetupValue, ChargeKind.OneOff);

    public static ChargeCode Fee { get; } = new(FeeValue, ChargeKind.PerPeriod);

    public static ChargeCode Seat { get; } = new(SeatValue, ChargeKind.PerSeatDay);

    public string Value { get; }

    public ChargeKind Kind { get; }

    /// <summary>A per-unit code for the product's own unit kind, stored as unit:kind.</summary>
    public static ChargeCode Unit(string unitKind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unitKind);
        return new ChargeCode(UnitPrefix + unitKind, ChargeKind.PerUnit);
    }

    /// <summary>Reads a stored code back; throws FormatException for an unknown code.</summary>
    public static ChargeCode Parse(string value) => value switch
    {
        SetupValue => Setup,
        FeeValue => Fee,
        SeatValue => Seat,
        _ when value.StartsWith(UnitPrefix, StringComparison.Ordinal) && value.Length > UnitPrefix.Length => Unit(value[UnitPrefix.Length..]),
        _ => throw new FormatException($"Unknown charge code '{value}'."),
    };

    public override string ToString() => Value;
}
