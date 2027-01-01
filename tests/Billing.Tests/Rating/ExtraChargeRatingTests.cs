using Billing.Rating;
using static Billing.Tests.Rating.RatingScenario;

namespace Billing.Tests.Rating;

public sealed class ExtraChargeRatingTests
{
    private const string ReverseChargeText = "Reverse charge: the customer accounts for the VAT.";

    private static readonly DateOnly January1 = new(2027, 1, 1);
    private static readonly DateOnly January17 = new(2027, 1, 17);
    private static readonly BillingMonth January = new(2027, 1);
    private static readonly BillingMonth February = new(2027, 2);
    private static readonly BillingMonth March = new(2027, 3);

    [Fact]
    public void Once_InItsMonth_IsChargedOnce()
    {
        var january = Fee(January1).Once(7, "Custom report", 300m, January).For(2027, 1);
        var february = Fee(January1).Once(7, "Custom report", 300m, January).Invoiced(2027, 1).For(2027, 2);

        var first = Rate(january);
        var next = Rate(february);

        var line = Assert.Single(first.Lines, line => line.Code == ChargeCode.Once(7));
        Assert.Equal(("Custom report", 1m, 300.00m), (line.Name, line.Quantity, line.Net));
        Assert.Equal((2300.00m, 437.00m, 2737.00m), (first.Net, first.VatAmount, first.Gross));
        Assert.Equal(2000.00m, next.Net);
    }

    [Fact]
    public void Monthly_FromFirstToLast_IsChargedEachMonth()
    {
        var scenario = Fee(January1).Monthly(8, "Support", 50m, February, lastMonth: March);

        var charged = new[]
        {
            NetOf(Rate(scenario.For(2027, 1)), ChargeCode.Monthly(8)),
            NetOf(Rate(scenario.Invoiced(2027, 1).For(2027, 2)), ChargeCode.Monthly(8)),
            NetOf(Rate(scenario.Invoiced(2027, 2).For(2027, 3)), ChargeCode.Monthly(8)),
            NetOf(Rate(scenario.Invoiced(2027, 3).For(2027, 4)), ChargeCode.Monthly(8)),
        };

        Assert.Equal([0m, 50m, 50m, 0m], charged);
    }

    [Fact]
    public void PastOpenMonth_IsChargedUnderItsMonth()
    {
        var input = Fee(January1).Invoiced(2027, 1).Once(7, "Custom report", 300m, February).Monthly(8, "Support", 50m, February).For(2027, 3);

        var period = Rate(input);

        var extras = period.Lines.Where(line => line.Code.ExtraChargeId is not null).Select(line => (line.Code, line.From, line.To, line.Net));
        Assert.Equal(
            [
                (ChargeCode.Once(7), February.Start, February.LastDay, 300m),
                (ChargeCode.Monthly(8), February.Start, February.LastDay, 50m),
                (ChargeCode.Monthly(8), March.Start, March.LastDay, 50m),
            ],
            extras);
    }

    [Fact]
    public void ActivationMonth_ByDays_SplitsMonthlyOnly()
    {
        var scenario = Fee(January17).Mode(PartMonthMode.ByDays, January1).Monthly(8, "Support", 31m, January).Once(7, "Custom report", 31m, January);

        var january = Rate(scenario.For(2027, 1));
        var february = Rate(scenario.Invoiced(2027, 1).For(2027, 2));

        var monthly = Assert.Single(january.Lines, line => line.Code == ChargeCode.Monthly(8));
        Assert.Equal((15m, 31m, 15.00m, January17), (monthly.Quantity, monthly.UnitAmount, monthly.Net, monthly.From));
        Assert.Equal(31.00m, NetOf(january, ChargeCode.Once(7)));
        var whole = Assert.Single(february.Lines, line => line.Code == ChargeCode.Monthly(8));
        Assert.Equal((1m, 31.00m), (whole.Quantity, whole.Net));
    }

    [Fact]
    public void ActivationMonth_FullMonth_ChargesWhole()
    {
        var input = Fee(January17).Mode(PartMonthMode.FullMonth, January1).Monthly(8, "Support", 31m, January).Once(7, "Custom report", 31m, January).For(2027, 1);

        var period = Rate(input);

        Assert.Equal(31.00m, NetOf(period, ChargeCode.Monthly(8)));
        Assert.Equal(31.00m, NetOf(period, ChargeCode.Once(7)));
    }

    [Fact]
    public void Once_BeforeMovedActivation_IsChargedInActivationMonth()
    {
        var movedActivation = new DateOnly(2027, 3, 10);
        var scenario = Fee(movedActivation).Once(7, "Custom report", 300m, January);

        var february = Rate(scenario.For(2027, 2));
        var march = Rate(scenario.For(2027, 3));

        Assert.DoesNotContain(february.Lines, line => line.Code == ChargeCode.Once(7));
        var line = Assert.Single(march.Lines, line => line.Code == ChargeCode.Once(7));
        Assert.Equal((300.00m, movedActivation), (line.Net, line.From));
    }

    [Fact]
    public void SeveralCharges_KeepTheirOrder()
    {
        var input = Professional(January1)
            .Price(ChargeCode.Setup, 500m, January1)
            .Seats(2, Utc(2027, 1, 1))
            .Units(3, Utc(2027, 1, 5), 2.00m)
            .Once(11, "Training", 20m, January)
            .Monthly(9, "Support", 50m, January)
            .Once(10, "Custom report", 300m, January)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal(["setup", "fee", "unit:item", "seat", "monthly:9", "once:10", "once:11"], period.Lines.Select(line => line.Code.Value));
    }

    [Fact]
    public void Charges_RoundPerLine_VatOnTheTotal()
    {
        var input = ActivatedOn(January17)
            .Mode(PartMonthMode.ByDays, January1)
            .Monthly(1, "First", 0.07m, January)
            .Monthly(2, "Second", 0.07m, January)
            .Once(3, "Third", 0.07m, January)
            .For(2027, 1);

        var period = Rate(input);

        Assert.Equal([0.03m, 0.03m, 0.07m], period.Lines.Select(line => line.Net));
        Assert.Equal((0.13m, 0.02m, 0.15m), (period.Net, period.VatAmount, period.Gross));
    }

    [Theory]
    [InlineData(VatTreatmentKind.Standard, "0.19", null, "57.00")]
    [InlineData(VatTreatmentKind.ReverseCharge, "0", ReverseChargeText, "0")]
    [InlineData(VatTreatmentKind.OutsideScope, "0", "Outside the scope of VAT.", "0")]
    public void Charges_FollowEachVatKind(VatTreatmentKind kind, string rate, string? text, string expectedVat)
    {
        var treatment = new VatTreatment(kind, decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), text);
        var input = ActivatedOn(January1).Vat(treatment).Once(7, "Custom report", 300m, January).For(2027, 1);

        var period = Rate(input);

        Assert.Equal(300.00m, period.Net);
        Assert.Equal(decimal.Parse(expectedVat, System.Globalization.CultureInfo.InvariantCulture), period.VatAmount);
        Assert.Equal(text, period.VatText);
    }

    [Fact]
    public void Rate_WithRemovedCharge_LeavesItOut()
    {
        var input = Fee(January1).Monthly(8, "Support", 50m, January, removedAtUtc: Utc(2027, 1, 5)).For(2027, 1);

        var period = Rate(input);

        Assert.Equal(ChargeCode.Fee, Assert.Single(period.Lines).Code);
    }

    [Fact]
    public void Rate_WithChargeOfAnotherAccount_LeavesItOut()
    {
        var input = Fee(January1).Once(7, "Custom report", 300m, January).For(2027, 1);
        var otherAccount = Guid.Parse("11111111-2222-4333-8444-555555555555");

        var period = Rate(input with { AccountId = otherAccount });

        Assert.DoesNotContain(period.Lines, line => line.Code == ChargeCode.Once(7));
    }

    private static RatingScenario Fee(DateOnly activation) => ActivatedOn(activation).Price(ChargeCode.Fee, 2000m, activation);
}
