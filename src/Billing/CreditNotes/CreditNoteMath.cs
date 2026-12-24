using Billing.Rating;

namespace Billing;

/// <summary>Credit note sums: each line rounded to cents, VAT worked out once on the net total, all negative.</summary>
public static class CreditNoteMath
{
    /// <summary>The negative rounded net of one credited quantity.</summary>
    public static decimal LineNet(CreditQuantity line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return -Money.Round(line.Quantity * line.UnitAmount);
    }

    /// <summary>Totals of the credited quantities under the invoice's VAT treatment.</summary>
    public static CreditNoteTotals Totals(IEnumerable<CreditQuantity> lines, VatTreatment vat) =>
        TotalsOfNets(lines.Select(LineNet), vat);

    /// <summary>Totals of already rounded negative line nets under the invoice's VAT treatment.</summary>
    public static CreditNoteTotals TotalsOfNets(IEnumerable<decimal> lineNets, VatTreatment vat)
    {
        ArgumentNullException.ThrowIfNull(vat);
        var net = lineNets.Sum();
        var vatAmount = Money.Round(net * vat.Rate);
        return new CreditNoteTotals(net, vatAmount, net + vatAmount);
    }
}
