using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;

namespace Billing.Documents;

internal static class InvoiceStyles
{
    public const string Muted = "Muted";
    public const string Label = "Label";
    public const string DocType = "DocType";
    public const string IssuerName = "IssuerName";
    public const double TextFontSize = 9.5;

    public static readonly Color Ink = new(0x1A, 0x22, 0x33);
    public static readonly Color MutedInk = new(0x5B, 0x64, 0x72);
    public static readonly Color Rule = new(0xD5, 0xD9, 0xE0);
    public static readonly Color Tint = new(0xF1, 0xF3, 0xF6);

    public static void Apply(Document document)
    {
        var normal = document.Styles[StyleNames.Normal] ?? throw new InvalidOperationException("MigraDoc document has no Normal style.");
        normal.Font.Name = InvoiceFontResolver.FamilyName;
        normal.Font.Size = TextFontSize;
        normal.Font.Color = Ink;
        normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
        normal.ParagraphFormat.LineSpacing = 1.2;

        document.Styles.AddStyle(Muted, StyleNames.Normal).Font.Color = MutedInk;
        var label = document.Styles.AddStyle(Label, StyleNames.Normal);
        label.Font.Size = 7.5;
        label.Font.Bold = true;
        label.Font.Color = MutedInk;
        var docType = document.Styles.AddStyle(DocType, StyleNames.Normal);
        docType.Font.Size = 19;
        docType.Font.Bold = true;
        var issuer = document.Styles.AddStyle(IssuerName, StyleNames.Normal);
        issuer.Font.Size = 15;
        issuer.Font.Bold = true;
    }

    public static Paragraph AddLabel(Cell cell, string text)
    {
        var label = cell.AddParagraph(text.ToUpperInvariant());
        label.Style = Label;
        return label;
    }

    public static void AddBold(Cell cell, string text) => cell.AddParagraph().AddFormattedText(text, TextFormat.Bold);

    public static void AddMuted(Cell cell, string text) => cell.AddParagraph(text).Style = Muted;
}
