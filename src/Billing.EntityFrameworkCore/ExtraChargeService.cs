using Billing.Rating;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billing.EntityFrameworkCore;

/// <summary>Adds, replaces, ends and removes extra charges; each change is audited and recalculates the account's open drafts.</summary>
public sealed class ExtraChargeService
{
    public const string AddedAction = "billing.extracharge.added";
    public const string ReplacedAction = "billing.extracharge.replaced";
    public const string EndedAction = "billing.extracharge.ended";
    public const string RemovedAction = "billing.extracharge.removed";

    private static readonly ExtraChargeResult Conflict = new(ExtraChargeOutcome.Conflict);

    private readonly InvoicingStore _invoicing;
    private readonly ExtraChargeStore _store;
    private readonly IRatingEngine _engine;
    private readonly IBillingAuditWriter _audit;
    private readonly TimeProvider _clock;

    public ExtraChargeService(BillingDbContext context, IRatingEngine engine, IBillingAuditWriter audit, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(audit);
        _invoicing = new InvoicingStore(context);
        _store = new ExtraChargeStore(context);
        _engine = engine;
        _audit = audit;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Adds one charge once per operation id; with ReplacesId the old charge stops the month before the new one starts.</summary>
    public async Task<ExtraChargeResult> AddAsync(ExtraChargeRequest request, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ExtraChargeLimits.Problem(request) is { } problem)
        {
            return new ExtraChargeResult(problem);
        }

        var wanted = request with { Name = request.Name.Trim() };
        var change = new Change(wanted.AccountId, actor, NowUtc());
        return await RunAsync(change, token => AddLockedAsync(change, wanted, token), token => StoredAsync(wanted, token), cancellationToken);
    }

    /// <summary>Sets or clears the last month of a monthly charge; an invoiced month is never cut off or reopened.</summary>
    public Task<ExtraChargeResult> EndAsync(Guid accountId, long chargeId, BillingMonth? lastMonth, Actor actor, CancellationToken cancellationToken)
    {
        var change = new Change(accountId, actor, NowUtc());
        return RunAsync(change, token => EndLockedAsync(change, chargeId, lastMonth, token), _ => Task.FromResult(Found(charge: null)), cancellationToken);
    }

    /// <summary>Removes a charge that is on no issued invoice; the audit keeps it.</summary>
    public Task<ExtraChargeResult> RemoveAsync(Guid accountId, long chargeId, Actor actor, CancellationToken cancellationToken)
    {
        var change = new Change(accountId, actor, NowUtc());
        var triedBefore = false;
        return RunAsync(
            change,
            token =>
            {
                triedBefore = true;
                return RemoveLockedAsync(change, chargeId, token);
            },
            async token => Found(triedBefore ? await _store.RemovedAtAsync(accountId, chargeId, change.AtUtc, token) : null),
            cancellationToken);
    }

    private static ExecutionResult<ExtraChargeResult> Found(ExtraCharge? charge) =>
        new(successful: charge is not null, result: new ExtraChargeResult(ExtraChargeOutcome.Saved, charge));

    private static bool Replays(ExtraCharge charge, ExtraChargeRequest request) =>
        string.Equals(charge.Name, request.Name, StringComparison.Ordinal)
        && charge.Amount == request.Amount
        && charge.Kind == request.Kind
        && charge.FirstMonth == request.FirstMonth
        && charge.AddedLastMonth == request.LastMonth
        && charge.ReplacesId == request.ReplacesId;

    private Task<ExtraChargeResult> RunAsync(Change change, Func<CancellationToken, Task<ExtraChargeResult>> write, Func<CancellationToken, Task<ExecutionResult<ExtraChargeResult>>> stored, CancellationToken cancellationToken) =>
        AccountTransaction.RunAsync(_invoicing, change.AccountId, write, stored, Conflict, cancellationToken);

    private DateTime NowUtc()
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private async Task<ExecutionResult<ExtraChargeResult>> StoredAsync(ExtraChargeRequest request, CancellationToken cancellationToken)
    {
        var earlier = await _store.ByOperationAsync(request.AccountId, request.OperationId, cancellationToken);
        return earlier is null || Replays(earlier, request)
            ? Found(earlier)
            : new ExecutionResult<ExtraChargeResult>(successful: true, result: Conflict);
    }

    private async Task<ExtraChargeResult> AddLockedAsync(Change change, ExtraChargeRequest request, CancellationToken cancellationToken)
    {
        if (await _store.AccountAsync(request.AccountId, cancellationToken) is not { } account)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AccountNotFound);
        }

        if (account.Status == AccountStatus.Closed)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AccountClosed);
        }

        var lastAllowed = BillingMonth.Of(change.AtUtc).Start.AddMonths(ExtraChargeLimits.MonthsAhead);
        if (request.FirstMonth.Start < BillingMonth.Of(account.ActivationDate).Start || request.FirstMonth.Start > lastAllowed)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.InvalidMonths);
        }

        var firstFree = await _store.FirstFreeMonthAsync(account, cancellationToken);
        if (request.FirstMonth.Start < firstFree.Start)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.MonthInvoiced, FirstFreeMonth: firstFree);
        }

        var replaced = await ReplaceAsync(change, request, cancellationToken);
        if (replaced.Refusal is { } refusal)
        {
            return new ExtraChargeResult(refusal);
        }

        var charge = new ExtraCharge
        {
            OperationId = request.OperationId,
            AccountId = request.AccountId,
            Name = request.Name,
            Amount = request.Amount,
            Kind = request.Kind,
            FirstMonth = request.FirstMonth,
            LastMonth = request.LastMonth,
            AddedLastMonth = request.LastMonth,
            ReplacesId = request.ReplacesId,
            AddedBy = change.Actor,
            AddedAtUtc = change.AtUtc,
        };
        _store.Add(charge);
        await _invoicing.SaveAsync(cancellationToken);
        var action = replaced.BeforeJson is null ? AddedAction : ReplacedAction;
        return await FinishAsync(change, charge, new AuditedStep(action, replaced.BeforeJson, ExtraChargeAudit.Json(charge)), cancellationToken);
    }

    private async Task<Replaced> ReplaceAsync(Change change, ExtraChargeRequest request, CancellationToken cancellationToken)
    {
        if (request.ReplacesId is not { } oldId)
        {
            return new Replaced(Refusal: null, BeforeJson: null);
        }

        if (await _store.LiveAsync(change.AccountId, oldId, cancellationToken) is not { } old)
        {
            return new Replaced(ExtraChargeOutcome.ChargeNotFound, BeforeJson: null);
        }

        if (await _store.LiveReplacementAsync(oldId, cancellationToken) is not null)
        {
            return new Replaced(ExtraChargeOutcome.AlreadyReplaced, BeforeJson: null);
        }

        var before = ExtraChargeAudit.Json(old);
        var invoiced = await LastInvoicedMonthAsync(old, cancellationToken);
        return new Replaced(ExtraChargeReplacement.Apply(old, invoiced is not null, request.FirstMonth, change.AtUtc), before);
    }

    private async Task<ExtraChargeResult> EndLockedAsync(Change change, long chargeId, BillingMonth? lastMonth, CancellationToken cancellationToken)
    {
        if (await _store.LiveAsync(change.AccountId, chargeId, cancellationToken) is not { } charge)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.ChargeNotFound);
        }

        if (charge.Kind != ChargeKind.PerPeriod)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.InvalidKind);
        }

        if (charge.LastMonth == lastMonth)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.Saved, charge);
        }

        if (lastMonth is { } end && end.Start < charge.FirstMonth.Start)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.InvalidMonths);
        }

        var account = await _invoicing.AccountAsync(change.AccountId, cancellationToken);
        var firstFree = await _store.FirstFreeMonthAsync(account, cancellationToken);
        var endIsInvoiced = charge.LastMonth is { } current && current.Start < firstFree.Start;
        var cutsInvoicedMonth = await LastInvoicedMonthAsync(charge, cancellationToken) is { } invoiced && lastMonth is { } wanted && wanted.Start < invoiced.Start;
        if (endIsInvoiced || cutsInvoicedMonth)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.MonthInvoiced, FirstFreeMonth: firstFree);
        }

        if (await _store.LiveReplacementAsync(chargeId, cancellationToken) is { } replacement
            && (lastMonth is not { } last || last.Start >= replacement.FirstMonth.Start))
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AlreadyReplaced);
        }

        var before = ExtraChargeAudit.Json(charge);
        charge.LastMonth = lastMonth;
        return await FinishAsync(change, charge, new AuditedStep(EndedAction, before, ExtraChargeAudit.Json(charge)), cancellationToken);
    }

    private async Task<ExtraChargeResult> RemoveLockedAsync(Change change, long chargeId, CancellationToken cancellationToken)
    {
        if (await _store.LiveAsync(change.AccountId, chargeId, cancellationToken) is not { } charge)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.ChargeNotFound);
        }

        if (await LastInvoicedMonthAsync(charge, cancellationToken) is not null)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AlreadyInvoiced);
        }

        charge.RemovedAtUtc = change.AtUtc;
        return await FinishAsync(change, charge, new AuditedStep(RemovedAction, ExtraChargeAudit.Json(charge), AfterJson: null), cancellationToken);
    }

    private async Task<BillingMonth?> LastInvoicedMonthAsync(ExtraCharge charge, CancellationToken cancellationToken)
    {
        var invoiced = await _store.LastInvoicedMonthsAsync([charge.AccountId], [charge], cancellationToken);
        return invoiced.TryGetValue(charge.Code, out var last) ? last : null;
    }

    private async Task<ExtraChargeResult> FinishAsync(Change change, ExtraCharge charge, AuditedStep step, CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(new BillingAuditEntry(change.AccountId, step.Action, change.Actor, change.AtUtc, step.BeforeJson, step.AfterJson), cancellationToken);
        await _invoicing.SaveAsync(cancellationToken);
        await RecalculateDraftsAsync(change.AccountId, cancellationToken);
        return new ExtraChargeResult(ExtraChargeOutcome.Saved, charge);
    }

    private async Task RecalculateDraftsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await _invoicing.AccountAsync(accountId, cancellationToken);
        foreach (var draft in await _store.OpenDraftsAsync(accountId, cancellationToken))
        {
            if (await _invoicing.RatingInputAsync(account, draft.Month, cancellationToken) is not { } input)
            {
                continue;
            }

            var period = _engine.Rate(input);
            if (!draft.Matches(period))
            {
                draft.Replace(period, InvoicingStore.WarningsFor(account));
            }
        }

        await _invoicing.SaveAsync(cancellationToken);
    }

    private sealed record Change(Guid AccountId, Actor Actor, DateTime AtUtc);

    private sealed record Replaced(ExtraChargeOutcome? Refusal, string? BeforeJson);

    private sealed record AuditedStep(string Action, string? BeforeJson, string? AfterJson);
}
