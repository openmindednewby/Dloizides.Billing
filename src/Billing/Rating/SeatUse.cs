namespace Billing.Rating;

internal sealed record SeatUse(int Days, IReadOnlyList<long> RowIds);
