namespace Billing;

/// <summary>An append-only price for one charge code of an account, in force from a date.</summary>
public sealed class PriceSchedule
{
    public const string DefaultCurrency = "EUR";

    private readonly string _currency = DefaultCurrency;

    public long Id { get; init; }

    public required Guid AccountId { get; init; }

    public required ChargeCode Code { get; init; }

    public required decimal UnitAmount { get; init; }

    public string Currency
    {
        get => _currency;
        init => _currency = string.Equals(value, DefaultCurrency, StringComparison.Ordinal)
            ? value
            : throw new ArgumentException($"Only {DefaultCurrency} prices are supported, got '{value}'.", nameof(value));
    }

    public required DateOnly EffectiveFrom { get; init; }

    public required Actor SetBy { get; init; }
}
