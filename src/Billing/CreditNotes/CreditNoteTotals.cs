namespace Billing;

/// <summary>The negative net, VAT and gross of a credit note.</summary>
public sealed record CreditNoteTotals(decimal Net, decimal VatAmount, decimal Gross);
