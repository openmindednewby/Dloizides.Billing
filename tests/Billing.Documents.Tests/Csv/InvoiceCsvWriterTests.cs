using System.Globalization;
using System.Text;

namespace Billing.Documents.Tests.Csv;

public sealed class InvoiceCsvWriterTests
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    private static readonly DateTime OccurredAtUtc = new(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AC_E3_InvoiceCsv_Utf8BomCommaInvariantDecimals_UnderGermanCulture()
    {
        var lines = new[] { new InvoiceCsvLine(1, "fee", 1234.50m, [new InvoiceCsvCharge(101, OccurredAtUtc, 1m, 1234.5m, 1234.5m)]) };
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        byte[] bytes;
        try
        {
            bytes = InvoiceCsvWriter.Write("FR-2027-0001", lines);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal(Utf8Bom, bytes.Take(3).ToArray());
        var rows = Rows(bytes);
        Assert.Equal(rows[0].Length, rows[1].Length);
        Assert.Contains("1234.50", rows[1]);
        Assert.DoesNotContain(rows[1], cell => cell.Contains("1234,5", StringComparison.Ordinal));
    }

    [Fact]
    public void AC_E1_InvoiceCsv_EveryLedgerRowOnceWithItsLine()
    {
        var lines = new[]
        {
            new InvoiceCsvLine(1, "fee", 2000.00m, [new InvoiceCsvCharge(11, OccurredAtUtc, 1m, 2000m, 2000m)]),
            new InvoiceCsvLine(2, "unit:item", 6.00m, [new InvoiceCsvCharge(21, OccurredAtUtc, 1m, 2m, 2m), new InvoiceCsvCharge(22, OccurredAtUtc, 1m, 2m, 2m), new InvoiceCsvCharge(23, OccurredAtUtc, 1m, 2m, 2m)]),
        };

        var rows = Rows(InvoiceCsvWriter.Write("FR-2027-0002", lines));

        var header = rows[0].ToList();
        var idColumn = header.IndexOf("ledger_row_id");
        var lineColumn = header.IndexOf("line_number");
        var pairs = rows.Skip(1).Select(row => (row[idColumn], row[lineColumn])).ToList();
        Assert.Equal([("11", "1"), ("21", "2"), ("22", "2"), ("23", "2")], pairs);
    }

    [Fact]
    public void AC_E2_InvoiceCsv_RowCountAndSumEqualInvoiceLines()
    {
        var lines = new[]
        {
            new InvoiceCsvLine(1, "seat", 100.00m, [new InvoiceCsvCharge(31, OccurredAtUtc, 1m, 50m, 50m), new InvoiceCsvCharge(32, OccurredAtUtc, 1m, 50m, 50m)]),
            new InvoiceCsvLine(2, "unit:item", 3.50m, [new InvoiceCsvCharge(41, OccurredAtUtc, 1m, 1.75m, 1.75m), new InvoiceCsvCharge(42, OccurredAtUtc, 1m, 1.75m, 1.75m)]),
        };

        var rows = Rows(InvoiceCsvWriter.Write("FR-2027-0003", lines));

        var amountColumn = rows[0].ToList().IndexOf("amount");
        Assert.Equal(4, rows.Count - 1);
        Assert.Equal(103.50m, rows.Skip(1).Sum(row => decimal.Parse(row[amountColumn], CultureInfo.InvariantCulture)));
    }

    private static List<string[]> Rows(byte[] bytes) =>
        Encoding.UTF8.GetString(bytes.AsSpan(Utf8Bom.Length))
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(','))
            .ToList();
}
