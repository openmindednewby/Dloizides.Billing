namespace Billing;

/// <summary>An append-only line of an issued invoice, in invoice order, with the ledger rows behind it.</summary>
public sealed class InvoiceLine
{
    public long Id { get; init; }

    public long InvoiceId { get; init; }

    public required int Position { get; init; }

    public required ChargeCode Code { get; init; }

    public string? Name { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal UnitAmount { get; init; }

    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }

    public required decimal Net { get; init; }

    public required long[] LedgerRowIds { get; init; }
}
