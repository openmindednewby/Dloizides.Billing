namespace Billing;

/// <summary>An append-only payment received against one issued invoice.</summary>
public sealed class PaymentRecord
{
    public long Id { get; init; }

    public required Guid OperationId { get; init; }

    public required long InvoiceId { get; init; }

    public required Guid AccountId { get; init; }

    public required DateOnly PaidOn { get; init; }

    public required decimal Amount { get; init; }

    public required string Reference { get; init; }

    public required Actor RecordedBy { get; init; }

    public required DateTime RecordedAtUtc { get; init; }
}
