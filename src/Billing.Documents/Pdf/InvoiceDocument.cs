namespace Billing.Documents;

/// <summary>Everything printed on one invoice PDF; seller, bank and texts come from the caller's settings.</summary>
public sealed record InvoiceDocument
{
    public required string DocumentType { get; init; }

    public required InvoiceParty Issuer { get; init; }

    public required InvoiceParty Customer { get; init; }

    public required string Number { get; init; }

    public required DateOnly IssueDate { get; init; }

    public required DateOnly PeriodFrom { get; init; }

    public required DateOnly PeriodTo { get; init; }

    public required DateOnly DueDate { get; init; }

    public required string PlanName { get; init; }

    public required IReadOnlyList<InvoiceDocumentLine> Lines { get; init; }

    public required decimal Subtotal { get; init; }

    public required decimal VatRate { get; init; }

    public required decimal VatAmount { get; init; }

    public required string? VatText { get; init; }

    public required decimal Total { get; init; }

    public required string Currency { get; init; }

    public required BankDetails Bank { get; init; }

    public required string PaymentReference { get; init; }

    public required string RecordsNote { get; init; }

    public required string Contact { get; init; }
}
