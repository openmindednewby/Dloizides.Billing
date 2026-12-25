using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class MoneySafetyTests : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly PaidOn = new(2027, 2, 20);

    private readonly PostgresFixture _postgres;

    public MoneySafetyTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RecordAsync_WithSameOperationIdTwice_StoresOnePayment()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-OP1", OperationId: Guid.NewGuid());
        var first = await PayAsync(_postgres, request);

        var second = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.Recorded, second.Outcome);
        Assert.Equal(first.OpenAmount, second.OpenAmount);
        await using var context = _postgres.CreateContext();
        Assert.Equal(1, await context.PaymentRecords.CountAsync(row => row.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task RecordAsync_WhenRetriedAfterCommit_StoresOnePaymentAndReturnsIt()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var retrying = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-OP2");

        var result = await new PaymentRecorder(retrying, new RecordingAuditWriter(), On(PaidOn)).RecordAsync(request, Clerk, CancellationToken.None);

        Assert.Equal(PaymentOutcome.Recorded, result.Outcome);
        Assert.Equal(invoice.Gross - 1000m, result.OpenAmount);
        await using var context = _postgres.CreateContext();
        Assert.Equal(1, await context.PaymentRecords.CountAsync(row => row.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task IssueAsync_WhenRetriedAfterCommit_StoresOneNoteAndReturnsIt()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var retrying = _postgres.CreateContext(dependencies => new RetryAfterCommitStrategy(dependencies));
        var request = new CreditNoteRequest(invoice.Id, "issued in error", Lines: null);

        var result = await new CreditNoteIssuer(retrying, new RecordingAuditWriter(), "FRC", On(PaidOn)).IssueAsync(request, PaidOn, Clerk, CancellationToken.None);

        Assert.Equal(CreditNoteOutcome.Issued, result.Outcome);
        Assert.Equal(-invoice.Gross, result.Note?.Gross);
        await using var context = _postgres.CreateContext();
        Assert.Equal(1, await context.CreditNotes.CountAsync(note => note.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task IssueAsync_WithSameOperationIdTwice_ReturnsTheFirstNote()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new CreditNoteRequest(invoice.Id, "issued in error", Lines: null, OperationId: Guid.NewGuid());
        var first = await CreditAsync(_postgres, request, PaidOn);

        var second = await CreditAsync(_postgres, request, PaidOn);

        Assert.Equal(CreditNoteOutcome.Issued, second.Outcome);
        Assert.Equal(first.Note?.Number, second.Note?.Number);
    }

    [Fact]
    public async Task IssueAsync_WhenPartsRoundVatUp_CreditsExactlyTheInvoiceVatAndGross()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var feeLine = invoice.Lines.Single(line => line.Code == ChargeCode.Fee);
        var sliver = new CreditNoteRequest(invoice.Id, "sliver", [new CreditLineRequest(feeLine.Id, Quantity: 0.0002m)]);
        await CreditAsync(_postgres, sliver, PaidOn);
        await CreditAsync(_postgres, sliver, PaidOn);

        var rest = await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "the rest", Lines: null), PaidOn);

        Assert.Equal(CreditNoteOutcome.Issued, rest.Outcome);
        await using var context = _postgres.CreateContext();
        var notes = await context.CreditNotes.Where(note => note.InvoiceId == invoice.Id).ToListAsync();
        Assert.Equal(-invoice.VatAmount, notes.Sum(note => note.VatAmount));
        Assert.Equal(-invoice.Gross, notes.Sum(note => note.Gross));
    }
}
