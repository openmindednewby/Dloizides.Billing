namespace Billing.Documents;

/// <summary>A seller or a customer as printed on an invoice.</summary>
public sealed record InvoiceParty(string Name, string Address, string? VatNumber, string? RegistrationNumber);
