namespace Billing;

/// <summary>An append-only numbered credit note against one issued invoice; amounts are negative.</summary>
public sealed class CreditNote
{
    public long Id { get; init; }

    public required Guid OperationId { get; init; }

    public required string Number { get; init; }

    public required long InvoiceId { get; init; }

    public required Guid AccountId { get; init; }

    public required DateOnly IssueDate { get; init; }

    public required string Reason { get; init; }

    public required decimal Net { get; init; }

    public required decimal VatAmount { get; init; }

    public required decimal Gross { get; init; }

    public required VatTreatment Vat { get; init; }

    public required Actor IssuedBy { get; init; }

    public required List<CreditNoteLine> Lines { get; init; }
}
