namespace Billing.Rating;

public sealed class RatingEngine : IRatingEngine
{
    public RatedPeriod Rate(RatingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.InvoicedMonths.Contains(input.Month))
        {
            throw new MonthAlreadyInvoicedException(input.Month);
        }

        var settings = new SettingBook(input.Settings, input.AccountId, input.Mode);
        var rater = new PeriodRater(new PriceBook(input.Prices), new SeatDays(input.SeatChanges, input.Holds));
        var months = MonthsToRate(input).ToList();
        var periodLines = months
            .SelectMany(month => rater.Rate(month, input.ActivationDate, settings.ModeFor(month)))
            .Concat(UnitLines.For(input, settings.LedgerStartFor(input.Month)))
            .Concat(ExtraChargeLines.For(input, months, settings))
            .OrderBy(line => BillingMonth.Of(line.From).Start)
            .ThenBy(line => line.Code.ExtraChargeId ?? 0L)
            .ThenBy(line => line.Code.Kind)
            .ThenBy(line => line.Code.Value, StringComparer.Ordinal)
            .ThenBy(line => line.From)
            .ThenByDescending(line => line.UnitAmount);
        var setupLines = input.InvoicedMonths.Count == 0 ? rater.Setup(input.ActivationDate) : [];
        var lines = setupLines.Concat(periodLines).ToList();
        var net = lines.Sum(line => line.Net);
        var vatAmount = input.Vat is { } vat ? Money.Round(net * vat.Rate) : 0m;

        return new RatedPeriod
        {
            AccountId = input.AccountId,
            Month = input.Month,
            Lines = lines,
            Net = net,
            VatAmount = vatAmount,
            Gross = net + vatAmount,
            VatText = input.Vat?.Text,
        };
    }

    private static IEnumerable<BillingMonth> MonthsToRate(RatingInput input)
    {
        for (var month = BillingMonth.Of(input.ActivationDate); month.Start < input.Month.Start; month = month.Next())
        {
            if (!input.InvoicedMonths.Contains(month))
            {
                yield return month;
            }
        }

        yield return input.Month;
    }
}
