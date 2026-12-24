using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class OperationIdBindingTests : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly PaidOn = new(2027, 2, 20);

    private readonly PostgresFixture _postgres;

    public OperationIdBindingTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task RecordAsync_WithKnownOperationIdOtherAmount_ConflictNothingStored()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var operation = Guid.NewGuid();
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-B1", operation));

        var second = await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: 999m, Reference: "BANK-REF-B1", operation));

        Assert.Equal(PaymentOutcome.Conflict, second.Outcome);
        await using var context = _postgres.CreateContext();
        Assert.Equal(1000m, Assert.Single(await context.PaymentRecords.Where(row => row.InvoiceId == invoice.Id).ToListAsync()).Amount);
    }

    [Fact]
    public async Task RecordAsync_WithKnownOperationIdOtherAccount_Conflict()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        var operation = Guid.NewGuid();
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-B2", operation));

        var second = await PayAsync(_postgres, new PaymentRequest(other.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-B2", operation));

        Assert.Equal(PaymentOutcome.Conflict, second.Outcome);
        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.PaymentRecords.CountAsync(row => row.InvoiceId == other.Id));
    }

    [Fact]
    public async Task RecordAsync_WithEmptyOperationId_InvalidOperationId()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-B3", Guid.Empty);

        var result = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.InvalidOperationId, result.Outcome);
    }

    [Fact]
    public async Task IssueAsync_WithKnownOperationIdOtherInvoice_ConflictNothingStored()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var other = await IssuedInvoiceAsync(_postgres, units: 0);
        var operation = Guid.NewGuid();
        await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "issued in error", Lines: null, operation), PaidOn);

        var second = await CreditAsync(_postgres, new CreditNoteRequest(other.Id, "issued in error", Lines: null, operation), PaidOn);

        Assert.Equal(CreditNoteOutcome.Conflict, second.Outcome);
        Assert.Null(second.Note);
        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.CreditNotes.CountAsync(note => note.InvoiceId == other.Id));
    }

    [Fact]
    public async Task PostponeAsync_WithKnownOperationIdOtherUntil_Conflict()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var operation = Guid.NewGuid();
        await using (var first = _postgres.CreateContext())
        {
            await new AccessHoldService(first, new RecordingAuditWriter(), On(invoice.DueDate)).PostponeAsync(invoice.AccountId, invoice.DueDate.AddDays(40), "pays later", Clerk, operation, CancellationToken.None);
        }

        await using var context = _postgres.CreateContext();

        var outcome = await new AccessHoldService(context, new RecordingAuditWriter(), On(invoice.DueDate)).PostponeAsync(invoice.AccountId, invoice.DueDate.AddDays(90), "pays later", Clerk, operation, CancellationToken.None);

        Assert.Equal(HoldOutcome.Conflict, outcome);
        Assert.Single(await HoldEventsAsync(_postgres, invoice.AccountId));
    }

    [Fact]
    public async Task PlaceAsync_WithEmptyOperationId_InvalidOperationId()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await using var context = _postgres.CreateContext();

        var outcome = await new AccessHoldService(context, new RecordingAuditWriter(), On(invoice.DueDate)).PlaceAsync(invoice.AccountId, "disputed", Clerk, Guid.Empty, CancellationToken.None);

        Assert.Equal(HoldOutcome.InvalidOperationId, outcome);
        Assert.Empty(await HoldEventsAsync(_postgres, invoice.AccountId));
    }
}
