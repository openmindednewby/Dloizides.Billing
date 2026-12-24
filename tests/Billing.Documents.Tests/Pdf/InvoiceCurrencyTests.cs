using UglyToad.PdfPig;

namespace Billing.Documents.Tests.Pdf;

public sealed class InvoiceCurrencyTests
{
    [Fact]
    public void Render_WithEuroInvoice_ShowsEuroSignAndName()
    {
        var invoice = SampleInvoices.Example2() with { Currency = "EUR", Total = 4321.09m };

        var text = TextOf(new MigraDocInvoiceRenderer().Render(invoice));

        Assert.Contains("€4,321.09", text, StringComparison.Ordinal);
        Assert.Contains("Allamountsineuro(EUR)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WithUnmappedCurrency_ShowsCodeNotCultureSymbol()
    {
        var invoice = SampleInvoices.Example2() with { Currency = "USD", Total = 4321.09m };

        var text = TextOf(new MigraDocInvoiceRenderer().Render(invoice));

        Assert.Contains("USD4,321.09", text, StringComparison.Ordinal);
        Assert.Contains("AllamountsinUSD", text, StringComparison.Ordinal);
    }

    private static string TextOf(byte[] bytes)
    {
        using var pdf = PdfDocument.Open(bytes);
        return string.Concat(pdf.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text));
    }
}
