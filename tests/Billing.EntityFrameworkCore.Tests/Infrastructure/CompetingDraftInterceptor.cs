using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class CompetingDraftInterceptor : SaveChangesInterceptor
{
    private readonly PostgresFixture _postgres;
    private readonly Guid _accountId;
    private bool _raced;

    public CompetingDraftInterceptor(PostgresFixture postgres, Guid accountId)
    {
        _postgres = postgres;
        _accountId = accountId;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var draft = eventData.Context?.ChangeTracker.Entries<InvoiceDraft>().Select(entry => entry.Entity).FirstOrDefault(entity => entity.AccountId == _accountId);
        if (!_raced && draft is not null)
        {
            _raced = true;
            await using var other = _postgres.CreateContext();
            other.InvoiceDrafts.Add(new InvoiceDraft { AccountId = _accountId, Month = draft.Month, Lines = [], Warnings = [], Net = 0m, VatAmount = 0m, Gross = 0m });
            await other.SaveChangesAsync(cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
