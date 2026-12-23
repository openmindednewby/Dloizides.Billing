namespace Billing;

/// <summary>Folds seat open and close rows into intervals.</summary>
public static class SeatIntervals
{
    /// <summary>Pairs each open with the next close of the same seat in time order; a repeated open or an unmatched close is ignored.</summary>
    public static IReadOnlyList<SeatInterval> FromChanges(IEnumerable<SeatChange> changes) =>
        changes
            .GroupBy(change => (change.AccountId, change.SeatId))
            .SelectMany(seat => FoldSeat(seat.Key.AccountId, seat.Key.SeatId, seat.OrderBy(change => change.AtUtc)))
            .ToList();

    private static IEnumerable<SeatInterval> FoldSeat(Guid accountId, string seatId, IEnumerable<SeatChange> ordered)
    {
        DateTime? openedUtc = null;
        foreach (var change in ordered)
        {
            if (change.Kind == SeatChangeKind.Open)
            {
                openedUtc ??= change.AtUtc;
            }
            else if (openedUtc is { } opened)
            {
                yield return new SeatInterval(accountId, seatId, opened, change.AtUtc);
                openedUtc = null;
            }
        }

        if (openedUtc is { } stillOpen)
        {
            yield return new SeatInterval(accountId, seatId, stillOpen, null);
        }
    }
}
