using System.Collections.Frozen;
using PdfSharp.Fonts;

namespace Billing.Documents;

/// <summary>Resolves the embedded DejaVu Sans invoice faces; other families go to the host's resolver when one is given.</summary>
public sealed class InvoiceFontResolver : IFontResolver
{
    /// <summary>The font family the invoice styles use.</summary>
    public const string FamilyName = "DejaVu Sans";

    private const string RegularFace = "DejaVuSans";
    private const string BoldFace = "DejaVuSans-Bold";

    private static readonly Lazy<FrozenDictionary<string, byte[]>> Fonts = new(LoadFonts);

    private readonly IFontResolver? _fallback;

    /// <summary>A resolver for the invoice fonts that hands every other family to <paramref name="fallback"/>.</summary>
    public InvoiceFontResolver(IFontResolver? fallback = null)
    {
        _fallback = fallback;
    }

    /// <inheritdoc/>
    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) =>
        _fallback is not null && !string.Equals(familyName, FamilyName, StringComparison.OrdinalIgnoreCase)
            ? _fallback.ResolveTypeface(familyName, bold, italic) ?? InvoiceFace(bold)
            : InvoiceFace(bold);

    /// <inheritdoc/>
    public byte[]? GetFont(string faceName) =>
        Fonts.Value.TryGetValue(faceName, out var font) ? font : _fallback?.GetFont(faceName);

    private static FontResolverInfo InvoiceFace(bool bold) => new(bold ? BoldFace : RegularFace);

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
