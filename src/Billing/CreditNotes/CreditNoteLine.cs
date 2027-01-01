namespace Billing;

/// <summary>An append-only line of a credit note, pointing at the invoice line it credits.</summary>
public sealed class CreditNoteLine
{
    public long Id { get; init; }

    public long CreditNoteId { get; init; }

    public required int Position { get; init; }

    public required long InvoiceLineId { get; init; }

    public required ChargeCode Code { get; init; }

    public string? Name { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal UnitAmount { get; init; }

    public required decimal Net { get; init; }
}
