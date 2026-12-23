namespace Billing;

/// <summary>How a charge is counted: once, per period, per unit used or per seat-day.</summary>
public enum ChargeKind
{
    OneOff,
    PerPeriod,
    PerUnit,
    PerSeatDay,
}
