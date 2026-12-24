namespace Billing.Documents;

/// <summary>The seller's bank account printed on the payment slip.</summary>
public sealed record BankDetails(string Iban, string Bic);
