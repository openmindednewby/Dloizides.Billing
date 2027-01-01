using Billing.EntityFrameworkCore.Tests.Infrastructure;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.ExtraChargeSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class CreditReplayTests : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly CreditDay = new(2027, 2, 10);

    private readonly PostgresFixture _postgres;

    public CreditReplayTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task IssueAsync_WithKnownOperationIdOtherLines_IsConflict()
    {
        var invoice = await InvoiceWithTwoChargesAsync();
        var (report, support) = (LineOf(invoice, "Custom report"), LineOf(invoice, "Support"));
        var first = new CreditNoteRequest(invoice.Id, "agreed", [CreditLineRequest.OfAmount(report.Id, 100.00m)], Guid.NewGuid());
        await CreditAsync(first);
        IReadOnlyList<CreditLineRequest>?[] others =
        [
            [CreditLineRequest.OfAmount(report.Id, 100.01m)],
            [CreditLineRequest.OfAmount(support.Id, 100.00m)],
            [CreditLineRequest.OfAmount(report.Id, 100.00m), CreditLineRequest.OfAmount(support.Id, 1.00m)],
            [new CreditLineRequest(report.Id, Quantity: 0.3333m)],
            null,
        ];

        var outcomes = new List<CreditNoteOutcome>();
        foreach (var lines in others)
        {
            outcomes.Add((await CreditAsync(first with { Lines = lines })).Outcome);
        }

        Assert.All(outcomes, outcome => Assert.Equal(CreditNoteOutcome.Conflict, outcome));
    }

    [Fact]
    public async Task IssueAsync_WithTheSameRequestAfterLaterCredits_ReturnsTheFirstNote()
    {
        var invoice = await InvoiceWithTwoChargesAsync();
        var report = LineOf(invoice, "Custom report");
        var byAmount = new CreditNoteRequest(invoice.Id, "agreed", [CreditLineRequest.OfAmount(report.Id, 100.00m)], Guid.NewGuid());
        var byQuantity = new CreditNoteRequest(invoice.Id, "agreed", [new CreditLineRequest(report.Id, Quantity: 0.33335m)], Guid.NewGuid());
        var whole = new CreditNoteRequest(invoice.Id, "agreed", Lines: null, Guid.NewGuid());
        CreditNoteRequest[] requests = [byAmount, byQuantity, whole];
        var first = new List<CreditNoteResult>();
        foreach (var request in requests)
        {
            first.Add(await CreditAsync(request));
        }

        var repeated = new List<CreditNoteResult>();
        foreach (var request in requests)
        {
            repeated.Add(await CreditAsync(request));
        }

        Assert.All(repeated, result => Assert.Equal(CreditNoteOutcome.Issued, result.Outcome));
        Assert.Equal(first.Select(result => result.Note?.Number), repeated.Select(result => result.Note?.Number));
    }

    [Fact]
    public async Task IssueAsync_WhenRepeatedAfterTheLineIsUsedUp_AnswersWithTheStoredNote()
    {
        var invoice = await InvoiceWithTwoChargesAsync();
        var report = LineOf(invoice, "Custom report");
        var request = new CreditNoteRequest(invoice.Id, "agreed", [CreditLineRequest.OfAmount(report.Id, 300.00m)], Guid.NewGuid());
        var first = await CreditAsync(request);

        var repeated = await CreditAsync(request);
        var other = await CreditAsync(request with { Lines = [CreditLineRequest.OfAmount(report.Id, 300.01m)] });

        Assert.Equal((CreditNoteOutcome.Issued, first.Note?.Number), (repeated.Outcome, repeated.Note?.Number));
        Assert.Equal(CreditNoteOutcome.Conflict, other.Outcome);
    }

    private static InvoiceLine LineOf(IssuedInvoice invoice, string name) => invoice.Lines.Single(line => line.Name == name);

    private Task<CreditNoteResult> CreditAsync(CreditNoteRequest request) => MoneySeed.CreditAsync(_postgres, request, CreditDay);

    private async Task<IssuedInvoice> InvoiceWithTwoChargesAsync()
    {
        var accountId = await AccountAsync(_postgres);
        await AddedAsync(_postgres, Once(accountId, "Custom report", 300m, January));
        await AddedAsync(_postgres, Monthly(accountId, "Support", 300m, January));
        return await InvoiceAsync(_postgres, accountId, January);
    }
}
