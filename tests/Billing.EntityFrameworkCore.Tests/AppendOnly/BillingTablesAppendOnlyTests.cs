using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.EntityFrameworkCore.Tests.AppendOnly;

[Collection(PostgresCollection.Name)]
public sealed class BillingTablesAppendOnlyTests
{
    private const string CheckViolation = "23514";
    private static readonly DateOnly ActivationDate = new(2027, 1, 1);
    private static readonly DateTime OccurredAtUtc = new(2027, 1, 4, 9, 30, 0, DateTimeKind.Utc);

    private readonly PostgresFixture _postgres;

    public BillingTablesAppendOnlyTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Theory]
    [InlineData("UsageEvents")]
    [InlineData("SeatChanges")]
    [InlineData("PriceSchedules")]
    public async Task AC_L12_BillingTables_Update_Rejected23514(string table)
    {
        var accountId = await SeedOneRowPerTableAsync();
        await using var context = _postgres.CreateContext();

        var sqlState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync(
            $"UPDATE billing.\"{table}\" SET \"AccountId\" = \"AccountId\" WHERE \"AccountId\" = {{0}}", accountId));

        Assert.True(sqlState == CheckViolation, $"UPDATE on billing.{table} must be refused with SQLSTATE {CheckViolation}, got {sqlState ?? "no error"}");
    }

    [Theory]
    [InlineData("UsageEvents")]
    [InlineData("SeatChanges")]
    [InlineData("PriceSchedules")]
    public async Task AC_L12_BillingTables_Delete_Rejected23514AndRowKept(string table)
    {
        var accountId = await SeedOneRowPerTableAsync();
        await using var context = _postgres.CreateContext();

        var sqlState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync(
            $"DELETE FROM billing.\"{table}\" WHERE \"AccountId\" = {{0}}", accountId));

        Assert.True(sqlState == CheckViolation, $"DELETE on billing.{table} must be refused with SQLSTATE {CheckViolation}, got {sqlState ?? "no error"}");
        var kept = await context.Database
            .SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM billing.\"{table}\" WHERE \"AccountId\" = {{0}}", accountId)
            .SingleAsync();
        Assert.Equal(1, kept);
    }

    [Fact]
    public async Task AC_L12_BillingAccount_Update_Allowed()
    {
        var accountId = await SeedOneRowPerTableAsync();
        await using var context = _postgres.CreateContext();

        var updated = await context.Accounts
            .Where(account => account.AccountId == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Active));

        Assert.Equal(1, updated);
    }

    private static async Task<string?> SqlStateOfAsync(Func<Task<int>> act)
    {
        try
        {
            await act();
            return null;
        }
        catch (Exception error)
        {
            for (var current = error; current is not null; current = current.InnerException)
            {
                if (current is PostgresException postgres)
                {
                    return postgres.SqlState;
                }
            }

            throw;
        }
    }

    private async Task<Guid> SeedOneRowPerTableAsync()
    {
        var accountId = Guid.NewGuid();
        var actor = new Actor("user-1", accountId);
        var parcel = ChargeCode.Unit("parcel");
        await using var context = _postgres.CreateContext();
        context.Accounts.Add(new BillingAccount { AccountId = accountId, ActivationDate = ActivationDate, Status = AccountStatus.Incomplete });
        context.PriceSchedules.Add(new PriceSchedule { AccountId = accountId, Code = parcel, UnitAmount = 2.50m, EffectiveFrom = ActivationDate, SetBy = actor });
        context.UsageEvents.Add(new UsageEvent { AccountId = accountId, Code = parcel, SubjectId = "parcel-1", Actor = actor, Channel = "app", OccurredAtUtc = OccurredAtUtc, UnitPriceInForce = 2.50m });
        context.SeatChanges.Add(new SeatChange { AccountId = accountId, SeatId = "seat-1", Kind = SeatChangeKind.Open, AtUtc = OccurredAtUtc, Actor = actor, Channel = "app" });
        await context.SaveChangesAsync();
        return accountId;
    }
}
