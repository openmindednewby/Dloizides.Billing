namespace Billing.Documents;

/// <summary>One printed invoice line; a by-days line has days as quantity, the monthly price as unit.</summary>
public sealed record InvoiceDocumentLine(string Description, decimal Quantity, decimal UnitAmount, decimal Amount);
