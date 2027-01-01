namespace Billing.Tests;

public sealed class ChargeCodeTests
{
    [Fact]
    public void Parse_WithStoredUnitCode_ReturnsEqualPerUnitCode()
    {
        var parsed = ChargeCode.Parse("unit:parcel");

        Assert.Equal(ChargeCode.Unit("parcel"), parsed);
        Assert.Equal(ChargeKind.PerUnit, parsed.Kind);
    }

    [Theory]
    [InlineData("once:12", ChargeKind.OneOff)]
    [InlineData("monthly:12", ChargeKind.PerPeriod)]
    public void Parse_WithStoredExtraChargeCode_ReturnsItsKindAndId(string stored, ChargeKind kind)
    {
        var parsed = ChargeCode.Parse(stored);

        Assert.Equal((stored, kind, 12L), (parsed.Value, parsed.Kind, parsed.ExtraChargeId));
    }

    [Theory]
    [InlineData("once:")]
    [InlineData("monthly:x")]
    [InlineData("monthly:-1")]
    public void Parse_WithExtraChargeCodeWithoutId_ThrowsFormatException(string stored)
    {
        var parse = () => ChargeCode.Parse(stored);

        Assert.Throws<FormatException>(parse);
    }

    [Fact]
    public void Parse_WithUnknownCode_ThrowsFormatException()
    {
        var parse = () => ChargeCode.Parse("depot");

        Assert.Throws<FormatException>(parse);
    }
}
