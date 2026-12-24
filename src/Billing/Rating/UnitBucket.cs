namespace Billing.Rating;

internal sealed record UnitBucket(BillingMonth Month, ChargeCode Code, decimal UnitAmount);
