using Billing.Rating;
using static Billing.Tests.Rating.RatingScenario;

namespace Billing.Tests.Rating;

public sealed class RatingRuleTests
{
    private static readonly DateOnly January1 = new(2027, 1, 1);

    [Fact]
    public void AC_R9_Rate_SeatClosedAndReopenedTwice_OneSeat()
    {
        var input = Professional(January1)
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2027, 1, 1))
            .SeatChange("seat-1", SeatChangeKind.Close, Utc(2027, 1, 5))
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2027, 1, 10))
            .SeatChange("seat-1", SeatChangeKind.Close, Utc(2027, 1, 15))
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2027, 1, 20))
            .For(2027, 1);

        var period = Rate(input);

        var seatLine = Assert.Single(period.Lines, line => line.Code == ChargeCode.Seat);
        Assert.Equal((1m, 50.00m), (seatLine.Quantity, seatLine.Net));
    }

    [Fact]
    public void AC_R10_Rate_BackdatedActivation_CatchUpLinesAtFirstPrice()
    {
        var input = ActivatedOn(new DateOnly(2026, 11, 1))
            .Price(ChargeCode.Fee, 2000m, January1)
            .Price(ChargeCode.Seat, 50m, January1)
            .Price(ChargeCode.Fee, 2500m, new DateOnly(2027, 2, 1))
            .Invoiced(2027, 1)
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2026, 11, 1))
            .Units(1, Utc(2026, 12, 10), 2.00m)
            .For(2027, 2);

        var period = Rate(input);

        var byCodeAndMonth = period.Lines.Select(line => (line.Code.Value, line.From, line.Net)).ToList();
        Assert.Contains(("fee", new DateOnly(2026, 11, 1), 2000.00m), byCodeAndMonth);
        Assert.Contains(("fee", new DateOnly(2026, 12, 1), 2000.00m), byCodeAndMonth);
        Assert.Contains(("fee", new DateOnly(2027, 2, 1), 2500.00m), byCodeAndMonth);
        Assert.Contains(("seat", new DateOnly(2026, 11, 1), 50.00m), byCodeAndMonth);
        Assert.Contains(("seat", new DateOnly(2026, 12, 1), 50.00m), byCodeAndMonth);
        Assert.DoesNotContain(period.Lines, line => line.Code == Item);
        Assert.DoesNotContain(period.Lines, line => line.From.Year == 2027 && line.From.Month == 1);
    }

    [Fact]
    public void AC_R11_Rate_MonthOnHoldWholeMonth_FeeOnlyNoSeats()
    {
        var input = Professional(January1)
            .Invoiced(2027, 1)
            .Seats(10, Utc(2027, 1, 1))
            .Hold(Utc(2027, 2, 1), Utc(2027, 3, 1))
            .For(2027, 2);

        var period = Rate(input);

        Assert.All(period.Lines, line => Assert.Equal(ChargeCode.Fee, line.Code));
        Assert.Equal(2000.00m, period.Net);
    }

    [Fact]
    public void AC_R14_Vat_OnNetTotalOnce_LinesCarryNone()
    {
        var activation = new DateOnly(2027, 1, 16);
        var input = Professional(activation)
            .Mode(PartMonthMode.ByDays, activation)
            .Vat(Standard19)
            .Seats(25, Utc(2027, 1, 16))
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(1677.42m, period.Net);
        Assert.Equal(318.71m, period.VatAmount);
        Assert.Equal(1996.13m, period.Gross);
        var vatMembers = typeof(RatedLine).GetProperties().Where(property => property.Name.Contains("Vat", StringComparison.OrdinalIgnoreCase)).Select(property => property.Name).ToList();
        Assert.True(vatMembers.Count == 0, "A rated line must carry no VAT, found: " + string.Join(", ", vatMembers));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    [InlineData(99999)]
    public void AC_R15_Rate_SameRowsTwiceInAnyOrder_SameLinesAndCents(int seed)
    {
        var random = new Random(seed);
        var mode = random.Next(2) == 0 ? PartMonthMode.FullMonth : PartMonthMode.ByDays;
        var scenario = Professional(new DateOnly(2027, 1, random.Next(1, 28))).Mode(mode, January1).Seats(random.Next(1, 40), Utc(2027, 1, random.Next(1, 28)));
        for (var batch = 0; batch < 20; batch++)
        {
            scenario.Units(random.Next(1, 50), Utc(2027, 1, random.Next(1, 31), random.Next(24)), random.Next(2) == 0 ? 2.00m : 1.75m);
        }

        var input = scenario.For(2027, 1);
        var reordered = input with { UsageEvents = input.UsageEvents.Reverse().ToList(), SeatChanges = input.SeatChanges.Reverse().ToList() };

        Assert.Equal(Fingerprint(Rate(input)), Fingerprint(Rate(reordered)));
    }

    [Fact]
    public void AC_R16_Rate_InvoicedMonth_NotReRatedAfterPriceChange()
    {
        var input = Professional(January1)
            .Invoiced(2027, 1)
            .Price(ChargeCode.Fee, 1500m, new DateOnly(2027, 1, 20))
            .For(2027, 1);

        Assert.Throws<MonthAlreadyInvoicedException>(() => Rate(input));
    }

    [Fact]
    public void AC_R17_Rate_FeeAndSeatsFromActivation_EarlierUnitsOnFirstInvoice()
    {
        var activation = new DateOnly(2027, 2, 16);
        var input = Professional(activation)
            .Mode(PartMonthMode.ByDays, activation)
            .SeatChange("seat-1", SeatChangeKind.Open, Utc(2027, 2, 1))
            .Units(1, Utc(2027, 1, 20), 2.00m)
            .Units(1, Utc(2027, 2, 20), 2.00m)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(928.57m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(23.21m, NetOf(period, ChargeCode.Seat));
        Assert.Equal(2m, period.Lines.Where(line => line.Code == Item).Sum(line => line.Quantity));
    }

    [Fact]
    public void AC_R18_Rate_UnitAt235959Utc31Jan_InJanuaryNotFebruary()
    {
        var input = Professional(January1)
            .Units(1, Utc(2027, 1, 31, 23, 59, 59), 2.00m)
            .Units(1, Utc(2027, 2, 1), 2.00m)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(1m, period.Lines.Where(line => line.Code == Item).Sum(line => line.Quantity));
    }

    [Fact]
    public void AC_R19_Rate_LineRoundingHalfAwayFromZero_NetIsSumOfRoundedLines()
    {
        var input = ActivatedOn(January1)
            .Invoiced(2027, 1)
            .Units(1, Utc(2027, 2, 3), 0.125m)
            .Units(1, Utc(2027, 2, 4), 0.135m)
            .For(2027, 2);

        var period = Rate(input);

        var nets = period.Lines.OrderBy(line => line.UnitAmount).Select(line => line.Net).ToList();
        Assert.Equal([0.13m, 0.14m], nets);
        Assert.Equal(0.27m, period.Net);
    }

    [Theory]
    [InlineData(VatTreatmentKind.Standard, "0.19", null, "1187.50", "7437.50")]
    [InlineData(VatTreatmentKind.ReverseCharge, "0", "Reverse charge: the customer accounts for the VAT.", "0", "6250.00")]
    [InlineData(VatTreatmentKind.OutsideScope, "0", "Outside the scope of VAT.", "0", "6250.00")]
    public void AC_R20_Vat_ThreeTreatments_RateAndText(VatTreatmentKind kind, string rate, string? text, string expectedVat, string expectedGross)
    {
        var input = Professional(January1)
            .Invoiced(2027, 1)
            .Vat(new VatTreatment(kind, decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), text))
            .Seats(25, Utc(2027, 1, 1))
            .Units(1500, Utc(2027, 2, 10), 2.00m)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(6250.00m, period.Net);
        Assert.Equal(decimal.Parse(expectedVat, System.Globalization.CultureInfo.InvariantCulture), period.VatAmount);
        Assert.Equal(decimal.Parse(expectedGross, System.Globalization.CultureInfo.InvariantCulture), period.Gross);
        Assert.Equal(text, period.VatText);
    }

    [Fact]
    public void AC_R21_PriceSchedule_NonEurCurrency_Refused()
    {
        var act = () => new PriceSchedule { AccountId = AccountId, Code = ChargeCode.Fee, UnitAmount = 2000m, Currency = "USD", EffectiveFrom = January1, SetBy = Master };

        Assert.Throws<ArgumentException>(act);
    }

    [Fact]
    public void AC_R22_Setting_ChangedInsideInvoicedMonth_AppliesToNextMonthOnly()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 2000m, January1)
            .Price(ChargeCode.Fee, 1500m, new DateOnly(2027, 2, 12))
            .Mode(PartMonthMode.ByDays, new DateOnly(2027, 1, 15))
            .Invoiced(2027, 1)
            .For(2027, 2);

        var period = Rate(input);

        var feeNets = period.Lines.Where(line => line.Code == ChargeCode.Fee).OrderBy(line => line.From).Select(line => line.Net).ToList();
        Assert.Equal([785.71m, 910.71m], feeNets);
        Assert.DoesNotContain(period.Lines, line => line.From.Month == 1);
    }

    [Fact]
    public void AC_R22_Setting_EffectiveNextMonth_NotAppliedBefore()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 2000m, January1)
            .Price(ChargeCode.Fee, 1500m, new DateOnly(2027, 2, 12))
            .Mode(PartMonthMode.ByDays, new DateOnly(2027, 3, 1))
            .Invoiced(2027, 1)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(2000.00m, NetOf(period, ChargeCode.Fee));
    }

    [Fact]
    public void AC_L15_Rate_EventsBeforeLedgerStart_Ignored()
    {
        var input = Professional(January1)
            .Units(1, Utc(2026, 12, 31, 23, 59, 59), 2.00m)
            .Units(1, Utc(2027, 1, 5), 2.00m)
            .For(2027, 1);

        var period = Rate(input);

        var unitLine = Assert.Single(period.Lines, line => line.Code == Item);
        Assert.Equal((1m, 2.00m), (unitLine.Quantity, unitLine.Net));
    }

    private static string Fingerprint(RatedPeriod period) =>
        string.Join('|', period.Lines.Select(line => $"{line.Code}:{line.From}:{line.To}:{line.Quantity}:{line.UnitAmount}:{line.Net}:{string.Join(',', line.LedgerRowIds.Order())}"))
        + $"#{period.Net}:{period.VatAmount}:{period.Gross}";
}
