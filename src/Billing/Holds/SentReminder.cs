namespace Billing;

/// <summary>An append-only record that one reminder stage of an invoice was sent.</summary>
public sealed class SentReminder
{
    public long Id { get; init; }

    public required long InvoiceId { get; init; }

    public required Guid AccountId { get; init; }

    public required int DaysAfterDue { get; init; }

    public required DateTime SentAtUtc { get; init; }
}
