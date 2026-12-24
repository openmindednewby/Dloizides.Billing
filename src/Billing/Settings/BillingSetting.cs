namespace Billing;

public sealed class BillingSetting
{
    public long Id { get; init; }

    public required string Key { get; init; }

    public required string ValueJson { get; init; }

    public required DateOnly EffectiveFrom { get; init; }

    public required SettingScope Scope { get; init; }

    public Guid? AccountId { get; init; }

    public required Actor SetBy { get; init; }
}
