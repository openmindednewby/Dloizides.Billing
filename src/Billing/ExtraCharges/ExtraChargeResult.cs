namespace Billing;

/// <summary>The outcome of one change to an extra charge; a refused month names the first month not yet invoiced.</summary>
public sealed record ExtraChargeResult(ExtraChargeOutcome Outcome, ExtraCharge? Charge = null, BillingMonth? FirstFreeMonth = null);
