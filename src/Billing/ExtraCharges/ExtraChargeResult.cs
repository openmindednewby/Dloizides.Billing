namespace Billing;

/// <summary>The outcome of one change to an extra charge; a refused month names the first month not yet invoiced.</summary>
public sealed record ExtraChargeResult(ExtraChargeOutcome Outcome, ExtraCharge? Charge = null, BillingMonth? FirstFreeMonth = null)
{
    /// <summary>After a removal: the earlier charge it had replaced, which stays ended; it can be reopened only when nothing later in the chain is living.</summary>
    public ExtraCharge? StaysEnded { get; init; }
}
