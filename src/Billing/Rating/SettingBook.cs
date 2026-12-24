using System.Globalization;
using System.Text.Json;

namespace Billing.Rating;

internal sealed class SettingBook
{
    private const string DateFormat = "yyyy-MM-dd";

    private readonly IReadOnlyList<BillingSetting> _settings;

    public SettingBook(IEnumerable<BillingSetting> settings, Guid accountId)
    {
        _settings = settings.Where(setting => setting.Scope == SettingScope.Global || setting.AccountId == accountId).ToList();
    }

    public PartMonthMode ModeFor(BillingMonth month) =>
        TextInForce(BillingSettingKeys.PartMonthMode, month) is { } mode
            ? Enum.Parse<PartMonthMode>(mode)
            : PartMonthMode.FullMonth;

    public DateOnly LedgerStartFor(BillingMonth month) =>
        TextInForce(BillingSettingKeys.LedgerStart, month) is { } start
            ? DateOnly.ParseExact(start, DateFormat, CultureInfo.InvariantCulture)
            : DateOnly.MinValue;

    private string? TextInForce(string key, BillingMonth month) =>
        _settings
            .Where(setting => string.Equals(setting.Key, key, StringComparison.Ordinal) && setting.EffectiveFrom < month.NextStart)
            .OrderByDescending(setting => setting.Scope == SettingScope.Account)
            .ThenByDescending(setting => setting.EffectiveFrom)
            .ThenByDescending(setting => setting.Id)
            .Select(setting => JsonSerializer.Deserialize<string>(setting.ValueJson))
            .FirstOrDefault();
}
