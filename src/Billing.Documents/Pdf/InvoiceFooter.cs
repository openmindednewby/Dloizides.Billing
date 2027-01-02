using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace Billing.Documents;

internal static class InvoiceFooter
{
    private const double SlipGapMm = 4;
    private const double BoxPaddingMm = 3;
    private const double FootRowMm = 3;
    private const double ContactMm = 120;
    private const double RuleWidth = 0.75;

    public static IReadOnlyList<DocumentObject> Build(InvoiceDocument invoice) => [Slip(invoice), InvoicePage.Spacer(SlipGapMm), Foot(invoice.Contact)];

    private static Table Slip(InvoiceDocument invoice)
    {
        var table = InvoicePage.NewTable(InvoicePage.ContentWidthMm - InvoicePage.TotalsMm, InvoicePage.TotalsMm);
        var row = table.AddRow();
        row.Borders.Top.Width = RuleWidth;
        row.Borders.Top.Color = InvoiceStyles.Rule;
        row.Borders.Top.Style = BorderStyle.Dot;
        row.TopPadding = Unit.FromMillimeter(SlipGapMm);
        var slip = row.Cells[0];
        InvoiceStyles.AddLabel(slip, "Payment slip");
        InvoiceStyles.AddBold(slip, invoice.Customer.Name);
        InvoiceStyles.AddMuted(slip, "Invoice " + invoice.Number);
        slip.Add(InvoicePage.Spacer(2));
        InvoicePage.AddPair(slip, "Due date", InvoiceText.Date(invoice.DueDate));
        InvoicePage.AddPair(slip, "Amount", InvoiceText.Money(invoice.Total, invoice.Currency));
        var bank = row.Cells[1];
        bank.Shading.Color = InvoiceStyles.Tint;
        bank.Format.LeftIndent = Unit.FromMillimeter(BoxPaddingMm);
        bank.Format.RightIndent = Unit.FromMillimeter(BoxPaddingMm);
        AddBankValue(bank, "Pay to IBAN", invoice.Bank.Iban);
        AddBankValue(bank, "BIC", invoice.Bank.Bic);
        AddBankValue(bank, "Payment reference", invoice.PaymentReference);
        return table;
    }

    private static void AddBankValue(Cell cell, string label, string value)
    {
        InvoiceStyles.AddLabel(cell, label).Format.LeftIndent = Unit.FromMillimeter(BoxPaddingMm);
        InvoiceStyles.AddBold(cell, value);
        cell.Add(InvoicePage.Spacer(1.5));
    }

    private static Table Foot(string contact)
    {
        var table = InvoicePage.NewTable(ContactMm, InvoicePage.ContentWidthMm - ContactMm);
        var row = table.AddRow();
        row.Borders.Top.Width = RuleWidth;
        row.Borders.Top.Color = InvoiceStyles.Rule;
        row.TopPadding = Unit.FromMillimeter(FootRowMm / 2);
        row.Format.Font.Size = 8;
        InvoiceStyles.AddMuted(row.Cells[0], contact);
        var page = row.Cells[1].AddParagraph("Dates in UTC. Page ");
        page.Style = InvoiceStyles.Muted;
        page.Format.Alignment = ParagraphAlignment.Right;
        page.AddPageField();
        page.AddText(" of ");
        page.AddNumPagesField();
        return table;
    }
}
