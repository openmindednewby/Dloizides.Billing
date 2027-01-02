using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace Billing.Documents;

internal static class InvoicePage
{
    public const double ContentWidthMm = 178;
    public const double RightColumnMm = 72;
    public const double TotalsMm = 87;
    public const double ValueTabMm = 28;
    public const double CellSideMm = 1.2;

    private const double SideMarginMm = 16;
    private const double TopMarginMm = 15;
    private const double BottomMarginMm = 72;
    private const double FooterDistanceMm = 8;

    public static PageSetup Create(PageSetup defaults)
    {
        var setup = defaults.Clone();
        PageSetup.GetPageSize(PageFormat.A4, out var width, out var height);
        setup.PageWidth = width;
        setup.PageHeight = height;
        setup.LeftMargin = Unit.FromMillimeter(SideMarginMm);
        setup.RightMargin = Unit.FromMillimeter(SideMarginMm);
        setup.TopMargin = Unit.FromMillimeter(TopMarginMm);
        setup.BottomMargin = Unit.FromMillimeter(BottomMarginMm);
        setup.FooterDistance = Unit.FromMillimeter(FooterDistanceMm);
        return setup;
    }

    public static Table NewTable(params double[] columnWidthsMm)
    {
        var table = new Table();
        table.Borders.Width = 0;
        foreach (var width in columnWidthsMm)
        {
            table.AddColumn(Unit.FromMillimeter(width));
        }

        return table;
    }

    public static Paragraph Spacer(double heightMm)
    {
        var spacer = new Paragraph();
        spacer.Format.LineSpacingRule = LineSpacingRule.Exactly;
        spacer.Format.LineSpacing = Unit.FromMillimeter(heightMm);
        return spacer;
    }

    public static void AddPair(Cell cell, string label, string value)
    {
        var pair = cell.AddParagraph();
        pair.Format.AddTabStop(Unit.FromMillimeter(ValueTabMm));
        pair.AddFormattedText(label, InvoiceStyles.Muted);
        pair.AddTab();
        pair.AddFormattedText(value, TextFormat.Bold);
    }
}
