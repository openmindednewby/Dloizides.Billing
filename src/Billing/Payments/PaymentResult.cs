namespace Billing;

/// <summary>The outcome of recording a payment, the invoice's open amount after it and whether it lifted a hold.</summary>
public sealed record PaymentResult(PaymentOutcome Outcome, decimal OpenAmount = 0m, bool HoldLifted = false);
