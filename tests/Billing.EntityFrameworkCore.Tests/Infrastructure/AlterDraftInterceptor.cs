using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class AlterDraftInterceptor : SaveChangesInterceptor
{
    private readonly Guid _accountId;
    private readonly Action<EntityEntry<InvoiceDraft>> _alter;
    private bool _altered;

    public AlterDraftInterceptor(Guid accountId, Action<EntityEntry<InvoiceDraft>> alter)
    {
        _accountId = accountId;
        _alter = alter;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var entry = eventData.Context?.ChangeTracker.Entries<InvoiceDraft>().FirstOrDefault(draft => draft.Entity.AccountId == _accountId);
        if (!_altered && entry is not null)
        {
            _altered = true;
            _alter(entry);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
