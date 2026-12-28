namespace Billing.Rating;

internal static class UnitLines
{
    public static IEnumerable<RatedLine> For(RatingInput input, DateOnly ledgerStart) =>
        Grouped(input, ledgerStart)
            .Concat(input.UsageBuckets)
            .Where(bucket => bucket.Code.Kind == ChargeKind.PerUnit)
            .Select(bucket => new RatedLine
            {
                Code = bucket.Code,
                Quantity = bucket.LedgerRowIds.Count,
                UnitAmount = bucket.UnitAmount,
                From = bucket.Month.Start,
                To = bucket.Month.LastDay,
                Net = Money.Round(bucket.LedgerRowIds.Count * bucket.UnitAmount),
                LedgerRowIds = bucket.LedgerRowIds,
            });

    private static IEnumerable<UsageBucket> Grouped(RatingInput input, DateOnly ledgerStart)
    {
        var fromUtc = UtcDay.Start(ledgerStart);
        var endUtc = UtcDay.Start(input.Month.NextStart);
        return input.UsageEvents
            .Where(usage => usage.OccurredAtUtc >= fromUtc && usage.OccurredAtUtc < endUtc)
            .OrderBy(usage => usage.Id)
            .GroupBy(usage => new UnitBucket(BillingMonth.Of(usage.OccurredAtUtc), usage.Code, usage.UnitPriceInForce))
            .Select(bucket => new UsageBucket
            {
                Month = bucket.Key.Month,
                Code = bucket.Key.Code,
                UnitAmount = bucket.Key.UnitAmount,
                LedgerRowIds = bucket.Select(usage => usage.Id).ToList(),
            });
    }
}
