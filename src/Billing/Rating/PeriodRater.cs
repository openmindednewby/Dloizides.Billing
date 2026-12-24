namespace Billing.Rating;

internal sealed class PeriodRater
{
    private readonly PriceBook _prices;
    private readonly SeatDays _seats;

    public PeriodRater(PriceBook prices, SeatDays seats)
    {
        _prices = prices;
        _seats = seats;
    }

    public IEnumerable<RatedLine> Setup(DateOnly activation) =>
        _prices.InForce(ChargeCode.Setup, activation) is { } setup
            ? [Line(ChargeCode.Setup, new PriceSegment(setup, activation, activation.AddDays(1)), 1m, setup.UnitAmount, [setup.Id])]
            : [];

    public IEnumerable<RatedLine> Rate(BillingMonth month, DateOnly activation, PartMonthMode mode)
    {
        var startDay = activation > month.Start ? activation : month.Start;
        if (startDay >= month.NextStart)
        {
            return [];
        }

        return mode == PartMonthMode.ByDays ? ByDays(month, startDay) : FullMonth(month, startDay);
    }

    private static RatedLine Line(ChargeCode code, PriceSegment segment, decimal quantity, decimal net, IReadOnlyList<long> rowIds) => new()
    {
        Code = code,
        Quantity = quantity,
        UnitAmount = segment.Price.UnitAmount,
        From = segment.From,
        To = segment.LastDay,
        Net = Money.Round(net),
        LedgerRowIds = rowIds,
    };

    private static List<long> RowIdsOf(IEnumerable<SeatUse> seats) => seats.SelectMany(seat => seat.RowIds).ToList();

    private List<RatedLine> FullMonth(BillingMonth month, DateOnly startDay)
    {
        var lines = new List<RatedLine>();
        if (_prices.InForce(ChargeCode.Fee, startDay) is { } fee)
        {
            lines.Add(Line(ChargeCode.Fee, new PriceSegment(fee, startDay, month.NextStart), 1m, fee.UnitAmount, [fee.Id]));
        }

        var seats = _seats.Use(startDay, month.NextStart);
        if (seats.Count > 0 && _prices.InForce(ChargeCode.Seat, startDay) is { } seat)
        {
            lines.Add(Line(ChargeCode.Seat, new PriceSegment(seat, startDay, month.NextStart), seats.Count, seats.Count * seat.UnitAmount, RowIdsOf(seats)));
        }

        return lines;
    }

    private IEnumerable<RatedLine> ByDays(BillingMonth month, DateOnly startDay)
    {
        var feeLines = _prices.Segments(ChargeCode.Fee, startDay, month.NextStart)
            .Select(segment => Line(ChargeCode.Fee, segment, segment.Days, segment.Price.UnitAmount * segment.Days / month.Days, [segment.Price.Id]));
        var seatLines = _prices.Segments(ChargeCode.Seat, startDay, month.NextStart)
            .Select(segment => new { Segment = segment, Seats = _seats.Use(segment.From, segment.ToExclusive) })
            .Where(used => used.Seats.Count > 0)
            .Select(used => SeatDaysLine(month, used.Segment, used.Seats));
        return feeLines.Concat(seatLines);
    }

    private RatedLine SeatDaysLine(BillingMonth month, PriceSegment segment, IReadOnlyList<SeatUse> seats)
    {
        var seatDays = seats.Sum(seat => seat.Days);
        return Line(ChargeCode.Seat, segment, seatDays, segment.Price.UnitAmount * seatDays / month.Days, RowIdsOf(seats));
    }
}
