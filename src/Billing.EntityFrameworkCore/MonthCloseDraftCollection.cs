using System.Collections.ObjectModel;

namespace Billing.EntityFrameworkCore;

/// <summary>The drafts one month-close run created, and the accounts it skipped.</summary>
public sealed class MonthCloseDraftCollection : ReadOnlyCollection<InvoiceDraft>
{
    public MonthCloseDraftCollection(IList<InvoiceDraft> drafts, int skipped)
        : base(drafts)
    {
        Skipped = skipped;
        SkippedAccountIds = [];
    }

    public MonthCloseDraftCollection(IList<InvoiceDraft> drafts, IReadOnlyList<Guid> skippedAccountIds)
        : base(drafts)
    {
        ArgumentNullException.ThrowIfNull(skippedAccountIds);
        Skipped = skippedAccountIds.Count;
        SkippedAccountIds = skippedAccountIds;
    }

    public int Skipped { get; }

    public IReadOnlyList<Guid> SkippedAccountIds { get; }
}
