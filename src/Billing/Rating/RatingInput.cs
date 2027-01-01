namespace Billing.Rating;

public sealed record RatingInput
{
    public required Guid AccountId { get; init; }

    public required BillingMonth Month { get; init; }

    public required DateOnly ActivationDate { get; init; }

    public required IReadOnlyList<PriceSchedule> Prices { get; init; }

    public required IReadOnlyList<BillingSetting> Settings { get; init; }

    public required IReadOnlyList<UsageEvent> UsageEvents { get; init; }

    public IReadOnlyList<UsageBucket> UsageBuckets { get; init; } = [];

    public IReadOnlyList<ExtraCharge> ExtraCharges { get; init; } = [];

    public required IReadOnlyList<SeatChange> SeatChanges { get; init; }

    public required IReadOnlyList<HoldInterval> Holds { get; init; }

    public required IReadOnlyList<BillingMonth> InvoicedMonths { get; init; }

    public VatTreatment? Vat { get; init; }

    public PartMonthMode Mode { get; init; }
}
