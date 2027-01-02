using System.Security.Cryptography;
using System.Text;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Billing.Documents;

/// <summary>Renders the payment-slip invoice with MigraDoc; the same invoice gives the same bytes.</summary>
public sealed class MigraDocInvoiceRenderer : IInvoiceRenderer
{
    static MigraDocInvoiceRenderer() => GlobalFontSettings.FontResolver ??= new InvoiceFontResolver();

    /// <inheritdoc/>
    public byte[] Render(InvoiceDocument invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        return PdfDrawing.Run(() => Draw(invoice));
    }

    private static byte[] Draw(InvoiceDocument invoice)
    {
        var renderer = new PdfDocumentRenderer() { Document = Build(invoice), PdfDocument = new PdfDocument() };
        renderer.RenderDocument();
        return Save(renderer.PdfDocument, invoice);
    }

    private static Document Build(InvoiceDocument invoice)
    {
        var document = new Document();
        document.Info.Title = invoice.DocumentType + " " + invoice.Number;
        InvoiceStyles.Apply(document);
        var section = document.AddSection();
        section.PageSetup = InvoicePage.Create(document.DefaultPageSetup);
        foreach (var element in InvoiceBody.Build(invoice))
        {
            section.Elements.Add(element);
        }

        foreach (var element in InvoiceFooter.Build(invoice))
        {
            section.Footers.Primary.Elements.Add(element);
        }

        return document;
    }

    private static byte[] Save(PdfDocument pdf, InvoiceDocument invoice)
    {
        var fixedTime = invoice.IssueDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        pdf.Info.CreationDate = fixedTime;
        pdf.Info.ModificationDate = fixedTime;
        var documentId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(invoice.Number)), 0, 16);
        pdf.Internals.FirstDocumentID = documentId;
        pdf.Internals.SecondDocumentID = documentId;
        using var stream = new MemoryStream();
        pdf.Save(stream, closeStream: false);
        return StablePdfIds.Apply(stream.ToArray(), invoice.Number);
    }
}
