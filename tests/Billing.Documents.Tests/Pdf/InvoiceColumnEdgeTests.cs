using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Billing.Documents.Tests.Pdf;

public sealed class InvoiceColumnEdgeTests
{
    private const double GlyphWidthRoundingPoints = 0.2;
    private const int LinesOfTwoPages = 40;

    private static readonly InvoiceDocumentLine Line = new("Reports", 25m, 50.00m, 1250.00m);

    [Theory]
    [InlineData("Invoice")]
    [InlineData("Credit note")]
    public void Render_WithNumberColumns_EndsEachHeadingAboveItsNumbers(string documentType)
    {
        var document = SampleInvoices.Example2() with { DocumentType = documentType, Lines = [Line] };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        AssertHeadingsEndAboveNumbers(pdf.GetPage(1));
    }

    [Fact]
    public void Render_WithLinesOnASecondPage_EndsItsHeadingsAboveTheNumbers()
    {
        var document = SampleInvoices.Example2() with { Lines = [.. Enumerable.Repeat(Line, LinesOfTwoPages)] };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        AssertHeadingsEndAboveNumbers(pdf.GetPage(2));
    }

    [Fact]
    public void Render_WithTotals_EndsThemAtTheEdgeOfTheTable()
    {
        var document = SampleInvoices.Example2() with { Lines = [Line], Subtotal = 1250.00m, VatAmount = 237.50m, Total = 1487.50m };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        var page = pdf.GetPage(1);
        var tableEdge = RightEdge(page, "€1,250.00");
        Assert.Equal(tableEdge, RightEdge(page, "€237.50"), GlyphWidthRoundingPoints);
        Assert.Equal(tableEdge, RightEdge(page, "€1,487.50"), GlyphWidthRoundingPoints);
        Assert.Equal(tableEdge, RightEdge(page, "(EUR)"), GlyphWidthRoundingPoints);
    }

    [Theory]
    [InlineData("Invoice", 1, "€1,189,999.99")]
    [InlineData("Credit note", -1, "-€1,189,999.99")]
    public void Render_WithATotalWiderThanItsColumn_KeepsItOnOneLineBesideItsLabel(string documentType, int sign, string total)
    {
        var document = SampleInvoices.Example2() with
        {
            DocumentType = documentType, Lines = [Line], Subtotal = sign * 999_999.99m, VatAmount = sign * 190_000.00m, Total = sign * 1_189_999.99m,
        };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        AssertOnOneLine(pdf.GetPage(1), "due", total);
    }

    [Fact]
    public void Render_WithANegativeSubtotalWiderThanItsColumn_KeepsItOnOneLineBesideItsLabel()
    {
        var document = SampleInvoices.Example2() with { Lines = [Line], Subtotal = -1_000_000_000.00m };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        AssertOnOneLine(pdf.GetPage(1), "Subtotal", "-€1,000,000,000.00");
    }

    [Theory]
    [InlineData("PAY", "CY17")]
    [InlineData("BIC", "TESTCY2N")]
    [InlineData("PAYMENT", "REF-77")]
    public void Render_WithAPaymentBox_StartsEachLabelWhereItsValueStarts(string label, string value)
    {
        var bank = new BankDetails("CY17 0020 0128 0000 0012 0052 7600", "TESTCY2N");
        var document = SampleInvoices.Example2() with { Bank = bank, PaymentReference = "REF-77" };

        using var pdf = PdfDocument.Open(new MigraDocInvoiceRenderer().Render(document));

        var page = pdf.GetPage(1);
        Assert.Equal(LeftEdgeInPaymentBox(page, value), LeftEdgeInPaymentBox(page, label), GlyphWidthRoundingPoints);
    }

    private static void AssertHeadingsEndAboveNumbers(Page page)
    {
        Assert.Equal(RightEdge(page, "25"), RightEdge(page, "QTY"), GlyphWidthRoundingPoints);
        Assert.Equal(RightEdge(page, "€50.00"), RightEdge(page, "PRICE"), GlyphWidthRoundingPoints);
        Assert.Equal(RightEdge(page, "€1,250.00"), RightEdge(page, "AMOUNT"), GlyphWidthRoundingPoints);
    }

    private static void AssertOnOneLine(Page page, string labelEnd, string amount)
    {
        var tableEdge = RightEdge(page, "AMOUNT");
        var label = page.GetWords().Single(word => word.Text == labelEnd).Letters[^1];
        var line = page.GetWords().Where(word => Math.Abs(word.Letters[0].StartBaseLine.Y - label.StartBaseLine.Y) < GlyphWidthRoundingPoints).ToList();
        var printed = Assert.Single(line, word => Math.Abs(word.Letters[^1].EndBaseLine.X - tableEdge) < GlyphWidthRoundingPoints);
        Assert.Equal(amount, printed.Text);
        Assert.True(printed.Letters[0].StartBaseLine.X > label.EndBaseLine.X, "the amount runs into its label");
    }

    private static double LeftEdgeInPaymentBox(Page page, string word) =>
        page.GetWords().Select(candidate => (candidate.Text, Start: candidate.Letters[0].StartBaseLine))
            .Single(candidate => candidate.Text == word && candidate.Start.X > page.Width / 2 && candidate.Start.Y < page.Height / 2).Start.X;

    private static double RightEdge(Page page, string word) =>
        page.GetWords().First(candidate => candidate.Text == word).Letters[^1].EndBaseLine.X;
}
