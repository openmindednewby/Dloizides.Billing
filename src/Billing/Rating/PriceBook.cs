namespace Billing.Rating;

internal sealed class PriceBook
{
    private readonly IReadOnlyList<PriceSchedule> _prices;

    public PriceBook(IEnumerable<PriceSchedule> prices)
    {
        _prices = prices.OrderBy(price => price.EffectiveFrom).ThenBy(price => price.Id).ToList();
    }

    public PriceSchedule? InForce(ChargeCode code, DateOnly day)
    {
        var ofCode = _prices.Where(price => price.Code == code).ToList();
        return ofCode.LastOrDefault(price => price.EffectiveFrom <= day) ?? ofCode.FirstOrDefault();
    }

    public IReadOnlyList<PriceSegment> Segments(ChargeCode code, DateOnly from, DateOnly toExclusive)
    {
        var starts = _prices
            .Where(price => price.Code == code && price.EffectiveFrom > from && price.EffectiveFrom < toExclusive)
            .Select(price => price.EffectiveFrom)
            .Prepend(from)
            .Distinct()
            .Order()
            .ToList();

        return starts
            .Zip(starts.Skip(1).Append(toExclusive))
            .Select(span => InForce(code, span.First) is { } price ? new PriceSegment(price, span.First, span.Second) : null)
            .OfType<PriceSegment>()
            .ToList();
    }
}
