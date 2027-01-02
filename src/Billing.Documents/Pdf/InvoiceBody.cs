using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace Billing.Documents;

internal static class InvoiceBody
{
    private const double SmallGapMm = 3;
    private const double GapMm = 6;
    private const double HeaderRuleWidth = 1.5;
    private const double RuleWidth = 0.75;
    private const double DescriptionMm = 96;
    private const double CellPaddingMm = 4;
    private const double QuantityMm = 20;
    private const double UnitPriceMm = 30;
    private const double AmountMm = 32;
    private const double TotalFontSize = 12;
    private const double AmountReachMm = 25;

    public static IReadOnlyList<DocumentObject> Build(InvoiceDocument invoice) =>
    [
        Header(invoice), InvoicePage.Spacer(GapMm), BillTo(invoice.Customer), InvoicePage.Spacer(GapMm),
        Lines(invoice), InvoicePage.Spacer(SmallGapMm), Totals(invoice), CurrencyNote(invoice.Currency),
        InvoicePage.Spacer(SmallGapMm), RecordsNote(invoice.RecordsNote),
    ];

    private static Table Header(InvoiceDocument invoice)
    {
        var table = InvoicePage.NewTable(InvoicePage.ContentWidthMm - InvoicePage.RightColumnMm, InvoicePage.RightColumnMm);
        var row = table.AddRow();
        var issuer = row.Cells[0];
        issuer.AddParagraph(invoice.Issuer.Name).Style = InvoiceStyles.IssuerName;
        AddPartyDetails(issuer, invoice.Issuer);
        var meta = row.Cells[1];
        meta.AddParagraph(invoice.DocumentType).Style = InvoiceStyles.DocType;
        InvoicePage.AddPair(meta, "Invoice no.", invoice.Number);
        InvoicePage.AddPair(meta, "Issue date", InvoiceText.Date(invoice.IssueDate));
        InvoicePage.AddPair(meta, "Supply period", InvoiceText.Period(invoice.PeriodFrom, invoice.PeriodTo));
        InvoicePage.AddPair(meta, "Plan", invoice.PlanName);
        return table;
    }

    private static Table BillTo(InvoiceParty customer)
    {
        var table = InvoicePage.NewTable(InvoicePage.ContentWidthMm);
        var row = table.AddRow();
        row.Borders.Top.Width = RuleWidth;
        row.Borders.Top.Color = InvoiceStyles.Rule;
        row.TopPadding = Unit.FromMillimeter(GapMm);
        var cell = row.Cells[0];
        InvoiceStyles.AddLabel(cell, "Bill to");
        InvoiceStyles.AddBold(cell, customer.Name);
        AddPartyDetails(cell, customer);
        return table;
    }

    private static void AddPartyDetails(Cell cell, InvoiceParty party)
    {
        InvoiceStyles.AddMuted(cell, party.Address);
        if (party.VatNumber is not null)
        {
            InvoiceStyles.AddMuted(cell, "VAT " + party.VatNumber);
        }

        if (party.RegistrationNumber is not null)
        {
            InvoiceStyles.AddMuted(cell, "Company reg. " + party.RegistrationNumber);
        }
    }

    private static Table Lines(InvoiceDocument invoice)
    {
        var table = InvoicePage.NewTable(DescriptionMm, QuantityMm, UnitPriceMm, AmountMm);
        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Borders.Bottom.Width = HeaderRuleWidth;
        header.Borders.Bottom.Color = InvoiceStyles.Ink;
        header.BottomPadding = Unit.FromMillimeter(2);
        string[] titles = ["Item", "Qty", "Unit price", "Amount"];
        for (var column = 0; column < titles.Length; column++)
        {
            var title = InvoiceStyles.AddLabel(header.Cells[column], titles[column]);
            title.Format.Alignment = column == 0 ? ParagraphAlignment.Left : ParagraphAlignment.Right;
        }

        foreach (var line in invoice.Lines)
        {
            AddLine(table, line, invoice.Currency);
        }

        return table;
    }

    private static void AddLine(Table table, InvoiceDocumentLine line, string currency)
    {
        var row = table.AddRow();
        row.TopPadding = Unit.FromMillimeter(2);
        row.BottomPadding = Unit.FromMillimeter(2);
        row.Borders.Bottom.Width = RuleWidth;
        row.Borders.Bottom.Color = InvoiceStyles.Rule;
        WideWords.AddBold(row.Cells[0].AddParagraph(), line.Description, Unit.FromMillimeter(DescriptionMm - CellPaddingMm).Point);
        string[] numbers = [InvoiceText.Quantity(line.Quantity), InvoiceText.Money(line.UnitAmount, currency), InvoiceText.Money(line.Amount, currency)];
        for (var index = 0; index < numbers.Length; index++)
        {
            var cell = row.Cells[index + 1];
            cell.Format.Alignment = ParagraphAlignment.Right;
            cell.AddParagraph(numbers[index]);
        }
    }

    private static Table Totals(InvoiceDocument invoice)
    {
        var table = InvoicePage.NewTable(InvoicePage.TotalsMm - AmountMm, AmountMm);
        table.Rows.LeftIndent = Unit.FromMillimeter(InvoicePage.ContentWidthMm - InvoicePage.TotalsMm - InvoicePage.CellSideMm);
        AddTotal(table, "Subtotal", InvoiceText.Money(invoice.Subtotal, invoice.Currency));
        AddTotal(table, InvoiceText.VatLabel(invoice), InvoiceText.Money(invoice.VatAmount, invoice.Currency));
        var total = AddTotal(table, "Total due", InvoiceText.Money(invoice.Total, invoice.Currency));
        total.Shading.Color = InvoiceStyles.Tint;
        total.Format.Font.Bold = true;
        total.Format.Font.Size = TotalFontSize;
        total.Borders.Top.Width = HeaderRuleWidth;
        total.Borders.Top.Color = InvoiceStyles.Ink;
        return table;
    }

    private static Row AddTotal(Table table, string label, string amount)
    {
        var row = table.AddRow();
        row.TopPadding = Unit.FromMillimeter(1.5);
        row.BottomPadding = Unit.FromMillimeter(1.5);
        row.Cells[0].AddParagraph(label);
        row.Cells[1].Format.Alignment = ParagraphAlignment.Right;
        row.Cells[1].Format.LeftIndent = -Unit.FromMillimeter(AmountReachMm);
        row.Cells[1].AddParagraph(amount);
        return row;
    }

    private static Paragraph CurrencyNote(string currency)
    {
        var note = new Paragraph { Style = InvoiceStyles.Muted };
        note.Format.Alignment = ParagraphAlignment.Right;
        note.Format.RightIndent = Unit.FromMillimeter(2 * InvoicePage.CellSideMm);
        note.Format.SpaceBefore = Unit.FromMillimeter(1);
        note.AddText(InvoiceText.CurrencyNote(currency));
        return note;
    }

    private static Paragraph RecordsNote(string text)
    {
        var note = new Paragraph { Style = InvoiceStyles.Muted };
        note.AddText(text);
        return note;
    }
}
