namespace Billing.Tests.CreditNotes;

public sealed class CreditNoteMathTests
{
    [Fact]
    public void AC_I15_CreditNote_10LeadsAt2_Vat19_Minus23_80()
    {
        var lines = new[] { new CreditQuantity(Quantity: 10m, UnitAmount: 2.00m) };
        var vat = new VatTreatment(VatTreatmentKind.Standard, 0.19m, null);

        var totals = CreditNoteMath.Totals(lines, vat);

        Assert.Equal(-20.00m, totals.Net);
        Assert.Equal(-3.80m, totals.VatAmount);
        Assert.Equal(-23.80m, totals.Gross);
    }

    [Fact]
    public void AC_I15_CreditNote_ReverseCharge_NoVat()
    {
        var lines = new[] { new CreditQuantity(Quantity: 10m, UnitAmount: 2.00m) };
        var vat = new VatTreatment(VatTreatmentKind.ReverseCharge, 0m, "reverse charge");

        var totals = CreditNoteMath.Totals(lines, vat);

        Assert.Equal(-20.00m, totals.Net);
        Assert.Equal(0m, totals.VatAmount);
        Assert.Equal(-20.00m, totals.Gross);
    }

    [Fact]
    public void AC_I15_CreditNote_LinesRoundedThenVatOnceOnTotal()
    {
        var lines = new[] { new CreditQuantity(Quantity: 1m, UnitAmount: 0.125m), new CreditQuantity(Quantity: 1m, UnitAmount: 0.125m) };
        var vat = new VatTreatment(VatTreatmentKind.Standard, 0.19m, null);

        var totals = CreditNoteMath.Totals(lines, vat);

        Assert.Equal(-0.26m, totals.Net);
        Assert.Equal(-0.05m, totals.VatAmount);
        Assert.Equal(-0.31m, totals.Gross);
    }
}
