namespace Billing;

/// <summary>The extra charges of one account in the order added, and the first month a new one can start.</summary>
public sealed record ExtraChargeOverview(BillingMonth FirstFreeMonth, IReadOnlyList<ExtraChargeStatus> Charges);
