namespace Billing.Rating;

internal static class UnitLines
{
    public static IEnumerable<RatedLine> For(RatingInput input, DateOnly ledgerStart)
    {
        var fromUtc = UtcDay.Start(ledgerStart);
        var endUtc = UtcDay.Start(input.Month.NextStart);
        return input.UsageEvents
            .Where(usage => usage.Code.Kind == ChargeKind.PerUnit && usage.OccurredAtUtc >= fromUtc && usage.OccurredAtUtc < endUtc)
            .GroupBy(usage => new UnitBucket(BillingMonth.Of(usage.OccurredAtUtc), usage.Code, usage.UnitPriceInForce))
            .Where(bucket => !input.InvoicedMonths.Contains(bucket.Key.Month))
            .Select(bucket => new RatedLine
            {
                Code = bucket.Key.Code,
                Quantity = bucket.Count(),
                UnitAmount = bucket.Key.UnitAmount,
                From = bucket.Key.Month.Start,
                To = bucket.Key.Month.LastDay,
                Net = Money.Round(bucket.Count() * bucket.Key.UnitAmount),
                LedgerRowIds = bucket.Select(usage => usage.Id).ToList(),
            });
    }
}
