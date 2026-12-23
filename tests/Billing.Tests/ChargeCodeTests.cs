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

    [Fact]
    public void Parse_WithUnknownCode_ThrowsFormatException()
    {
        var parse = () => ChargeCode.Parse("depot");

        Assert.Throws<FormatException>(parse);
    }
}
