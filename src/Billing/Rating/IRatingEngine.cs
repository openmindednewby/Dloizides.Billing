namespace Billing.Rating;

public interface IRatingEngine
{
    /// <summary>Rates one account month from its ledger rows, prices and settings, with no clock and no I/O.</summary>
    RatedPeriod Rate(RatingInput input);
}
