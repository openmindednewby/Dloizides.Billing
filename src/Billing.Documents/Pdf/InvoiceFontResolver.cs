using System.Collections.Frozen;
using PdfSharpCore.Fonts;

namespace Billing.Documents;

internal sealed class InvoiceFontResolver : IFontResolver
{
    public const string FamilyName = "DejaVu Sans";

    private const string RegularFace = "DejaVuSans";
    private const string BoldFace = "DejaVuSans-Bold";

    private static readonly Lazy<FrozenDictionary<string, byte[]>> Fonts = new(LoadFonts);

    public string DefaultFontName => FamilyName;

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(isBold ? BoldFace : RegularFace);

    public byte[] GetFont(string faceName) => Fonts.Value[faceName];

    private static FrozenDictionary<string, byte[]> LoadFonts() =>
        new[] { RegularFace, BoldFace }.ToFrozenDictionary(face => face, LoadFont, StringComparer.Ordinal);

    private static byte[] LoadFont(string face)
    {
        using var stream = typeof(InvoiceFontResolver).Assembly.GetManifestResourceStream(face + ".ttf")
            ?? throw new InvalidOperationException($"Embedded font {face}.ttf is missing from Billing.Documents.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
