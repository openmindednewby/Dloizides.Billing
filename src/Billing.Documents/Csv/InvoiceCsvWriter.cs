using System.Globalization;
using System.Text;

namespace Billing.Documents;

/// <summary>Writes the charges behind one invoice as UTF-8 CSV with a BOM, commas and invariant decimals.</summary>
public static class InvoiceCsvWriter
{
    private const string RowEnd = "\r\n";
    private const char FormulaGuard = '\'';
    private const string AmountFormat = "0.00";
    private const string UnitAmountFormat = "0.00######";
    private const string QuantityFormat = "0.##########";
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    private static readonly string[] Header = ["invoice_number", "line_number", "code", "ledger_row_id", "occurred_at_utc", "quantity", "unit_amount", "amount"];
    private static readonly char[] QuotedCharacters = [',', '"', '\r', '\n', ';', '\t'];
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@'];
    private static readonly char[] LeadingFormulaControls = ['\t', '\r'];
    private static readonly char[] FormulaBoundaries = [';', ',', '\t', '\r', '\n', '"'];

    /// <summary>Returns the CSV bytes, one row per ledger row, in line order.</summary>
    public static byte[] Write(string invoiceNumber, IReadOnlyList<InvoiceCsvLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var mismatch = lines.FirstOrDefault(line => line.Charges.Sum(charge => charge.Amount) != line.Amount);
        if (mismatch is not null)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"Invoice {invoiceNumber} line {mismatch.LineNumber}: its ledger rows do not sum to the line amount."));
        }

        var rows = lines.SelectMany(line => line.Charges.Select(charge => Row(invoiceNumber, line, charge)));
        var text = string.Concat(rows.Prepend(Header).Select(cells => string.Join(',', cells.Select(Escape)) + RowEnd));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];
    }

    private static string[] Row(string invoiceNumber, InvoiceCsvLine line, InvoiceCsvCharge charge) =>
    [
        invoiceNumber,
        line.LineNumber.ToString(CultureInfo.InvariantCulture),
        line.Code,
        charge.LedgerRowId.ToString(CultureInfo.InvariantCulture),
        charge.OccurredAtUtc.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture),
        charge.Quantity.ToString(QuantityFormat, CultureInfo.InvariantCulture),
        charge.UnitAmount.ToString(UnitAmountFormat, CultureInfo.InvariantCulture),
        charge.Amount.ToString(AmountFormat, CultureInfo.InvariantCulture),
    ];

    private static string Escape(string cell)
    {
        var guarded = IsInvariantDecimal(cell) ? cell : GuardFormulaStarts(cell);
        var needsQuotes = !string.Equals(guarded, cell, StringComparison.Ordinal) || guarded.IndexOfAny(QuotedCharacters) >= 0;
        return needsQuotes ? Quote(guarded) : cell;
    }

    private static bool IsInvariantDecimal(string cell) =>
        decimal.TryParse(cell, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);

    private static string GuardFormulaStarts(string cell)
    {
        var guarded = new StringBuilder(cell.Length + 2);
        if (cell.Length > 0 && LeadingFormulaControls.Contains(cell[0]))
        {
            guarded.Append(FormulaGuard);
        }

        var atBoundary = true;
        foreach (var character in cell)
        {
            if (atBoundary && FormulaStarts.Contains(character))
            {
                guarded.Append(FormulaGuard);
            }

            guarded.Append(character);
            atBoundary = FormulaBoundaries.Contains(character) || (atBoundary && char.IsWhiteSpace(character));
        }

        return guarded.ToString();
    }

    private static string Quote(string cell) => "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
