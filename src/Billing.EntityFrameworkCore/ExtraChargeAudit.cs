using System.Globalization;
using System.Text.Json;

namespace Billing.EntityFrameworkCore;

internal static class ExtraChargeAudit
{
    private const string MonthFormat = "yyyy-MM";

    public static string Json(ExtraCharge charge) =>
        JsonSerializer.Serialize(new AuditedCharge(charge.Id, charge.Name, charge.Amount, charge.Kind.ToString(), Text(charge.FirstMonth), charge.LastMonth is { } last ? Text(last) : null, charge.ReplacesId));

    private static string Text(BillingMonth month) => month.Start.ToString(MonthFormat, CultureInfo.InvariantCulture);

    private sealed record AuditedCharge(long Id, string Name, decimal Amount, string Kind, string FirstMonth, string? LastMonth, long? ReplacesId);
}
