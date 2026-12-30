using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public static class MoneySeed
{
    public static readonly BillingMonth January = new(2027, 1);
    public static readonly DateOnly FebruaryIssue = new(2027, 2, 1);
    public static readonly Actor Clerk = new("billing-clerk", Guid.Parse("7d6c5b4a-3928-4170-8e9f-0a1b2c3d4e5f"));

    public static async Task<IssuedInvoice> IssuedInvoiceAsync(PostgresFixture postgres, int units, DateOnly? issueDate = null)
    {
        var accountId = await AccountAsync(postgres);
        for (var unit = 0; unit < units; unit++)
        {
            await AddUnitAsync(postgres, accountId, new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc));
        }

        var draft = await DraftAsync(postgres, accountId, January);
        var issued = await IssueAsync(postgres, draft.Id, issueDate ?? FebruaryIssue);
        return issued.Invoice ?? throw new InvalidOperationException($"seed invoice not issued: {issued.Outcome}");
    }

    public static TimeProvider On(DateOnly day) => new FixedClock(new DateTimeOffset(day.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero));

    public static async Task<CreditNoteResult> CreditAsync(PostgresFixture postgres, CreditNoteRequest request, DateOnly issueDate, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await new CreditNoteIssuer(context, audit ?? new RecordingAuditWriter(), "FRC", On(issueDate)).IssueAsync(request, issueDate, Clerk, CancellationToken.None);
    }

    public static async Task<PaymentResult> PayAsync(PostgresFixture postgres, PaymentRequest request, IBillingAuditWriter? audit = null, TimeProvider? clock = null)
    {
        await using var context = postgres.CreateContext();
        return await new PaymentRecorder(context, audit ?? new RecordingAuditWriter(), clock ?? On(request.PaidOn)).RecordAsync(request, Clerk, CancellationToken.None);
    }

    public static async Task<DunningRun> DunAsync(PostgresFixture postgres, DateOnly day, RecordingReminderSender? sender = null)
    {
        await using var context = postgres.CreateContext();
        return await new DunningService(context, sender ?? new RecordingReminderSender(), new RecordingAuditWriter(), On(day)).RunAsync(CancellationToken.None);
    }

    public static async Task AddAutoBlockAsync(PostgresFixture postgres, string valueJson, Guid? accountId)
    {
        await using var context = postgres.CreateContext();
        context.BillingSettings.Add(new BillingSetting
        {
            Key = BillingSettingKeys.AutoBlock,
            ValueJson = valueJson,
            EffectiveFrom = InvoicingSeed.January1,
            Scope = accountId is null ? SettingScope.Global : SettingScope.Account,
            AccountId = accountId,
            SetBy = InvoicingSeed.Issuer,
        });
        await context.SaveChangesAsync();
    }

    public static async Task<bool> PlaceHoldAsync(PostgresFixture postgres, Guid accountId, DateOnly day)
    {
        await using var context = postgres.CreateContext();
        return await new DunningService(context, new RecordingReminderSender(), new RecordingAuditWriter(), On(day)).PlaceHoldAsync(accountId, CancellationToken.None);
    }

    public static async Task<HoldOutcome> PostponeAsync(PostgresFixture postgres, Guid accountId, DateOnly until, string reason, DateOnly day, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await new AccessHoldService(context, audit ?? new RecordingAuditWriter(), On(day)).PostponeAsync(accountId, until, reason, Clerk, CancellationToken.None);
    }

    public static async Task<HoldOutcome> PlaceAsync(PostgresFixture postgres, Guid accountId, string reason, DateOnly day, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await new AccessHoldService(context, audit ?? new RecordingAuditWriter(), On(day)).PlaceAsync(accountId, reason, Clerk, CancellationToken.None);
    }

    public static async Task<bool> IsOnHoldAsync(PostgresFixture postgres, Guid accountId, DateOnly day)
    {
        await using var context = postgres.CreateContext();
        return await new AccessHoldReader(context, On(day)).IsOnHoldAsync(accountId, CancellationToken.None);
    }

    public static async Task<List<AccessHoldEvent>> HoldEventsAsync(PostgresFixture postgres, Guid accountId)
    {
        await using var context = postgres.CreateContext();
        return await context.AccessHoldEvents.Where(row => row.AccountId == accountId).OrderBy(row => row.Id).ToListAsync();
    }

    public static async Task<string?> SqlStateOfAsync(Func<Task<int>> act)
    {
        try
        {
            await act();
            return null;
        }
        catch (PostgresException exception)
        {
            return exception.SqlState;
        }
    }
}
