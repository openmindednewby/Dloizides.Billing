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

    /// <summary>Adds one charge once per operation id; with ReplacesId every earlier charge of that chain stops before the new one starts.</summary>
    public async Task<ExtraChargeResult> AddAsync(ExtraChargeRequest request, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var problem = ExtraChargeLimits.Problem(request);
        if (problem == ExtraChargeOutcome.InvalidOperationId)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.InvalidOperationId);
        }

        var wanted = problem == ExtraChargeOutcome.InvalidName ? request : request with { Name = request.Name.Trim() };
        var change = new Change(wanted.AccountId, actor, NowUtc());
        return await RunAsync(
            change,
            token => problem is { } refusal ? Task.FromResult(new ExtraChargeResult(refusal)) : AddLockedAsync(change, wanted, token),
            token => StoredAsync(wanted, token),
            cancellationToken);
    }

    /// <summary>Sets or clears the last month of a monthly charge; an invoiced month is never cut off or reopened.</summary>
    public Task<ExtraChargeResult> EndAsync(Guid accountId, long chargeId, BillingMonth? lastMonth, Actor actor, CancellationToken cancellationToken)
    {
        var change = new Change(accountId, actor, NowUtc());
        return RunAsync(change, token => EndLockedAsync(change, chargeId, lastMonth, token), _ => Task.FromResult(Found(charge: null)), cancellationToken);
    }

    /// <summary>Removes a charge that is on no issued invoice; one it had replaced stays ended and is named in the result.</summary>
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
            async token => triedBefore ? await StoredRemovalAsync(change, chargeId, token) : Found(charge: null),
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
        var step = new AuditedStep(action, replaced.BeforeJson, ExtraChargeAudit.Json(charge));
        return await FinishAsync(change, charge, [.. replaced.OtherSteps, step], cancellationToken);
    }

    private async Task<ExtraChargeReplacement> ReplaceAsync(Change change, ExtraChargeRequest request, CancellationToken cancellationToken)
    {
        if (request.ReplacesId is not { } oldId)
        {
            return ExtraChargeReplacement.None;
        }

        if (await FindAsync(change.AccountId, oldId, cancellationToken) is not { } found)
        {
            return ExtraChargeReplacement.Refused(ExtraChargeOutcome.ChargeNotFound);
        }

        var invoiced = await _store.LastInvoicedMonthsAsync([change.AccountId], found.Chain.Living, cancellationToken);
        return ExtraChargeReplacement.Apply(found.Chain, found.Charge, request.FirstMonth, charge => invoiced.ContainsKey(charge.Code), change.AtUtc);
    }

    private async Task<ChainMember?> FindAsync(Guid accountId, long chargeId, CancellationToken cancellationToken)
    {
        var all = await _store.AllOfAccountAsync(accountId, cancellationToken);
        return all.SingleOrDefault(charge => charge.Id == chargeId && charge.RemovedAtUtc is null) is { } charge
            ? new ChainMember(charge, ExtraChargeChain.Of(charge, all))
            : null;
    }

    private async Task<ExtraChargeResult> EndLockedAsync(Change change, long chargeId, BillingMonth? lastMonth, CancellationToken cancellationToken)
    {
        if (await FindAsync(change.AccountId, chargeId, cancellationToken) is not { Charge: var charge, Chain: var chain })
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

        var endsEarlier = lastMonth is { } earlier && (charge.LastMonth is not { } present || earlier.Start < present.Start);
        if (!chain.EndsWith(charge) && !endsEarlier)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AlreadyReplaced);
        }

        var before = ExtraChargeAudit.Json(charge);
        charge.LastMonth = lastMonth;
        return await FinishAsync(change, charge, [new AuditedStep(EndedAction, before, ExtraChargeAudit.Json(charge))], cancellationToken);
    }

    private async Task<ExtraChargeResult> RemoveLockedAsync(Change change, long chargeId, CancellationToken cancellationToken)
    {
        if (await FindAsync(change.AccountId, chargeId, cancellationToken) is not { Charge: var charge })
        {
            return new ExtraChargeResult(ExtraChargeOutcome.ChargeNotFound);
        }

        if (await LastInvoicedMonthAsync(charge, cancellationToken) is not null)
        {
            return new ExtraChargeResult(ExtraChargeOutcome.AlreadyInvoiced);
        }

        charge.RemovedAtUtc = change.AtUtc;
        var removed = await FinishAsync(change, charge, [new AuditedStep(RemovedAction, ExtraChargeAudit.Json(charge), AfterJson: null)], cancellationToken);
        return await WithStaysEndedAsync(removed, charge, cancellationToken);
    }

    private async Task<ExecutionResult<ExtraChargeResult>> StoredRemovalAsync(Change change, long chargeId, CancellationToken cancellationToken)
    {
        var stored = Found(await _store.RemovedAtAsync(change.AccountId, chargeId, change.AtUtc, cancellationToken));
        return stored.Result.Charge is { } removed
            ? new ExecutionResult<ExtraChargeResult>(successful: true, await WithStaysEndedAsync(stored.Result, removed, cancellationToken))
            : stored;
    }

    private async Task<ExtraChargeResult> WithStaysEndedAsync(ExtraChargeResult result, ExtraCharge removed, CancellationToken cancellationToken)
    {
        var all = await _store.AllOfAccountAsync(removed.AccountId, cancellationToken);
        return result with { StaysEnded = ExtraChargeChain.Of(removed, all).EarlierThan(removed) };
    }

    private async Task<BillingMonth?> LastInvoicedMonthAsync(ExtraCharge charge, CancellationToken cancellationToken)
    {
        var invoiced = await _store.LastInvoicedMonthsAsync([charge.AccountId], [charge], cancellationToken);
        return invoiced.TryGetValue(charge.Code, out var last) ? last : null;
    }

    private async Task<ExtraChargeResult> FinishAsync(Change change, ExtraCharge charge, IReadOnlyList<AuditedStep> steps, CancellationToken cancellationToken)
    {
        foreach (var step in steps)
        {
            await _audit.WriteAsync(new BillingAuditEntry(change.AccountId, step.Action, change.Actor, change.AtUtc, step.BeforeJson, step.AfterJson), cancellationToken);
        }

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

    private sealed record ChainMember(ExtraCharge Charge, ExtraChargeChain Chain);
}
