namespace Billing.EntityFrameworkCore;

internal sealed record CreditedLine
{
    public required long InvoiceLineId { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal Net { get; init; }
}
