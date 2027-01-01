namespace Billing;

/// <summary>A charge that was not removed, with the last month of it that is on an issued invoice.</summary>
public sealed record ExtraChargeStatus(ExtraCharge Charge, BillingMonth? LastInvoicedMonth)
{
    public bool CanRemove => LastInvoicedMonth is null;

    public BillingMonth? EarliestEnd => Charge.Kind == ChargeKind.PerPeriod ? LastInvoicedMonth ?? Charge.FirstMonth : null;
}
