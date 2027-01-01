using System.Globalization;
using MigraDoc.DocumentObjectModel;
using PdfSharp.Drawing;

namespace Billing.Documents;

internal static class WideWords
{
    private const char Space = ' ';

    public static void AddBold(Paragraph paragraph, string text, double widthPoints)
    {
        using var measure = XGraphics.CreateMeasureContext(new XSize(widthPoints, widthPoints), XGraphicsUnit.Point, XPageDirection.Downwards);
        var font = new XFont(InvoiceFontResolver.FamilyName, InvoiceStyles.TextFontSize, XFontStyleEx.Bold);
        bool Fits(string part) => measure.MeasureString(part, font).Width <= widthPoints;

        var formatted = paragraph.AddFormattedText(TextFormat.Bold);
        var pending = string.Empty;
        foreach (var word in text.Split(Space).Select((value, index) => index == 0 ? value : Space + value))
        {
            var pieces = Fits(word.TrimStart(Space)) ? [word] : Pieces(word, Fits);
            foreach (var piece in pieces.SkipLast(1))
            {
                formatted.AddText(pending + piece);
                formatted.AddLineBreak();
                pending = string.Empty;
            }

            pending += pieces[^1];
        }

        formatted.AddText(pending);
    }

    private static List<string> Pieces(string word, Func<string, bool> fits)
    {
        var pieces = new List<string>();
        var current = string.Empty;
        var letters = StringInfo.GetTextElementEnumerator(word);
        while (letters.MoveNext())
        {
            var letter = letters.GetTextElement();
            if (current.Length > 0 && !fits((current + letter).TrimStart(Space)))
            {
                pieces.Add(current);
                current = string.Empty;
            }

            current += letter;
        }

        pieces.Add(current);
        return pieces;
    }
}
