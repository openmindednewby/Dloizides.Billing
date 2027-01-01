using System.Globalization;

namespace Billing;

/// <summary>What an extra charge may hold: a one-line name, a positive amount in cents, and months that fit its kind.</summary>
public static class ExtraChargeLimits
{
    public const int NameLength = 60;
    public const int MonthsAhead = 24;
    public const decimal MinAmount = 0.01m;
    public const decimal MaxAmount = 999_999.99m;

    private const int AmountDecimals = 2;

    /// <summary>The first rule the request breaks on its own, before any stored data is read; null when it breaks none.</summary>
    public static ExtraChargeOutcome? Problem(ExtraChargeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.OperationId == Guid.Empty)
        {
            return ExtraChargeOutcome.InvalidOperationId;
        }

        if (!IsName(request.Name))
        {
            return ExtraChargeOutcome.InvalidName;
        }

        if (request.Amount is < MinAmount or > MaxAmount || decimal.Round(request.Amount, AmountDecimals) != request.Amount)
        {
            return ExtraChargeOutcome.InvalidAmount;
        }

        return request.Kind switch
        {
            ChargeKind.OneOff => request.LastMonth is null ? null : ExtraChargeOutcome.InvalidMonths,
            ChargeKind.PerPeriod => request.LastMonth is { } last && last.Start < request.FirstMonth.Start ? ExtraChargeOutcome.InvalidMonths : null,
            _ => ExtraChargeOutcome.InvalidKind,
        };
    }

    private static bool IsName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= NameLength && !name.Any(BreaksTheLine);

    private static bool BreaksTheLine(char character) =>
        char.IsControl(character) || char.GetUnicodeCategory(character) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
