using Billing.Rating;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public static class InvoicingSeed
{
    public static readonly Actor Issuer = new("issuer-user", Guid.Parse("3c2b1a09-8f7e-4d6c-b5a4-938271605f4e"));
    public static readonly DateOnly January1 = new(2027, 1, 1);
    public static readonly ChargeCode Item = ChargeCode.Unit("item");
    public static readonly VatTreatment Standard19 = new(VatTreatmentKind.Standard, 0.19m, null);
    public static readonly TimeProvider AfterClose = new FixedClock(new DateTimeOffset(2027, 6, 1, 0, 0, 0, TimeSpan.Zero));

    public static async Task<Guid> AccountAsync(PostgresFixture postgres, AccountStatus status = AccountStatus.Active, string? billingEmail = "accounts@customer.example", VatTreatment? vat = null, DateOnly? activation = null, decimal? setup = null)
    {
        var accountId = Guid.NewGuid();
        var from = activation ?? January1;
        await using var context = postgres.CreateContext();
        context.Accounts.Add(new BillingAccount { AccountId = accountId, ActivationDate = from, BillingEmail = billingEmail, Status = status, Vat = vat ?? Standard19, Mode = PartMonthMode.FullMonth });
        context.PriceSchedules.Add(new PriceSchedule { AccountId = accountId, Code = ChargeCode.Fee, UnitAmount = 2000m, EffectiveFrom = from, SetBy = Issuer });
        context.PriceSchedules.Add(new PriceSchedule { AccountId = accountId, Code = ChargeCode.Seat, UnitAmount = 50m, EffectiveFrom = from, SetBy = Issuer });
        context.PriceSchedules.Add(new PriceSchedule { AccountId = accountId, Code = Item, UnitAmount = 2.00m, EffectiveFrom = from, SetBy = Issuer });
        if (setup is { } setupAmount)
        {
            context.PriceSchedules.Add(new PriceSchedule { AccountId = accountId, Code = ChargeCode.Setup, UnitAmount = setupAmount, EffectiveFrom = from, SetBy = Issuer });
        }

        context.SeatChanges.Add(new SeatChange { AccountId = accountId, SeatId = "seat-1", Kind = SeatChangeKind.Open, AtUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), Actor = Issuer, Channel = "app" });
        await context.SaveChangesAsync();
        return accountId;
    }

    public static async Task AddUnitAsync(PostgresFixture postgres, Guid accountId, DateTime occurredAtUtc)
    {
        await using var context = postgres.CreateContext();
        context.UsageEvents.Add(new UsageEvent { AccountId = accountId, Code = Item, SubjectId = Guid.NewGuid().ToString("N"), Actor = Issuer, Channel = "app", OccurredAtUtc = occurredAtUtc, UnitPriceInForce = 2.00m });
        await context.SaveChangesAsync();
    }

    public static async Task<InvoiceDraft> DraftAsync(PostgresFixture postgres, Guid accountId, BillingMonth month)
    {
        await using var context = postgres.CreateContext();
        var drafts = await new MonthCloseService(context, new RatingEngine(), AfterClose).DraftMonthAsync(month, CancellationToken.None);
        return drafts.Single(draft => draft.AccountId == accountId);
    }

    public static async Task<IssueResult> IssueAsync(PostgresFixture postgres, long draftId, DateOnly issueDate, params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
    {
        await using var context = postgres.CreateContext(interceptors);
        return await new InvoiceIssuer(context, new RatingEngine(), "FR").IssueAsync(draftId, issueDate, Issuer, CancellationToken.None);
    }
}
