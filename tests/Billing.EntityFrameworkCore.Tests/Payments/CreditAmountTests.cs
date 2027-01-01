using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class CreditAmountTests : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly CreditDay = new(2027, 2, 10);

    private readonly PostgresFixture _postgres;

    public CreditAmountTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task IssueAsync_WithAmountOfAThird_CreditsItToTheCentUntilNothingIsLeft()
    {
        var line = await ReportLineAsync(300m, new VatTreatment(VatTreatmentKind.Standard, Rate: 0.19m, Text: null));
        var notes = new List<CreditNote?>();
        var left = new List<decimal>();
        for (var third = 0; third < 3; third++)
        {
            notes.Add((await CreditAsync(CreditLineRequest.OfAmount(line.Id, 100.00m), line.InvoiceId)).Note);
            left.Add((await CreditOfAsync(line)).Left);
        }

        var beyond = await CreditAsync(CreditLineRequest.OfAmount(line.Id, 0.01m), line.InvoiceId);

        Assert.All(notes, note => Assert.Equal((-100.00m, -19.00m, -119.00m), (note?.Net, note?.VatAmount, note?.Gross)));
        Assert.Equal([200.00m, 100.00m, 0.00m], left);
        Assert.Equal(1m, notes.Sum(note => note?.Lines.Single().Quantity));
        Assert.Equal(CreditNoteOutcome.ExceedsInvoiced, beyond.Outcome);
    }

    [Theory]
    [InlineData("100.00", "-200.00")]
    [InlineData("299.99", "-0.01")]
    public async Task IssueAsync_WithWholeCreditAfterAnAmount_TakesExactlyTheRest(string first, string expectedRest)
    {
        var line = await ReportLineAsync(300m);
        await CreditAsync(CreditLineRequest.OfAmount(line.Id, Parse(first)), line.InvoiceId);

        var rest = await MoneySeed.CreditAsync(_postgres, new CreditNoteRequest(line.InvoiceId, "the rest", Lines: null), CreditDay);

        Assert.Equal(Parse(expectedRest), rest.Note?.Lines.Single(credited => credited.InvoiceLineId == line.Id).Net);
        await using var context = _postgres.CreateContext();
        var balance = await new InvoiceBalanceReader(context).GetAsync(line.InvoiceId, CancellationToken.None);
        Assert.Equal(0m, balance?.Open);
    }

    [Theory]
    [InlineData("0", "0", CreditNoteOutcome.InvalidAmount)]
    [InlineData("-1", "0", CreditNoteOutcome.InvalidAmount)]
    [InlineData("0.001", "0", CreditNoteOutcome.InvalidAmount)]
    [InlineData("300.01", "0", CreditNoteOutcome.ExceedsInvoiced)]
    [InlineData("100", "1", CreditNoteOutcome.InvalidQuantity)]
    public async Task IssueAsync_WithAmountThatCannotBeCredited_IsRefused(string amount, string quantity, CreditNoteOutcome expected)
    {
        var line = await ReportLineAsync(300m);
        var request = new CreditLineRequest(line.Id, Parse(quantity)) { Amount = Parse(amount) };

        var result = await CreditAsync(request, line.InvoiceId);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(new InvoiceLineCredit(line.Id, Credited: 0m, Left: 300m), await CreditOfAsync(line));
    }

    [Fact]
    public async Task IssueAsync_WithAmountAfterQuantity_CountsWhatIsLeftInMoney()
    {
        var line = await UnitsLineAsync(units: 10, unitPrice: 2.00m);
        await CreditAsync(new CreditLineRequest(line.Id, Quantity: 4m), line.InvoiceId);

        var beyond = await CreditAsync(CreditLineRequest.OfAmount(line.Id, 12.01m), line.InvoiceId);
        var part = await CreditAsync(CreditLineRequest.OfAmount(line.Id, 5.01m), line.InvoiceId);

        Assert.Equal(CreditNoteOutcome.ExceedsInvoiced, beyond.Outcome);
        Assert.Equal(-5.01m, part.Note?.Net);
        Assert.Equal(new InvoiceLineCredit(line.Id, Credited: 13.01m, Left: 6.99m), await CreditOfAsync(line));
    }

    [Fact]
    public async Task IssueAsync_WithQuantityAfterAmount_CreditsExactlyTheRest()
    {
        var line = await UnitsLineAsync(units: 10, unitPrice: 2.00m);
        await CreditAsync(CreditLineRequest.OfAmount(line.Id, 5.00m), line.InvoiceId);

        var rest = await CreditAsync(new CreditLineRequest(line.Id, Quantity: 7.5m), line.InvoiceId);

        Assert.Equal(-15.00m, rest.Note?.Net);
        Assert.Equal(new InvoiceLineCredit(line.Id, Credited: 20.00m, Left: 0.00m), await CreditOfAsync(line));
    }

    [Fact]
    public async Task IssueAsync_WhenTwoPeopleCreditAtOnce_NeverCreditsMoreThanInvoiced()
    {
        var line = await ReportLineAsync(300m);
        var request = CreditLineRequest.OfAmount(line.Id, 200.00m);

        var results = await Task.WhenAll(CreditAsync(request, line.InvoiceId), CreditAsync(request, line.InvoiceId));

        Assert.Equal([CreditNoteOutcome.Issued, CreditNoteOutcome.ExceedsInvoiced], results.Select(result => result.Outcome).Order());
        Assert.Equal(new InvoiceLineCredit(line.Id, Credited: 200.00m, Left: 100.00m), await CreditOfAsync(line));
    }

    [Fact]
    public async Task StoredLines_WithExtraCharges_KeepNameAndKindEmptyForTheOthers()
    {
        var accountId = await AccountAsync(_postgres);
        await AddedAsync(_postgres, Once(accountId, "Custom report", 300m, January));
        await AddedAsync(_postgres, Monthly(accountId, "Support", 50m, January));
        var invoice = await InvoiceAsync(_postgres, accountId, January);
        await MoneySeed.CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "agreed", Lines: null), CreditDay);
        await using var context = _postgres.CreateContext();

        var draft = await context.InvoiceDrafts.AsNoTracking().SingleAsync(row => row.AccountId == accountId);
        var invoiceLines = await context.InvoiceLines.AsNoTracking().Where(row => row.InvoiceId == invoice.Id).OrderBy(row => row.Position).ToListAsync();
        var note = await context.CreditNotes.AsNoTracking().Include(row => row.Lines.OrderBy(line => line.Position)).SingleAsync(row => row.InvoiceId == invoice.Id);

        (string? Name, ChargeKind? Kind)[] expected = [(null, null), (null, null), ("Custom report", ChargeKind.OneOff), ("Support", ChargeKind.PerPeriod)];
        Assert.Equal(expected, draft.Lines.Select(line => (line.Name, line.Code.ExtraChargeKind)));
        Assert.Equal(expected, invoiceLines.Select(line => (line.Name, line.Code.ExtraChargeKind)));
        Assert.Equal(expected, note.Lines.Select(line => (line.Name, line.Code.ExtraChargeKind)));
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private async Task<InvoiceLine> ReportLineAsync(decimal amount, VatTreatment? vat = null)
    {
        var accountId = await AccountAsync(_postgres, vat: vat);
        await AddedAsync(_postgres, Once(accountId, "Custom report", amount, January));
        var invoice = await InvoiceAsync(_postgres, accountId, January);
        return invoice.Lines.Single(line => line.Code.ExtraChargeId is not null);
    }

    private async Task<InvoiceLine> UnitsLineAsync(int units, decimal unitPrice)
    {
        var accountId = await AccountAsync(_postgres);
        await using (var context = _postgres.CreateContext())
        {
            context.UsageEvents.AddRange(Enumerable.Range(0, units).Select(unit => new UsageEvent
            {
                AccountId = accountId,
                Code = Item,
                SubjectId = $"unit-{unit}",
                Actor = Issuer,
                Channel = "app",
                OccurredAtUtc = new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc),
                UnitPriceInForce = unitPrice,
            }));
            await context.SaveChangesAsync();
        }

        var invoice = await InvoiceAsync(_postgres, accountId, January);
        return invoice.Lines.Single(line => line.Code == Item);
    }

    private Task<CreditNoteResult> CreditAsync(CreditLineRequest line, long invoiceId) =>
        MoneySeed.CreditAsync(_postgres, new CreditNoteRequest(invoiceId, "agreed", [line]), CreditDay);

    private async Task<InvoiceLineCredit> CreditOfAsync(InvoiceLine line)
    {
        await using var context = _postgres.CreateContext();
        var credits = await new InvoiceBalanceReader(context).LineCreditsAsync(line.InvoiceId, CancellationToken.None);
        return credits.Single(credit => credit.InvoiceLineId == line.Id);
    }
}
