using System.Collections.ObjectModel;

namespace Billing.EntityFrameworkCore;

/// <summary>The drafts one month-close run created, and how many accounts it skipped because another run drafted them first.</summary>
public sealed class MonthCloseDraftCollection : ReadOnlyCollection<InvoiceDraft>
{
    public MonthCloseDraftCollection(IList<InvoiceDraft> drafts, int skipped)
        : base(drafts)
    {
        Skipped = skipped;
    }

    public int Skipped { get; }
}
