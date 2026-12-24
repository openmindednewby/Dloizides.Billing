using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Billing.Documents;
using UglyToad.PdfPig;

namespace Billing.Documents.Tests.Pdf;

public sealed partial class InvoicePdfTests
{
    private const double A4WidthPoints = 595.28;
    private const double A4HeightPoints = 841.89;
    private const double PointTolerance = 1.0;
    private const string ReverseChargeText = "Reverse charge: the customer accounts for the VAT.";

    private static readonly string[] OtherPdfLibraries = ["QuestPDF", "itext", "PdfPig", "UglyToad", "Syncfusion", "Aspose", "IronPdf", "DinkToPdf", "PuppeteerSharp", "wkhtmltopdf", "SelectPdf"];

    [Fact]
    public void AC_F1_InvoicePdf_PaymentSlip_OnePageA4_ReferenceAndBankAtFoot()
    {
        var invoice = SampleInvoices.Example2();

        var bytes = new MigraDocInvoiceRenderer().Render(invoice);

        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(1, pdf.NumberOfPages);
        var page = pdf.GetPage(1);
        Assert.InRange(page.Width, A4WidthPoints - PointTolerance, A4WidthPoints + PointTolerance);
        Assert.InRange(page.Height, A4HeightPoints - PointTolerance, A4HeightPoints + PointTolerance);
        var lowerHalf = page.GetWords().Where(word => word.BoundingBox.Bottom < page.Height / 2).Select(word => word.Text).ToList();
        Assert.Contains(invoice.Bank.Iban.Replace(" ", string.Empty, StringComparison.Ordinal), Squash(string.Concat(lowerHalf)), StringComparison.Ordinal);
        Assert.Contains(invoice.Number, string.Concat(lowerHalf), StringComparison.Ordinal);
        Assert.Equal(invoice.Number, invoice.PaymentReference);
    }

    [Fact]
    public void AC_F2_InvoicePdf_All27Fields_IssuerFromInputNotCode()
    {
        var first = SampleInvoices.Example2();
        var second = first with { Issuer = first.Issuer with { Name = "Harbour Ledger Services Ltd", Address = "4 Quay Road, 3036 Port Town", VatNumber = "VAT-0099887", RegistrationNumber = "REG-445566" } };

        var text = TextOf(new MigraDocInvoiceRenderer().Render(second));

        var line = second.Lines[3];
        string[] fields =
        [
            second.DocumentType, second.Issuer.Name, second.Issuer.Address, second.Issuer.VatNumber!, second.Issuer.RegistrationNumber!,
            second.Customer.Name, second.Customer.Address, second.Customer.VatNumber!,
            second.Number, "2027-02-01", "2027-01-01", "2027-01-31", "2027-03-03", second.PlanName,
            line.Description, "1,500", "2.00", "3,000.00",
            "21,250.00", "4,037.50", "25,287.50", second.Currency,
            second.Bank.Iban, second.Bank.Bic, second.PaymentReference, second.RecordsNote, second.Contact,
        ];
        var missing = fields.Where(field => !text.Contains(Squash(field), StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, "Fields missing from the PDF: " + string.Join(" | ", missing));
        Assert.Matches(PageNumberPattern(), text);
        Assert.DoesNotContain(Squash(first.Issuer.Name), text, StringComparison.Ordinal);
    }

    [Fact]
    public void AC_F3_InvoicePdf_RenderTwice_SameChecksum()
    {
        var invoice = SampleInvoices.Example2();
        var renderer = new MigraDocInvoiceRenderer();

        var firstHash = Convert.ToHexString(SHA256.HashData(renderer.Render(invoice)));
        var secondHash = Convert.ToHexString(SHA256.HashData(renderer.Render(invoice)));

        Assert.Equal(firstHash, secondHash);
    }

    [Fact]
    public void AC_F5_InvoicePdf_ReverseCharge_ShowsTextAndUtcFooter()
    {
        var invoice = SampleInvoices.Example2() with { VatRate = 0m, VatAmount = 0m, Total = 21250.00m, VatText = ReverseChargeText };

        var text = TextOf(new MigraDocInvoiceRenderer().Render(invoice));

        Assert.Contains(Squash(ReverseChargeText), text, StringComparison.Ordinal);
        Assert.Contains("UTC", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AC_F6_Documents_UsesMigraDoc_NoOtherPdfLibrary()
    {
        var referenced = typeof(MigraDocInvoiceRenderer).Assembly.GetReferencedAssemblies().Select(name => name.Name ?? string.Empty).ToList();

        Assert.Contains(referenced, name => name.StartsWith("MigraDoc", StringComparison.OrdinalIgnoreCase));
        var others = referenced.Where(name => OtherPdfLibraries.Any(library => name.Contains(library, StringComparison.OrdinalIgnoreCase))).ToList();
        Assert.True(others.Count == 0, "Billing.Documents references another PDF library: " + string.Join(", ", others));
    }

    [Fact]
    public void AC_F7_InvoicePdf_Example2_Gross25287_50()
    {
        var invoice = SampleInvoices.Example2();

        var text = TextOf(new MigraDocInvoiceRenderer().Render(invoice));

        Assert.Equal(25287.50m, invoice.Total);
        Assert.Contains("25,287.50", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AC_F8_InvoiceDocument_CarriesNoUserNames()
    {
        var modelTypes = new[] { typeof(InvoiceDocument), typeof(InvoiceParty), typeof(InvoiceDocumentLine), typeof(BankDetails) };

        var userMembers = modelTypes
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => $"{type.Name}.{property.Name}"))
            .Where(name => name.Contains("User", StringComparison.OrdinalIgnoreCase) || name.Contains("Actor", StringComparison.OrdinalIgnoreCase) || name.Contains("Seat", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(userMembers.Count == 0, "The invoice document model must hold no user or actor field: " + string.Join(", ", userMembers));
    }

    private static string TextOf(byte[] bytes)
    {
        using var pdf = PdfDocument.Open(bytes);
        return Squash(string.Concat(pdf.GetPages().Select(page => page.Text)));
    }

    private static string Squash(string value) => WhitespacePattern().Replace(value, string.Empty);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();

    [GeneratedRegex(@"(?i)page1(of|/)1")]
    private static partial Regex PageNumberPattern();
}
