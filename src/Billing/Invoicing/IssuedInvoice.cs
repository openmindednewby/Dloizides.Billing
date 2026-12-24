namespace Billing;

/// <summary>An append-only numbered invoice frozen from a draft at issue.</summary>
public sealed class IssuedInvoice
{
    public long Id { get; init; }

    public required string Number { get; init; }

    public required Guid AccountId { get; init; }

    public required BillingMonth Month { get; init; }

    public required long DraftId { get; init; }

    public required DateOnly IssueDate { get; init; }

    public required DateOnly DueDate { get; init; }

    public required decimal Net { get; init; }

    public required decimal VatAmount { get; init; }

    public required decimal Gross { get; init; }

    public required VatTreatment Vat { get; init; }

    public required Actor IssuedBy { get; init; }

    public required List<InvoiceLine> Lines { get; init; }
}
