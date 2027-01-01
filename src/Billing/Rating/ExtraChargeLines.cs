namespace Billing.Rating;

internal static class ExtraChargeLines
{
    public static IEnumerable<RatedLine> For(RatingInput input, IReadOnlyList<BillingMonth> months, SettingBook settings) =>
        months.SelectMany(month => input.ExtraCharges
            .Where(charge => charge.AccountId == input.AccountId && charge.RemovedAtUtc is null && IsDue(charge, month, BillingMonth.Of(input.ActivationDate)))
            .Select(charge => Line(charge, month, input.ActivationDate, settings.ModeFor(month))));

    private static bool IsDue(ExtraCharge charge, BillingMonth month, BillingMonth activationMonth)
    {
        var firstDue = charge.FirstMonth.Start > activationMonth.Start ? charge.FirstMonth : activationMonth;
        return charge.Kind == ChargeKind.OneOff
            ? month == firstDue
            : month.Start >= firstDue.Start && (charge.LastMonth is not { } last || month.Start <= last.Start);
    }

    private static RatedLine Line(ExtraCharge charge, BillingMonth month, DateOnly activation, PartMonthMode mode)
    {
        var from = activation > month.Start ? activation : month.Start;
        var days = month.NextStart.DayNumber - from.DayNumber;
        var splitsByDays = charge.Kind == ChargeKind.PerPeriod && mode == PartMonthMode.ByDays && days < month.Days;
        return new RatedLine
        {
            Code = charge.Code,
            Name = charge.Name,
            Quantity = splitsByDays ? days : 1m,
            UnitAmount = charge.Amount,
            From = from,
            To = month.LastDay,
            Net = Money.Round(splitsByDays ? charge.Amount * days / month.Days : charge.Amount),
            LedgerRowIds = [charge.Id],
        };
    }
}
