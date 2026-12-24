using Billing.Rating;
using static Billing.Tests.Rating.RatingScenario;

namespace Billing.Tests.Rating;

public sealed class RatingGoldenExampleTests
{
    private static readonly DateOnly January1 = new(2027, 1, 1);

    [Fact]
    public void AC_R1_Rate_FullMonth_25Seats1500Units_6250()
    {
        var input = Professional(January1)
            .Invoiced(2027, 1)
            .Seats(25, Utc(2027, 1, 1))
            .Units(1500, Utc(2027, 2, 10), 2.00m)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(2000.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(1250.00m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(3000.00m, NetOf(period, Item));
        Assert.Equal(6250.00m, period.Net);
    }

    [Fact]
    public void AC_R2_Rate_FirstInvoiceWithSetup_21250_Vat19_25287_50()
    {
        var input = Professional(January1)
            .Price(ChargeCode.Setup, 15000m, January1)
            .Vat(Standard19)
            .Seats(25, Utc(2027, 1, 1))
            .Units(1500, Utc(2027, 1, 10), 2.00m)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(ChargeCode.Setup, period.Lines[0].Code);
        Assert.Equal(15000.00m, period.Lines[0].Net);
        Assert.Equal(21250.00m, period.Net);
        Assert.Equal(4037.50m, period.VatAmount);
        Assert.Equal(25287.50m, period.Gross);
    }

    [Fact]
    public void AC_R3_Rate_ActiveFrom16thFullMonth_3250()
    {
        var input = Professional(new DateOnly(2027, 1, 16))
            .Seats(25, Utc(2027, 1, 16))
            .Units(10, Utc(2027, 1, 20), 2.00m)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(2000.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(1250.00m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(20.00m, NetOf(period, Item));
        Assert.Equal(3270.00m, period.Net);
    }

    [Fact]
    public void AC_R4_Rate_ActiveFrom16thByDays_1677_42()
    {
        var activation = new DateOnly(2027, 1, 16);
        var input = Professional(activation)
            .Mode(PartMonthMode.ByDays, activation)
            .Seats(25, Utc(2027, 1, 16))
            .Units(10, Utc(2027, 1, 20), 2.00m)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(1032.26m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(645.16m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(20.00m, NetOf(period, Item));
        Assert.Equal(1697.42m, period.Net);
    }

    [Fact]
    public void AC_R5_Rate_UnitPriceChange12March_TwoLines_2775()
    {
        var input = ActivatedOn(January1)
            .Price(Item, 2.00m, January1)
            .Price(Item, 1.75m, new DateOnly(2027, 3, 12))
            .Invoiced(2027, 1)
            .Invoiced(2027, 2)
            .Units(600, Utc(2027, 3, 5), 2.00m)
            .Units(900, Utc(2027, 3, 20), 1.75m)
            .For(2027, 3);

        var period = Rate(input);

        var unitLines = period.Lines.Where(line => line.Code == Item).OrderByDescending(line => line.UnitAmount).ToList();
        Assert.Equal(2, unitLines.Count);
        Assert.Equal((600m, 2.00m, 1200.00m), (unitLines[0].Quantity, unitLines[0].UnitAmount, unitLines[0].Net));
        Assert.Equal((900m, 1.75m, 1575.00m), (unitLines[1].Quantity, unitLines[1].UnitAmount, unitLines[1].Net));
        Assert.Equal(2775.00m, period.Net);
    }

    [Fact]
    public void AC_R6_Rate_FeeChange12MarchFullMonth_2000()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 2000m, January1)
            .Price(ChargeCode.Fee, 1500m, new DateOnly(2027, 3, 12))
            .Invoiced(2027, 1)
            .Invoiced(2027, 2)
            .For(2027, 3);

        var period = Rate(input);

        Assert.Single(period.Lines, line => line.Code == ChargeCode.Fee);
        Assert.Equal(2000.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(2000.00m, period.Net);
    }

    [Fact]
    public void AC_R7_Rate_FeeChange12MarchByDays_1677_42()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 2000m, January1)
            .Price(ChargeCode.Fee, 1500m, new DateOnly(2027, 3, 12))
            .Mode(PartMonthMode.ByDays, January1)
            .Invoiced(2027, 1)
            .Invoiced(2027, 2)
            .For(2027, 3);

        var period = Rate(input);

        var feeNets = period.Lines.Where(line => line.Code == ChargeCode.Fee).OrderBy(line => line.From).Select(line => line.Net).ToList();
        Assert.Equal([709.68m, 967.74m], feeNets);
        Assert.Equal(1677.42m, period.Net);
    }

    [Fact]
    public void AC_R8_Rate_SeatClosed3Jan_FullMonth_50ThenNothing()
    {
        var scenario = Professional(January1)
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2027, 1, 1))
            .SeatChange("seat-1", SeatChangeKind.Close, Utc(2027, 1, 3));

        var january = Rate(scenario.For(2027, 1));
        var february = Rate(scenario.Invoiced(2027, 1).For(2027, 2));

        Assert.Equal(50.00m, NetOf(january, ChargeCode.Seat));
        Assert.DoesNotContain(february.Lines, line => line.Code == ChargeCode.Seat);
    }

    [Fact]
    public void AC_R12_Rate_EssentialTier_5Seats200Units_1800()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 900m, January1)
            .Price(ChargeCode.Seat, 60m, January1)
            .Price(Item, 3.00m, January1)
            .Invoiced(2027, 1)
            .Seats(5, Utc(2027, 1, 1))
            .Units(200, Utc(2027, 2, 3), 3.00m)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(900.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(300.00m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(600.00m, NetOf(period, Item));
        Assert.Equal(1800.00m, period.Net);
    }

    [Fact]
    public void AC_R13_Rate_EnterpriseTier_100Seats10000Units_24000_OneUnitLine()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 5000m, January1)
            .Price(ChargeCode.Seat, 40m, January1)
            .Price(Item, 1.50m, January1)
            .Invoiced(2027, 1)
            .Seats(100, Utc(2027, 1, 1))
            .Units(10000, Utc(2027, 2, 3), 1.50m)
            .For(2027, 2);

        var period = Rate(input);

        var unitLine = Assert.Single(period.Lines, line => line.Code == Item);
        Assert.Equal((10000m, 1.50m, 15000.00m), (unitLine.Quantity, unitLine.UnitAmount, unitLine.Net));
        Assert.Equal(5000.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(4000.00m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(24000.00m, period.Net);
    }
}
