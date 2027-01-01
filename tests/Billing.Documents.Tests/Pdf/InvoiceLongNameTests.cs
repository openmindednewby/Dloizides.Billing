using UglyToad.PdfPig;

namespace Billing.Documents.Tests.Pdf;

public sealed class InvoiceLongNameTests
{
    private const double ItemColumnRightPoints = (16 + 96) * 72 / 25.4;
    private const int NameLength = 60;

    [Fact]
    public void LongName_StaysInItsColumn()
    {
        var name = new string('W', NameLength);
        var invoice = SampleInvoices.Example2() with { Lines = [new InvoiceDocumentLine(name, 1m, 21250.00m, 21250.00m)] };

        var bytes = new MigraDocInvoiceRenderer().Render(invoice);

        using var pdf = PdfDocument.Open(bytes);
        var letters = pdf.GetPage(1).Letters.Where(letter => letter.Value == "W").ToList();
        Assert.Equal(NameLength, letters.Count);
        Assert.True(letters.Max(letter => letter.BoundingBox.Right) <= ItemColumnRightPoints, $"the name ends at {letters.Max(letter => letter.BoundingBox.Right):F1} pt, the column at {ItemColumnRightPoints:F1} pt");
    }

    [Theory]
    [InlineData("Custom report and a monthly support call for all four depots")]
    [InlineData("\u0388\u03ba\u03b8\u03b5\u03c3\u03b7 \u03c3\u03c5\u03bc\u03bc\u03cc\u03c1\u03c6\u03c9\u03c3\u03b7\u03c2")]
    public void Render_WithNameOfNormalWords_KeepsTheWordsWhole(string name)
    {
        var invoice = SampleInvoices.Example2() with { Lines = [new InvoiceDocumentLine(name, 1m, 21250.00m, 21250.00m)] };

        var bytes = new MigraDocInvoiceRenderer().Render(invoice);

        using var pdf = PdfDocument.Open(bytes);
        var words = pdf.GetPage(1).GetWords().Select(word => word.Text).ToList();
        Assert.All(name.Split(' '), word => Assert.Contains(word, words));
    }
}
