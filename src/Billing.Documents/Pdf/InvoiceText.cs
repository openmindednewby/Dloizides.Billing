using System.Collections.Frozen;
using System.Globalization;

namespace Billing.Documents;

internal static class InvoiceText
{
    private const string MoneyFormat = "#,0.00";
    private const string QuantityFormat = "#,0.##";
    private const string DateFormat = "d MMM yyyy";
    private const decimal Percent = 100m;

    private static readonly FrozenDictionary<string, CurrencyName> Currencies = new Dictionary<string, CurrencyName>(StringComparer.Ordinal)
    {
        ["EUR"] = new("\u20ac", "euro"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static string Money(decimal amount, string currency)
    {
        var symbol = Currencies.TryGetValue(currency, out var name) ? name.Symbol : currency + " ";
        var sign = amount < 0 ? "-" : string.Empty;
        return sign + symbol + Math.Abs(amount).ToString(MoneyFormat, CultureInfo.InvariantCulture);
    }

    public static string Quantity(decimal quantity) => quantity.ToString(QuantityFormat, CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    public static string Period(DateOnly from, DateOnly to) =>
        from.Year == to.Year && from.Month == to.Month
            ? string.Create(CultureInfo.InvariantCulture, $"{from.Day}-{to.Day} {to:MMMM yyyy}")
            : Date(from) + " - " + Date(to);

    public static string CurrencyNote(string currency) =>
        Currencies.TryGetValue(currency, out var name)
            ? $"All amounts in {name.EnglishName} ({currency})"
            : $"All amounts in {currency}";

    public static string VatLabel(InvoiceDocument invoice) =>
        invoice.VatText ?? string.Create(CultureInfo.InvariantCulture, $"VAT {invoice.VatRate * Percent:0.##}% on {Money(invoice.Subtotal, invoice.Currency)}");

    private sealed record CurrencyName(string Symbol, string EnglishName);
}
