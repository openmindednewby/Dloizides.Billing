using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.EntityFrameworkCore;

/// <summary>Daily dunning: reminders at due + 7 and + 14, a non-payment hold at due + 30.</summary>
public sealed class DunningService
{
    public const int FirstReminderDays = 7;
    public const int SecondReminderDays = 14;
    public const int HoldDays = 30;
    public static readonly Actor SystemActor = new("system", Guid.Empty);

    private const int ProgressEvery = 100;
    private const int FailedAccountsOfACommonFault = 2;

    private static readonly Action<ILogger, int, int, Exception?> LogProgress = LoggerMessage.Define<int, int>(
        LogLevel.Information,
        new EventId(7421, "DunningProgress"),
        "Dunning checked {Done} of {Total} unpaid invoices");

    private static readonly Action<ILogger, Guid, string, Exception?> LogReminderFailed = LoggerMessage.Define<Guid, string>(
        LogLevel.Error,
        new EventId(7422, "DunningReminderFailed"),
        "Reminder of account {AccountId} for {InvoiceNumber} failed; the others go on and it is tried again on the next run");

    private static readonly Action<ILogger, Guid, Exception?> LogHoldFailed = LoggerMessage.Define<Guid>(
        LogLevel.Error,
        new EventId(7423, "DunningHoldFailed"),
        "The hold of account {AccountId} cannot be decided: its hold setting cannot be read; the others go on");

    private readonly InvoicingStore _invoicing;
    private readonly MoneyStore _store;
    private readonly HoldJournal _journal;
    private readonly IDunningReminderSender _sender;
    private readonly TimeProvider _clock;
    private readonly ILogger<DunningService> _logger;

    public DunningService(BillingDbContext context, IDunningReminderSender sender, IBillingAuditWriter audit, TimeProvider? clock = null, ILogger<DunningService>? logger = null)
    {
        _invoicing = new InvoicingStore(context);
        _store = new MoneyStore(context);
        _journal = new HoldJournal(_store, audit);
        _sender = sender;
        _clock = clock ?? TimeProvider.System;
        _logger = logger ?? NullLogger<DunningService>.Instance;
    }

    /// <summary>Runs for today and catches up missed days; a failed send is skipped, a failed dependency stops.</summary>
    public async Task<DunningRun> RunAsync(CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var unpaid = await _store.UnpaidDueOnOrBeforeAsync(today.AddDays(-FirstReminderDays), cancellationToken);
        var reminders = await SendRemindersAsync(unpaid, today, now, cancellationToken);
        var holds = await PlaceHoldsAsync(unpaid, today, cancellationToken);
        if (holds.WaitingForGlobalSetting > 0)
        {
            throw new InvalidOperationException(
                $"The global automatic hold setting cannot be read; the due holds of {holds.WaitingForGlobalSetting} accounts wait for it.");
        }

        ThrowWhenEveryAccountFailed(reminders, holds);
        return new DunningRun(reminders.Sent, holds.Placed) { RemindersFailed = reminders.Failed, HoldsFailed = holds.FailedAccounts.Count };
    }

    /// <summary>Places a non-payment hold on one account under the same rules as a run; true when one was placed.</summary>
    public async Task<bool> PlaceHoldAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var operationId = Guid.NewGuid();
        return await AccountTransaction.RunAsync(
            _invoicing,
            accountId,
            token => PlaceLockedAsync(accountId, operationId, token),
            async token => new ExecutionResult<bool>(await _store.HoldEventExistsAsync(accountId, AccessHoldEventKind.Placed, operationId, token), result: true),
            false,
            cancellationToken);
    }

    private static void ThrowWhenEveryAccountFailed(ReminderCounts reminders, HoldCounts holds)
    {
        var failed = reminders.FailedAccounts.Union(holds.FailedAccounts).Count();
        if (NoneSucceeded(reminders.FailedAccounts.Count, reminders.Sent)
            || NoneSucceeded(holds.FailedAccounts.Count, holds.Decided)
            || NoneSucceeded(failed, reminders.Sent + holds.Decided))
        {
            throw new InvalidOperationException($"No reminder or no hold succeeded, {failed} accounts failed; suspect a common fault.");
        }
    }

    private static bool NoneSucceeded(int failedAccounts, int succeeded) => succeeded == 0 && failedAccounts >= FailedAccountsOfACommonFault;

    private static int StageOn(DateOnly dueDate, DateOnly today) =>
        today.DayNumber - dueDate.DayNumber >= SecondReminderDays ? SecondReminderDays : FirstReminderDays;

    private async Task<ReminderCounts> SendRemindersAsync(IReadOnlyList<OpenInvoice> unpaid, DateOnly today, DateTime now, CancellationToken cancellationToken)
    {
        var sent = (await _store.SentRemindersAsync(unpaid.Select(invoice => invoice.Id).ToList(), cancellationToken))
            .ToLookup(row => row.InvoiceId, row => row.DaysAfterDue);
        var count = 0;
        var failed = 0;
        var failedAccounts = new HashSet<Guid>();
        for (var index = 0; index < unpaid.Count; index++)
        {
            var invoice = unpaid[index];
            var stage = StageOn(invoice.DueDate, today);
            if (!sent[invoice.Id].Any(days => days >= stage))
            {
                if (await TrySendAsync(invoice, stage, cancellationToken))
                {
                    _store.Add(new SentReminder { InvoiceId = invoice.Id, AccountId = invoice.AccountId, DaysAfterDue = stage, SentAtUtc = now });
                    await _store.SaveAsync(cancellationToken);
                    count++;
                }
                else
                {
                    failed++;
                    failedAccounts.Add(invoice.AccountId);
                }
            }

            if ((index + 1) % ProgressEvery == 0)
            {
                LogProgress(_logger, index + 1, unpaid.Count, null);
            }
        }

        return new ReminderCounts(count, failed, failedAccounts);
    }

    private async Task<bool> TrySendAsync(OpenInvoice invoice, int stage, CancellationToken cancellationToken)
    {
        try
        {
            await _sender.SendAsync(new DunningReminder(invoice.AccountId, invoice.Id, invoice.Number, invoice.DueDate, stage, invoice.Open), cancellationToken);
            return true;
        }
        catch (Exception exception) when (!DependencyFailure.Is(exception))
        {
            LogReminderFailed(_logger, invoice.AccountId, invoice.Number, exception);
            return false;
        }
    }

    private async Task<HoldCounts> PlaceHoldsAsync(IReadOnlyList<OpenInvoice> unpaid, DateOnly today, CancellationToken cancellationToken)
    {
        var lastHoldDue = today.AddDays(-HoldDays);
        var overdueByAccount = unpaid.Where(invoice => invoice.DueDate <= lastHoldDue).GroupBy(invoice => invoice.AccountId);
        var placed = 0;
        var decided = 0;
        var failed = new HashSet<Guid>();
        var waitingForGlobal = 0;
        foreach (var account in overdueByAccount)
        {
            try
            {
                if (await PlaceHoldAsync(account.Key, cancellationToken))
                {
                    placed++;
                }

                decided++;
            }
            catch (JsonException unreadable)
            {
                if (await _store.UsesGlobalAutoBlockAsync(account.Key, today, cancellationToken))
                {
                    waitingForGlobal++;
                }
                else
                {
                    failed.Add(account.Key);
                    LogHoldFailed(_logger, account.Key, unreadable);
                }
            }
        }

        return new HoldCounts(placed, decided, failed, waitingForGlobal);
    }

    private async Task<bool> PlaceLockedAsync(Guid accountId, Guid operationId, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var overdue = await _store.UnpaidNumbersDueOnOrBeforeAsync(accountId, today.AddDays(-HoldDays), cancellationToken);
        if (overdue.Count == 0 || !await _store.AutoBlockOnAsync(accountId, today, cancellationToken))
        {
            return false;
        }

        var state = await _store.HoldStateAsync(accountId, now, cancellationToken);
        if (state.Active || state.IsPostponedOn(today))
        {
            return false;
        }

        var row = new AccessHoldEvent
        {
            AccountId = accountId,
            Kind = AccessHoldEventKind.Placed,
            Reason = HoldReason.NonPayment,
            OperationId = operationId,
            Note = $"overdue: {string.Join(", ", overdue)}",
            Actor = SystemActor,
            AtUtc = now,
        };
        await _journal.AppendAsync(state, row, cancellationToken);
        return true;
    }

    private sealed record ReminderCounts(int Sent, int Failed, IReadOnlySet<Guid> FailedAccounts);

    private sealed record HoldCounts(int Placed, int Decided, IReadOnlySet<Guid> FailedAccounts, int WaitingForGlobalSetting);
}
