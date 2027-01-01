using System.Text.Json;
using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Billing.Rating;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.ExtraCharges;

public sealed class ExtraChargeConcurrencyTests : IClassFixture<PostgresFixture>
{
    private const int Rounds = 8;

    private readonly PostgresFixture _postgres;

    public ExtraChargeConcurrencyTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task Add_SameOperationTwice_SavesOnce()
    {
        var accountId = await AccountAsync(_postgres);
        var request = Monthly(accountId, "Support", 50m, January, lastMonth: March);
        var together = await Task.WhenAll(AddAsync(_postgres, request), AddAsync(_postgres, request));
        await EndAsync(_postgres, together[0].Charge ?? throw new InvalidOperationException("not saved"), February);

        var later = await AddAsync(_postgres, request);

        var stored = Assert.Single(await StoredAsync(_postgres, accountId));
        Assert.All(together.Append(later), result => Assert.Equal((ExtraChargeOutcome.Saved, stored.Id), (result.Outcome, result.Charge?.Id)));
    }

    [Fact]
    public async Task Add_WhenRetriedAfterCommit_SavesOnce()
    {
        var accountId = await AccountAsync(_postgres);
        var audit = new RecordingAuditWriter();
        await using var context = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));

        var result = await new ExtraChargeService(context, new RatingEngine(), audit, AfterClose).AddAsync(Once(accountId, "Custom report", 300m, January), Issuer, CancellationToken.None);

        Assert.Equal(ExtraChargeOutcome.Saved, result.Outcome);
        Assert.Single(await StoredAsync(_postgres, accountId));
        Assert.Single(audit.Entries);
    }

    [Fact]
    public async Task Remove_WhenRetriedAfterCommit_ReturnsSaved()
    {
        var charge = await AddedAsync(_postgres, Once(await AccountAsync(_postgres), "Custom report", 300m, January));
        await using var context = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));

        var result = await new ExtraChargeService(context, new RatingEngine(), new RecordingAuditWriter()).RemoveAsync(charge.AccountId, charge.Id, Issuer, CancellationToken.None);

        Assert.Equal(ExtraChargeOutcome.Saved, result.Outcome);
    }

    [Fact]
    public async Task Add_SameOperationOtherValues_IsConflict()
    {
        var accountId = await AccountAsync(_postgres);
        var request = Monthly(accountId, "Support", 50m, January);
        await AddAsync(_postgres, request);
        ExtraChargeRequest[] others =
        [
            request with { Name = "Other" }, request with { Amount = 51m }, request with { Kind = ChargeKind.OneOff },
            request with { FirstMonth = February }, request with { LastMonth = March }, request with { ReplacesId = 1 },
        ];

        var outcomes = new List<ExtraChargeOutcome>();
        foreach (var other in others)
        {
            outcomes.Add((await AddAsync(_postgres, other)).Outcome);
        }

        Assert.All(outcomes, outcome => Assert.Equal(ExtraChargeOutcome.Conflict, outcome));
        Assert.Equal(50m, Assert.Single(await StoredAsync(_postgres, accountId)).Amount);
    }

    [Fact]
    public async Task Add_WhenRepeatedAfterTheMonthIsInvoiced_AnswersWithTheStoredCharge()
    {
        var accountId = await AccountAsync(_postgres);
        var request = Once(accountId, "Custom report", 300m, January);
        var first = await AddAsync(_postgres, request);
        await InvoiceAsync(_postgres, accountId, January);

        var repeated = await AddAsync(_postgres, request);
        var otherAmount = await AddAsync(_postgres, request with { Amount = 301m });
        var refusedAmount = await AddAsync(_postgres, request with { Amount = 0m });
        var refusedName = await AddAsync(_postgres, request with { Name = "Custom report\n" });

        Assert.Equal((ExtraChargeOutcome.Saved, first.Charge?.Id), (repeated.Outcome, repeated.Charge?.Id));
        Assert.Equal((ExtraChargeOutcome.Conflict, ExtraChargeOutcome.Conflict, ExtraChargeOutcome.Conflict), (otherAmount.Outcome, refusedAmount.Outcome, refusedName.Outcome));
    }

    [Fact]
    public async Task Add_DuringIssue_IsChargedOrRefused()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var accountId = await AccountAsync(_postgres);
            var draft = await DraftAsync(_postgres, accountId, January);
            var adding = AddAsync(_postgres, Once(accountId, "Custom report", 300m, January));
            var issuing = IssueAsync(_postgres, draft.Id, February.Start);

            await Task.WhenAll(adding, issuing);

            var added = await adding;
            var lines = (await issuing).Invoice?.Lines ?? throw new InvalidOperationException("not issued");
            var expected = added.Outcome == ExtraChargeOutcome.Saved ? 1 : 0;
            Assert.Contains(added.Outcome, new[] { ExtraChargeOutcome.Saved, ExtraChargeOutcome.MonthInvoiced });
            Assert.Equal(expected, lines.Count(line => line.Code.ExtraChargeId is not null));
            Assert.Equal(expected, (await StoredAsync(_postgres, accountId)).Count);
        }
    }

    [Fact]
    public async Task TwoPeople_EndAndRemove_StayConsistent()
    {
        var charge = await AddedAsync(_postgres, Monthly(await AccountAsync(_postgres), "Support", 50m, January));
        var audit = new RecordingAuditWriter();

        var ends = await Task.WhenAll(EndAsync(_postgres, charge, February, audit), EndAsync(_postgres, charge, March, audit));
        var ended = Assert.Single(await StoredAsync(_postgres, charge.AccountId));
        var removals = await Task.WhenAll(RemoveAsync(_postgres, charge, audit), RemoveAsync(_postgres, charge, audit));
        var lateEnd = await EndAsync(_postgres, charge, March, audit);

        Assert.All(ends, end => Assert.Equal(ExtraChargeOutcome.Saved, end.Outcome));
        Assert.Equal([ExtraChargeService.EndedAction, ExtraChargeService.EndedAction, ExtraChargeService.RemovedAction], audit.Entries.Select(entry => entry.Action));
        using var lastEnd = JsonDocument.Parse(audit.Entries[1].AfterJson ?? "{}");
        Assert.Equal($"2027-{ended.LastMonth?.Month:D2}", lastEnd.RootElement.GetProperty("LastMonth").GetString());
        Assert.Equal([ExtraChargeOutcome.Saved, ExtraChargeOutcome.ChargeNotFound], removals.Select(removal => removal.Outcome).Order());
        Assert.Equal(ExtraChargeOutcome.ChargeNotFound, lateEnd.Outcome);
    }
}
