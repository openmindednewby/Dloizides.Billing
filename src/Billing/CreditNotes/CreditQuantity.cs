namespace Billing;

/// <summary>A quantity credited at the unit amount it was invoiced at.</summary>
public sealed record CreditQuantity(decimal Quantity, decimal UnitAmount);
