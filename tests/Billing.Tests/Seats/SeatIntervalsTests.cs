namespace Billing.Tests.Seats;

public sealed class SeatIntervalsTests
{
    private static readonly Guid AccountId = Guid.Parse("7d4f0a52-3c1e-4b8e-9a51-0c2b7f1e6a10");
    private static readonly Actor Courier = new("courier-1", AccountId);

    [Fact]
    public void FromChanges_WithOpenThenClose_ReturnsOneClosedInterval()
    {
        var opened = new DateTime(2027, 1, 4, 8, 0, 0, DateTimeKind.Utc);
        var closed = new DateTime(2027, 1, 9, 17, 0, 0, DateTimeKind.Utc);
        SeatChange[] changes = [Change("depot-seat-1", SeatChangeKind.Close, closed), Change("depot-seat-1", SeatChangeKind.Open, opened)];

        var intervals = SeatIntervals.FromChanges(changes);

        Assert.Equal([new SeatInterval(AccountId, "depot-seat-1", opened, closed)], intervals);
    }

    [Fact]
    public void FromChanges_WithRepeatedOpenAndNoClose_ReturnsOpenIntervalFromFirstOpen()
    {
        var firstOpen = new DateTime(2027, 2, 1, 9, 0, 0, DateTimeKind.Utc);
        var secondOpen = new DateTime(2027, 2, 3, 9, 0, 0, DateTimeKind.Utc);
        SeatChange[] changes = [Change("depot-seat-2", SeatChangeKind.Open, firstOpen), Change("depot-seat-2", SeatChangeKind.Open, secondOpen)];

        var intervals = SeatIntervals.FromChanges(changes);

        Assert.Equal([new SeatInterval(AccountId, "depot-seat-2", firstOpen, null)], intervals);
    }

    [Fact]
    public void FromChanges_WithCloseBeforeAnyOpen_ReturnsNoInterval()
    {
        SeatChange[] changes = [Change("depot-seat-3", SeatChangeKind.Close, new DateTime(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc))];

        var intervals = SeatIntervals.FromChanges(changes);

        Assert.Empty(intervals);
    }

    private static SeatChange Change(string seatId, SeatChangeKind kind, DateTime atUtc) =>
        new() { AccountId = AccountId, SeatId = seatId, Kind = kind, AtUtc = atUtc, Actor = Courier, Channel = "app" };
}
