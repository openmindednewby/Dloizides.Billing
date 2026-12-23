using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore.Tests.Recording;

[Collection(PostgresCollection.Name)]
public sealed class UsageLedgerStoreTests
{
    private static readonly DateTime FirstAtUtc = new(2027, 1, 4, 9, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime SameDayLaterUtc = new(2027, 1, 4, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime NextDayUtc = new(2027, 1, 5, 9, 0, 0, DateTimeKind.Utc);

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
    public async Task RecordSeatChangeAsync_WhenSameKindTwiceOnOneUtcDay_WritesOneRowPerDay()
    {
        var accountId = await SeedAccountAsync();
        await RecordSeatAsync(Seat(accountId, FirstAtUtc));
        await RecordSeatAsync(Seat(accountId, NextDayUtc));

        var sameDay = await RecordSeatAsync(Seat(accountId, SameDayLaterUtc));

        Assert.False(sameDay);
        Assert.Equal(2, await CountAsync(context => context.SeatChanges.CountAsync(row => row.AccountId == accountId)));
    }

    private static UsageEvent Usage(Guid accountId, ChargeCode code, string subjectId) =>
        new() { AccountId = accountId, Code = code, SubjectId = subjectId, Actor = new Actor("courier-1", accountId), Channel = "app", OccurredAtUtc = FirstAtUtc, UnitPriceInForce = 2.50m };

    private static SeatChange Seat(Guid accountId, DateTime atUtc) =>
        new() { AccountId = accountId, SeatId = "depot-seat-1", Kind = SeatChangeKind.Open, AtUtc = atUtc, Actor = new Actor("system", accountId) };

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
