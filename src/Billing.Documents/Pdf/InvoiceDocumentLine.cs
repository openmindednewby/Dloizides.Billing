namespace Billing.Documents;

/// <summary>One printed invoice line; a by-days line carries days as quantity and the monthly price as unit amount.</summary>
public sealed record InvoiceDocumentLine(string Description, decimal Quantity, decimal UnitAmount, decimal Amount);
