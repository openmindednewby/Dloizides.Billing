using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Billing.Documents.Tests.Pdf;

public sealed class InvoiceColumnEdgeTests
{
    private const double PointTolerance = 0.1;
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
        Assert.Equal(tableEdge, RightEdge(page, "€237.50"), PointTolerance);
        Assert.Equal(tableEdge, RightEdge(page, "€1,487.50"), PointTolerance);
        Assert.Equal(tableEdge, RightEdge(page, "(EUR)"), PointTolerance);
    }

    private static void AssertHeadingsEndAboveNumbers(Page page)
    {
        Assert.Equal(RightEdge(page, "25"), RightEdge(page, "QTY"), PointTolerance);
        Assert.Equal(RightEdge(page, "€50.00"), RightEdge(page, "PRICE"), PointTolerance);
        Assert.Equal(RightEdge(page, "€1,250.00"), RightEdge(page, "AMOUNT"), PointTolerance);
    }

    private static double RightEdge(Page page, string word) =>
        page.GetWords().First(candidate => candidate.Text == word).Letters[^1].EndBaseLine.X;
}
