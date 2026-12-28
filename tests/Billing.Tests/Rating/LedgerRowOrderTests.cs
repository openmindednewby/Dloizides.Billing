using Billing.Rating;

namespace Billing.Tests.Rating;

public sealed class LedgerRowOrderTests
{
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly ChargeCode Item = ChargeCode.Unit("item");
    private static readonly Actor Recorder = new("recorder", Guid.Parse("5a4b3c2d-1e0f-4a9b-8c7d-6e5f4a3b2c1d"));

    [Fact]
    public void Matches_WithSameUsageReadInOtherOrder_ReturnsTrue()
    {
        var oldestFirst = Input([Usage(1), Usage(2), Usage(3)]);
        var newestFirst = Input([Usage(3), Usage(2), Usage(1)]);
        var engine = new RatingEngine();
        var draft = InvoiceDraft.From(engine.Rate(oldestFirst), []);

        var matches = draft.Matches(engine.Rate(newestFirst));

        Assert.True(matches);
    }

    [Fact]
    public void Rate_WithUsageReadNewestFirst_ListsLedgerRowIdsAscending()
    {
        var newestFirst = Input([Usage(3), Usage(1), Usage(2)]);

        var period = new RatingEngine().Rate(newestFirst);

        Assert.Equal([1L, 2L, 3L], period.Lines.Single(line => line.Code == Item).LedgerRowIds);
    }

    [Fact]
    public void Rate_WithUsageGroupedByTheStore_GivesTheSameUnitLineAsUsageEvents()
    {
        var bucket = new UsageBucket { Month = January, Code = Item, UnitAmount = 2.00m, LedgerRowIds = [1L, 2L, 3L] };
        var grouped = Input([]) with { UsageBuckets = [bucket] };
        var engine = new RatingEngine();
        var fromEvents = InvoiceDraft.From(engine.Rate(Input([Usage(1), Usage(2), Usage(3)])), []);

        var fromBuckets = engine.Rate(grouped);

        Assert.True(fromEvents.Matches(fromBuckets));
        Assert.Equal([1L, 2L, 3L], Assert.Single(fromBuckets.Lines).LedgerRowIds);
        Assert.Equal(6.00m, fromBuckets.Net);
    }

    private static UsageEvent Usage(long id) => new()
    {
        Id = id,
        AccountId = Guid.Empty,
        Code = Item,
        SubjectId = $"subject-{id}",
        Actor = Recorder,
        Channel = "app",
        OccurredAtUtc = new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc),
        UnitPriceInForce = 2.00m,
    };

    private static RatingInput Input(List<UsageEvent> usage) => new()
    {
        AccountId = Guid.Empty,
        Month = January,
        ActivationDate = January.Start,
        Prices = [],
        Settings = [],
        UsageEvents = usage,
        SeatChanges = [],
        Holds = [],
        InvoicedMonths = [],
        Vat = new VatTreatment(VatTreatmentKind.Standard, 0.19m, null),
        Mode = PartMonthMode.FullMonth,
    };
}
