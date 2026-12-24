namespace Billing.EntityFrameworkCore;

internal sealed record OpenInvoice
{
    public required long Id { get; init; }

    public required Guid AccountId { get; init; }

    public required string Number { get; init; }

    public required DateOnly DueDate { get; init; }

    public required decimal Open { get; init; }
}
