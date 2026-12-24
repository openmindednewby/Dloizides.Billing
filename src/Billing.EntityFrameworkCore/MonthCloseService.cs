using System.Globalization;
using Billing.Rating;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.EntityFrameworkCore;

/// <summary>Drafts one unnumbered invoice per billable account month that has no draft and no issued invoice yet.</summary>
public sealed class MonthCloseService
{
    public const int ProgressEvery = 50;

    private static readonly Action<ILogger, int, int, string, Exception?> LogProgress = LoggerMessage.Define<int, int, string>(
        LogLevel.Information,
        new EventId(7401, "MonthCloseProgress"),
        "Month close {Done}/{Total} accounts for {Month}");

    private static readonly Action<ILogger, int, string, Exception?> LogSkipped = LoggerMessage.Define<int, string>(
        LogLevel.Warning,
        new EventId(7402, "MonthCloseSkipped"),
        "Month close skipped {Skipped} accounts for {Month}: another run drafted them first");

    private readonly IRatingEngine _engine;
    private readonly InvoicingStore _store;
    private readonly TimeProvider _clock;
    private readonly ILogger<MonthCloseService> _logger;

    public MonthCloseService(BillingDbContext context, IRatingEngine engine, TimeProvider? clock = null, ILogger<MonthCloseService>? logger = null)
    {
        _engine = engine;
        _store = new InvoicingStore(context);
        _clock = clock ?? TimeProvider.System;
        _logger = logger ?? NullLogger<MonthCloseService>.Instance;
    }

    /// <summary>Rates each account on its own and saves its draft; returns the drafts this run created and how many it skipped.</summary>
    public async Task<MonthCloseDraftCollection> DraftMonthAsync(BillingMonth month, CancellationToken cancellationToken)
    {
        if (UtcDay.Start(month.NextStart) > _clock.GetUtcNow().UtcDateTime)
        {
            throw new MonthNotClosedException(month);
        }

        var accounts = await _store.AccountsWithoutDraftAsync(month, cancellationToken);
        var drafts = new List<InvoiceDraft>();
        var skipped = 0;
        var monthText = month.Start.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        for (var done = 1; done <= accounts.Count; done++)
        {
            var account = accounts[done - 1];
            if (await _store.RatingInputAsync(account, month, cancellationToken) is { } input)
            {
                var draft = InvoiceDraft.From(_engine.Rate(input), InvoicingStore.WarningsFor(account));
                if (await _store.TryAddDraftAsync(draft, cancellationToken))
                {
                    drafts.Add(draft);
                }
                else
                {
                    skipped++;
                }
            }

            if (done % ProgressEvery == 0 || done == accounts.Count)
            {
                LogProgress(_logger, done, accounts.Count, monthText, null);
            }
        }

        if (skipped > 0)
        {
            LogSkipped(_logger, skipped, monthText, null);
        }

        return new MonthCloseDraftCollection(drafts, skipped);
    }
}
