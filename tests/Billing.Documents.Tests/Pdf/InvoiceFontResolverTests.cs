using PdfSharp.Fonts;

namespace Billing.Documents.Tests.Pdf;

public sealed class InvoiceFontResolverTests
{
    [Fact]
    public void ResolveTypeface_WithHostFallbackAndOtherFamily_UsesHostResolver()
    {
        var resolver = new InvoiceFontResolver(new HostFonts());

        var face = resolver.ResolveTypeface("Host Serif", bold: false, italic: false);

        Assert.Equal(HostFonts.Face, face?.FaceName);
    }

    [Fact]
    public void ResolveTypeface_WithHostFallbackAndInvoiceFamily_UsesInvoiceFont()
    {
        var resolver = new InvoiceFontResolver(new HostFonts());

        var face = resolver.ResolveTypeface(InvoiceFontResolver.FamilyName, bold: true, italic: false);

        Assert.Equal("DejaVuSans-Bold", face?.FaceName);
    }

    private sealed class HostFonts : IFontResolver
    {
        public const string Face = "host-serif";

        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) => new(Face);

        public byte[]? GetFont(string faceName) => [];
    }
}
