using static Billing.Tests.Rating.RatingScenario;

namespace Billing.Tests.Rating;

public sealed class SecondProductRatingTests
{
    private static readonly DateOnly January1 = new(2027, 1, 1);
    private static readonly ChargeCode Parcel = ChargeCode.Unit("parcel");

    [Fact]
    public void AC_L16_Rate_SecondProduct_ParcelCo_4Depots1000Parcels_800()
    {
        var input = ActivatedOn(January1)
            .Price(ChargeCode.Fee, 300m, January1)
            .Price(ChargeCode.Seat, 25m, January1)
            .Price(Parcel, 0.40m, January1)
            .Invoiced(2027, 1)
            .Seats(4, Utc(2027, 1, 1))
            .Units(Parcel, 1000, Utc(2027, 2, 14), 0.40m)
            .For(2027, 2);

        var period = Rate(input);

        Assert.Equal(300.00m, NetOf(period, ChargeCode.Fee));
        Assert.Equal(100.00m, NetOf(period, ChargeCode.Seat));
        var parcelLine = Assert.Single(period.Lines, line => line.Code == Parcel);
        Assert.Equal(("unit:parcel", 1000m, 400.00m), (parcelLine.Code.Value, parcelLine.Quantity, parcelLine.Net));
        Assert.Equal(1000, parcelLine.LedgerRowIds.Count);
        Assert.Equal(800.00m, period.Net);
    }
}
