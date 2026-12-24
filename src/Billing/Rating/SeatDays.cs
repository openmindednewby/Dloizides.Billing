namespace Billing.Rating;

internal sealed class SeatDays
{
    private readonly IReadOnlyList<IGrouping<string, SeatChange>> _seats;
    private readonly IReadOnlyList<HoldInterval> _holds;

    public SeatDays(IEnumerable<SeatChange> changes, IEnumerable<HoldInterval> holds)
    {
        _seats = changes
            .OrderBy(change => change.AtUtc)
            .ThenBy(change => change.Id)
            .GroupBy(change => change.SeatId, StringComparer.Ordinal)
            .OrderBy(seat => seat.Key, StringComparer.Ordinal)
            .ToList();
        _holds = holds.OrderBy(hold => hold.FromUtc).ToList();
    }

    public IReadOnlyList<SeatUse> Use(DateOnly from, DateOnly toExclusive)
    {
        var endUtc = UtcDay.Start(toExclusive);
        return _seats
            .Select(seat => new SeatUse(
                BillableDays(SeatIntervals.FromChanges(seat), from, toExclusive),
                seat.Where(change => change.AtUtc < endUtc).Select(change => change.Id).ToList()))
            .Where(use => use.Days > 0)
            .ToList();
    }

    private int BillableDays(IReadOnlyList<SeatInterval> intervals, DateOnly from, DateOnly toExclusive) =>
        Enumerable.Range(from.DayNumber, Math.Max(0, toExclusive.DayNumber - from.DayNumber))
            .Select(DateOnly.FromDayNumber)
            .Count(day => intervals.Any(interval => OpenOutsideHolds(interval, UtcDay.Start(day), UtcDay.Start(day.AddDays(1)))));

    private bool OpenOutsideHolds(SeatInterval interval, DateTime dayStart, DateTime dayEnd)
    {
        var cursor = interval.OpenedUtc > dayStart ? interval.OpenedUtc : dayStart;
        var end = interval.ClosedUtc is { } closed && closed < dayEnd ? closed : dayEnd;
        foreach (var hold in _holds)
        {
            if (cursor >= end)
            {
                return false;
            }

            if (hold.FromUtc > cursor)
            {
                return true;
            }

            var holdEnd = hold.ToUtc ?? DateTime.MaxValue;
            cursor = holdEnd > cursor ? holdEnd : cursor;
        }

        return cursor < end;
    }
}
