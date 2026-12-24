using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Holds;

public sealed class AccessHoldTests : IClassFixture<PostgresFixture>
{
    private const string CheckViolation = "23514";

    private readonly PostgresFixture _postgres;

    public AccessHoldTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_H3_Postpone_NoReason_ReasonRequiredNoEvent()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        var outcome = await PostponeAsync(_postgres, invoice.AccountId, until: invoice.DueDate.AddDays(40), reason: " ", invoice.DueDate.AddDays(20));

        Assert.Equal(HoldOutcome.ReasonRequired, outcome);
        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task AC_H3_Postpone_WithReason_PostponedEventStoresUntil()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        var outcome = await PostponeAsync(_postgres, invoice.AccountId, until: invoice.DueDate.AddDays(40), reason: "pays on the 10th", invoice.DueDate.AddDays(20));

        Assert.Equal(HoldOutcome.Done, outcome);
        var postponed = Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
        Assert.Equal(AccessHoldEventKind.Postponed, postponed.Kind);
        Assert.Equal(invoice.DueDate.AddDays(40), postponed.Until);
        Assert.Equal("pays on the 10th", postponed.Note);
    }

    [Fact]
    public async Task AC_H5_PlaceAndLiftHold_Manual_ReasonStored()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var day = invoice.DueDate.AddDays(3);
        await PlaceAsync(_postgres, invoice.AccountId, "disputed usage, paused by agreement", day);
        await using var context = _postgres.CreateContext();

        var outcome = await new AccessHoldService(context, new RecordingAuditWriter(), On(day)).LiftAsync(invoice.AccountId, "dispute settled", Clerk, CancellationToken.None);

        Assert.Equal(HoldOutcome.Done, outcome);
        var events = await HoldEventsAsync(_postgres, invoice.AccountId);
        Assert.Equal([AccessHoldEventKind.Placed, AccessHoldEventKind.Lifted], events.Select(row => row.Kind));
        Assert.All(events, row => Assert.Equal(HoldReason.Manual, row.Reason));
        Assert.Equal(["disputed usage, paused by agreement", "dispute settled"], events.Select(row => row.Note));
        Assert.All(events, row => Assert.Equal(Clerk, row.Actor));
        Assert.False(await IsOnHoldAsync(_postgres, invoice.AccountId, day));
    }

    [Fact]
    public async Task AC_H5_PlaceHold_Manual_AccountOnHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var day = invoice.DueDate.AddDays(3);

        var outcome = await PlaceAsync(_postgres, invoice.AccountId, "disputed usage", day);

        Assert.Equal(HoldOutcome.Done, outcome);
        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, day));
    }

    [Fact]
    public async Task AC_H5_PlaceHold_NoReason_ReasonRequired()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);

        var outcome = await PlaceAsync(_postgres, invoice.AccountId, reason: "", invoice.DueDate);

        Assert.Equal(HoldOutcome.ReasonRequired, outcome);
        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task AC_H5_LiftHold_NotOnHold_NotOnHold()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var context = _postgres.CreateContext();

        var outcome = await new AccessHoldService(context, new RecordingAuditWriter(), On(invoice.DueDate)).LiftAsync(invoice.AccountId, "nothing to lift", Clerk, CancellationToken.None);

        Assert.Equal(HoldOutcome.NotOnHold, outcome);
    }

    [Fact]
    public async Task AC_H6_RecordPayment_ClearsLastOverdue_HoldLifted()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var holdDay = invoice.DueDate.AddDays(30);
        await DunAsync(_postgres, holdDay);
        var payment = new PaymentRequest(invoice.Id, holdDay.AddDays(2), Amount: invoice.Gross, Reference: "BANK-REF-H6");

        var result = await PayAsync(_postgres, payment);

        Assert.True(result.HoldLifted);
        Assert.Equal(0m, result.OpenAmount);
        Assert.False(await IsOnHoldAsync(_postgres, invoice.AccountId, holdDay.AddDays(2)));
        Assert.Equal(AccessHoldEventKind.Lifted, (await HoldEventsAsync(_postgres, invoice.AccountId))[^1].Kind);
    }

    [Fact]
    public async Task AC_H6_RecordPayment_LiftAuditFails_PaymentAndLiftRolledBack()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var holdDay = invoice.DueDate.AddDays(30);
        await DunAsync(_postgres, holdDay);
        var payment = new PaymentRequest(invoice.Id, holdDay.AddDays(2), Amount: invoice.Gross, Reference: "BANK-REF-H6B");
        var failingAudit = new RecordingAuditWriter(failOnAction: AccessHoldService.LiftedAction);

        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(_postgres, payment, failingAudit));

        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.PaymentRecords.CountAsync(row => row.InvoiceId == invoice.Id));
        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, holdDay.AddDays(2)));
    }

    [Fact]
    public async Task AC_H7_RecordPayment_PartLeavesOverdue_HoldStays()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var holdDay = invoice.DueDate.AddDays(30);
        await DunAsync(_postgres, holdDay);
        var partPayment = new PaymentRequest(invoice.Id, holdDay.AddDays(2), Amount: 1000m, Reference: "BANK-REF-H7");

        var result = await PayAsync(_postgres, partPayment);

        Assert.False(result.HoldLifted);
        Assert.True(await IsOnHoldAsync(_postgres, invoice.AccountId, holdDay.AddDays(2)));
        Assert.DoesNotContain(await HoldEventsAsync(_postgres, invoice.AccountId), row => row.Kind == AccessHoldEventKind.Lifted);
    }

    [Fact]
    public async Task AC_H12_HoldStatus_OnHold_ActiveSinceAndOverdueTotal()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var holdDay = invoice.DueDate.AddDays(30);
        await DunAsync(_postgres, holdDay);
        await using var context = _postgres.CreateContext();

        var status = await new AccessHoldReader(context, On(holdDay.AddDays(1))).StatusAsync(invoice.AccountId, CancellationToken.None);

        Assert.True(status.Active);
        Assert.Equal(holdDay.ToDateTime(new TimeOnly(6, 0), DateTimeKind.Utc), status.SinceUtc);
        Assert.Equal(invoice.Gross, status.OverdueTotal);
    }

    [Fact]
    public async Task AC_H12_HoldStatus_NoHold_InactiveNoSince()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var context = _postgres.CreateContext();

        var status = await new AccessHoldReader(context, On(invoice.DueDate.AddDays(1))).StatusAsync(invoice.AccountId, CancellationToken.None);

        Assert.False(status.Active);
        Assert.Null(status.SinceUtc);
        Assert.Equal(invoice.Gross, status.OverdueTotal);
    }

    [Fact]
    public async Task AC_H13_Hold_PlacePostponeLift_EachAuditedWithBeforeAfter()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var day = invoice.DueDate.AddDays(3);
        var audit = new RecordingAuditWriter();
        await PlaceAsync(_postgres, invoice.AccountId, "disputed usage", day, audit);
        await PostponeAsync(_postgres, invoice.AccountId, until: day.AddDays(30), "pays later", day, audit);
        await using var context = _postgres.CreateContext();

        await new AccessHoldService(context, audit, On(day)).LiftAsync(invoice.AccountId, "settled", Clerk, CancellationToken.None);

        Assert.Equal([AccessHoldService.PlacedAction, AccessHoldService.PostponedAction, AccessHoldService.LiftedAction], audit.Entries.Select(entry => entry.Action));
        Assert.All(audit.Entries, entry => Assert.Equal(invoice.AccountId, entry.AccountId));
        Assert.All(audit.Entries, entry => Assert.Equal(Clerk, entry.Actor));
        Assert.All(audit.Entries, entry => Assert.False(string.IsNullOrEmpty(entry.BeforeJson), $"{entry.Action} has no before state"));
        Assert.All(audit.Entries, entry => Assert.False(string.IsNullOrEmpty(entry.AfterJson), $"{entry.Action} has no after state"));
        Assert.All(audit.Entries, entry => Assert.NotEqual(entry.BeforeJson, entry.AfterJson));
        Assert.Equal(3, (await HoldEventsAsync(_postgres, invoice.AccountId)).Count);
    }

    [Fact]
    public async Task AC_H13_AccessHoldEvents_UpdateAndDelete_Rejected23514()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PlaceAsync(_postgres, invoice.AccountId, "disputed usage", invoice.DueDate);
        await using var context = _postgres.CreateContext();

        var updateState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("UPDATE billing.\"AccessHoldEvents\" SET \"Note\" = 'changed' WHERE \"AccountId\" = {0}", invoice.AccountId));
        var deleteState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("DELETE FROM billing.\"AccessHoldEvents\" WHERE \"AccountId\" = {0}", invoice.AccountId));

        Assert.True(updateState == CheckViolation, $"UPDATE on a hold event must fail with {CheckViolation}, got {updateState ?? "no error"}");
        Assert.True(deleteState == CheckViolation, $"DELETE on a hold event must fail with {CheckViolation}, got {deleteState ?? "no error"}");
    }
}
