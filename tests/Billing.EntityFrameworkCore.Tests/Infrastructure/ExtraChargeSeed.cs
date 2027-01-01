using Billing.Rating;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public static class ExtraChargeSeed
{
    public static readonly BillingMonth January = new(2027, 1);
    public static readonly BillingMonth February = new(2027, 2);
    public static readonly BillingMonth March = new(2027, 3);

    public static ExtraChargeRequest Once(Guid accountId, string name, decimal amount, BillingMonth month) =>
        new() { OperationId = Guid.NewGuid(), AccountId = accountId, Name = name, Amount = amount, Kind = ChargeKind.OneOff, FirstMonth = month };

    public static ExtraChargeRequest Monthly(Guid accountId, string name, decimal amount, BillingMonth firstMonth, BillingMonth? lastMonth = null) =>
        new() { OperationId = Guid.NewGuid(), AccountId = accountId, Name = name, Amount = amount, Kind = ChargeKind.PerPeriod, FirstMonth = firstMonth, LastMonth = lastMonth };

    public static async Task<ExtraChargeResult> AddAsync(PostgresFixture postgres, ExtraChargeRequest request, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await Service(context, audit).AddAsync(request, Issuer, CancellationToken.None);
    }

    public static async Task<ExtraCharge> AddedAsync(PostgresFixture postgres, ExtraChargeRequest request)
    {
        var result = await AddAsync(postgres, request);
        return result.Charge ?? throw new InvalidOperationException($"seed charge not added: {result.Outcome}");
    }

    public static async Task<ExtraChargeResult> EndAsync(PostgresFixture postgres, ExtraCharge charge, BillingMonth? lastMonth, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await Service(context, audit).EndAsync(charge.AccountId, charge.Id, lastMonth, Issuer, CancellationToken.None);
    }

    public static async Task<ExtraChargeResult> RemoveAsync(PostgresFixture postgres, ExtraCharge charge, IBillingAuditWriter? audit = null)
    {
        await using var context = postgres.CreateContext();
        return await Service(context, audit).RemoveAsync(charge.AccountId, charge.Id, Issuer, CancellationToken.None);
    }

    public static async Task<IssuedInvoice> InvoiceAsync(PostgresFixture postgres, Guid accountId, BillingMonth month)
    {
        var draft = await DraftAsync(postgres, accountId, month);
        var issued = await IssueAsync(postgres, draft.Id, month.NextStart);
        return issued.Invoice ?? throw new InvalidOperationException($"seed invoice not issued: {issued.Outcome}");
    }

    public static async Task<decimal> DraftNetAsync(PostgresFixture postgres, long draftId)
    {
        await using var context = postgres.CreateContext();
        return await context.InvoiceDrafts.Where(draft => draft.Id == draftId).Select(draft => draft.Net).SingleAsync();
    }

    public static async Task<List<ExtraCharge>> StoredAsync(PostgresFixture postgres, Guid accountId)
    {
        await using var context = postgres.CreateContext();
        return await context.ExtraCharges.AsNoTracking().Where(charge => charge.AccountId == accountId).OrderBy(charge => charge.Id).ToListAsync();
    }

    private static ExtraChargeService Service(BillingDbContext context, IBillingAuditWriter? audit) =>
        new(context, new RatingEngine(), audit ?? new RecordingAuditWriter(), AfterClose);
}
