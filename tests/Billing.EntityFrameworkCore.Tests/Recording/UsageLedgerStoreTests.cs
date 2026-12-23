using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore.Tests.Recording;

[Collection(PostgresCollection.Name)]
public sealed class UsageLedgerStoreTests
{
    private const int ConcurrentCalls = 8;
    private static readonly DateTime OpenedUtc = new(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ClosedUtc = new(2027, 1, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ReopenedUtc = new(2027, 1, 4, 15, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture _postgres;

    public UsageLedgerStoreTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RecordUsageAsync_WhenSameSubjectRecordedTwice_WritesOneRow()
    {
        var accountId = await SeedAccountAsync();
        var parcel = ChargeCode.Unit("parcel");
        await RecordUsageAsync(Usage(accountId, parcel, "parcel-7"));

        var second = await RecordUsageAsync(Usage(accountId, parcel, "parcel-7"));

        Assert.False(second);
        Assert.Equal(1, await CountAsync(context => context.UsageEvents.CountAsync(row => row.AccountId == accountId)));
    }

    [Fact]
    public async Task RecordUsageAsync_WithParentActor_StoresActorIsParent()
    {
        var accountId = await SeedAccountAsync();

        await RecordUsageAsync(new UsageEvent { AccountId = accountId, Code = ChargeCode.Unit("parcel"), SubjectId = "parcel-9", Actor = new Actor("hq-admin-1", Guid.NewGuid()), ActorIsParent = true, Channel = "app", OccurredAtUtc = OpenedUtc, UnitPriceInForce = 2.50m });

        await using var context = _postgres.CreateContext();
        var stored = await context.UsageEvents.SingleAsync(row => row.AccountId == accountId);
        Assert.True(stored.ActorIsParent);
    }

    [Fact]
    public async Task RecordUsageAsync_WithoutParentFlag_StoresActorIsParentFalse()
    {
        var accountId = await SeedAccountAsync();

        await RecordUsageAsync(Usage(accountId, ChargeCode.Unit("parcel"), "parcel-10"));

        await using var context = _postgres.CreateContext();
        var stored = await context.UsageEvents.SingleAsync(row => row.AccountId == accountId);
        Assert.False(stored.ActorIsParent);
    }

    [Fact]
    public async Task RecordSeatChangeAsync_WithReconcileChannel_StoresChannel()
    {
        var accountId = await SeedAccountAsync();

        await RecordSeatAsync(new SeatChange { AccountId = accountId, SeatId = "depot-seat-2", Kind = SeatChangeKind.Open, AtUtc = OpenedUtc, Actor = new Actor("system", accountId), Channel = "reconcile" });

        await using var context = _postgres.CreateContext();
        var stored = await context.SeatChanges.SingleAsync(row => row.AccountId == accountId);
        Assert.Equal("reconcile", stored.Channel);
    }

    [Fact]
    public async Task RecordSeatChangeAsync_WithOpenCloseOpenOnOneDay_KeepsThreeRows()
    {
        var accountId = await SeedAccountAsync();
        await RecordSeatAsync(Seat(accountId, SeatChangeKind.Open, OpenedUtc));
        await RecordSeatAsync(Seat(accountId, SeatChangeKind.Close, ClosedUtc));

        var reopened = await RecordSeatAsync(Seat(accountId, SeatChangeKind.Open, ReopenedUtc));

        Assert.True(reopened);
        Assert.Equal(3, await CountSeatRowsAsync(accountId));
    }

    [Fact]
    public async Task RecordSeatChangeAsync_WhenSameOpenRecordedTwice_KeepsOneRow()
    {
        var accountId = await SeedAccountAsync();
        await RecordSeatAsync(Seat(accountId, SeatChangeKind.Open, OpenedUtc));

        var second = await RecordSeatAsync(Seat(accountId, SeatChangeKind.Open, ReopenedUtc));

        Assert.False(second);
        Assert.Equal(1, await CountSeatRowsAsync(accountId));
    }

    [Fact]
    public async Task RecordSeatChangeAsync_WhenDuplicateOpensRunConcurrently_KeepsOneRow()
    {
        var accountId = await SeedAccountAsync();

        var written = await Task.WhenAll(Enumerable.Range(0, ConcurrentCalls)
            .Select(_ => Task.Run(() => RecordSeatAsync(Seat(accountId, SeatChangeKind.Open, OpenedUtc)))));

        Assert.Single(written, wasWritten => wasWritten);
        Assert.Equal(1, await CountSeatRowsAsync(accountId));
    }

    private static UsageEvent Usage(Guid accountId, ChargeCode code, string subjectId) =>
        new() { AccountId = accountId, Code = code, SubjectId = subjectId, Actor = new Actor("courier-1", accountId), Channel = "app", OccurredAtUtc = OpenedUtc, UnitPriceInForce = 2.50m };

    private static SeatChange Seat(Guid accountId, SeatChangeKind kind, DateTime atUtc) =>
        new() { AccountId = accountId, SeatId = "depot-seat-1", Kind = kind, AtUtc = atUtc, Actor = new Actor("system", accountId), Channel = "app" };

    private async Task<bool> RecordUsageAsync(UsageEvent usage)
    {
        await using var context = _postgres.CreateContext();
        return await new UsageLedgerStore(context).RecordUsageAsync(usage, CancellationToken.None);
    }

    private async Task<bool> RecordSeatAsync(SeatChange change)
    {
        await using var context = _postgres.CreateContext();
        return await new UsageLedgerStore(context).RecordSeatChangeAsync(change, CancellationToken.None);
    }

    private Task<int> CountSeatRowsAsync(Guid accountId) =>
        CountAsync(context => context.SeatChanges.CountAsync(row => row.AccountId == accountId));

    private async Task<int> CountAsync(Func<BillingDbContext, Task<int>> count)
    {
        await using var context = _postgres.CreateContext();
        return await count(context);
    }

    private async Task<Guid> SeedAccountAsync()
    {
        var accountId = Guid.NewGuid();
        await using var context = _postgres.CreateContext();
        context.Accounts.Add(new BillingAccount { AccountId = accountId, ActivationDate = new DateOnly(2027, 1, 1), Status = AccountStatus.Active });
        await context.SaveChangesAsync();
        return accountId;
    }
}
