using Billing.Rating;

namespace Billing;

/// <summary>A mutable, unnumbered invoice proposal for one account month; replaced when the ledger changes before issue.</summary>
public sealed class InvoiceDraft
{
    public long Id { get; init; }

    public required Guid AccountId { get; init; }

    public required BillingMonth Month { get; init; }

    public required IReadOnlyList<RatedLine> Lines { get; set; }

    public required IReadOnlyList<DraftWarning> Warnings { get; set; }

    public required decimal Net { get; set; }

    public required decimal VatAmount { get; set; }

    public required decimal Gross { get; set; }

    public string? IssuedInvoiceNumber { get; set; }

    /// <summary>A new draft from a rated month and the account's missing details.</summary>
    public static InvoiceDraft From(RatedPeriod period, IReadOnlyList<DraftWarning> warnings)
    {
        ArgumentNullException.ThrowIfNull(period);
        return new InvoiceDraft
        {
            AccountId = period.AccountId,
            Month = period.Month,
            Lines = period.Lines,
            Warnings = warnings,
            Net = period.Net,
            VatAmount = period.VatAmount,
            Gross = period.Gross,
        };
    }

    /// <summary>True when the rated month gives exactly this draft's lines and totals.</summary>
    public bool Matches(RatedPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);
        return Net == period.Net
            && VatAmount == period.VatAmount
            && Gross == period.Gross
            && Lines.Count == period.Lines.Count
            && Lines.Zip(period.Lines).All(pair => SameLine(pair.First, pair.Second));
    }

    /// <summary>Replaces the lines, totals and warnings with a fresh rating of the same month.</summary>
    public void Replace(RatedPeriod period, IReadOnlyList<DraftWarning> warnings)
    {
        ArgumentNullException.ThrowIfNull(period);
        Lines = period.Lines;
        Warnings = warnings;
        Net = period.Net;
        VatAmount = period.VatAmount;
        Gross = period.Gross;
    }

    private static bool SameLine(RatedLine drafted, RatedLine rated) =>
        drafted.Code == rated.Code
        && string.Equals(drafted.Name, rated.Name, StringComparison.Ordinal)
        && drafted.Quantity == rated.Quantity
        && drafted.UnitAmount == rated.UnitAmount
        && drafted.From == rated.From
        && drafted.To == rated.To
        && drafted.Net == rated.Net
        && drafted.LedgerRowIds.Order().SequenceEqual(rated.LedgerRowIds.Order());
}
