namespace Billing;

public sealed record VatTreatment(VatTreatmentKind Kind, decimal Rate, string? Text);
