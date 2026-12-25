using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.InvoicingSeed;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class CreditNoteTests : IClassFixture<PostgresFixture>
{
    private const string CheckViolation = "23514";
    private static readonly DateOnly CreditDay = new(2027, 2, 10);

    private readonly PostgresFixture _postgres;

    public CreditNoteTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_I15_CreditNote_10LeadsAt2OnIssuedInvoice_Minus23_80()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        var request = new CreditNoteRequest(invoice.Id, "10 test leads", [new CreditLineRequest(itemLine.Id, Quantity: 10m)]);

        var result = await CreditAsync(_postgres, request, CreditDay);

        Assert.Equal(CreditNoteOutcome.Issued, result.Outcome);
        Assert.NotNull(result.Note);
        Assert.Equal(-20.00m, result.Note.Net);
        Assert.Equal(-3.80m, result.Note.VatAmount);
        Assert.Equal(-23.80m, result.Note.Gross);
        Assert.Equal(invoice.Id, result.Note.InvoiceId);
    }

    [Fact]
    public async Task IssueAsync_WithValidRequest_WritesOneIssuedAuditEntry()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var audit = new RecordingAuditWriter();
        var request = new CreditNoteRequest(invoice.Id, "issued in error", Lines: null);

        var result = await CreditAsync(_postgres, request, CreditDay, audit);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(CreditNoteIssuer.IssuedAction, entry.Action);
        Assert.Equal(invoice.AccountId, entry.AccountId);
        Assert.Equal(Clerk, entry.Actor);
        Assert.Null(entry.BeforeJson);
        Assert.Contains(result.Note?.Number ?? "missing note", entry.AfterJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task IssueAsync_WhenAuditWriteFails_StoresNoCreditNote()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var failingAudit = new RecordingAuditWriter(failOnAction: CreditNoteIssuer.IssuedAction);
        var request = new CreditNoteRequest(invoice.Id, "issued in error", Lines: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreditAsync(_postgres, request, CreditDay, failingAudit));

        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.CreditNotes.CountAsync(row => row.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task AC_I16_CreditNote_FirstAndSecondOfYear_FRC20290001Then0002()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        var firstDay = new DateOnly(2029, 1, 5);
        var first = await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "first part", [new CreditLineRequest(itemLine.Id, 1m)]), firstDay);

        var second = await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "second part", [new CreditLineRequest(itemLine.Id, 1m)]), firstDay.AddDays(1));

        Assert.Equal("FRC-2029-0001", first.Note?.Number);
        Assert.Equal("FRC-2029-0002", second.Note?.Number);
    }

    [Fact]
    public async Task AC_I16_CreditNote_MoreThanInvoiced_RefusedNothingStored()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        var request = new CreditNoteRequest(invoice.Id, "too many", [new CreditLineRequest(itemLine.Id, Quantity: 16m)]);

        var result = await CreditAsync(_postgres, request, CreditDay);

        Assert.Equal(CreditNoteOutcome.ExceedsInvoiced, result.Outcome);
        Assert.Null(result.Note);
        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.CreditNotes.CountAsync(note => note.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task AC_I16_CreditNote_SecondPartOverRemainder_Refused()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "first ten", [new CreditLineRequest(itemLine.Id, 10m)]), CreditDay);
        var overRemainder = new CreditNoteRequest(invoice.Id, "six more of the five left", [new CreditLineRequest(itemLine.Id, 6m)]);

        var result = await CreditAsync(_postgres, overRemainder, CreditDay);

        Assert.Equal(CreditNoteOutcome.ExceedsInvoiced, result.Outcome);
    }

    [Fact]
    public async Task AC_I16_CreditNote_ExactRemainder_Issued()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "first ten", [new CreditLineRequest(itemLine.Id, 10m)]), CreditDay);
        var remainder = new CreditNoteRequest(invoice.Id, "the five left", [new CreditLineRequest(itemLine.Id, 5m)]);

        var result = await CreditAsync(_postgres, remainder, CreditDay);

        Assert.Equal(CreditNoteOutcome.Issued, result.Outcome);
        Assert.Equal(-10.00m, result.Note?.Net);
    }

    [Fact]
    public async Task AC_I16_CreditNote_Whole_CreditsEveryLineToMinusGross()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var whole = new CreditNoteRequest(invoice.Id, "issued in error", Lines: null);

        var result = await CreditAsync(_postgres, whole, CreditDay);

        Assert.Equal(CreditNoteOutcome.Issued, result.Outcome);
        Assert.Equal(-invoice.Net, result.Note?.Net);
        Assert.Equal(-invoice.Gross, result.Note?.Gross);
        Assert.Equal(invoice.Lines.Count, result.Note?.Lines.Count);
    }

    [Fact]
    public async Task AC_I16_CreditNote_NoReason_ReasonRequired()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var request = new CreditNoteRequest(invoice.Id, " ", Lines: null);

        var result = await CreditAsync(_postgres, request, CreditDay);

        Assert.Equal(CreditNoteOutcome.ReasonRequired, result.Outcome);
    }

    [Fact]
    public async Task AC_I16_CreditNotes_UpdateAndDelete_Rejected23514()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "issued in error", Lines: null), CreditDay);
        await using var context = _postgres.CreateContext();

        var updateState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("UPDATE billing.\"CreditNotes\" SET \"Reason\" = 'changed' WHERE \"InvoiceId\" = {0}", invoice.Id));
        var deleteState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("DELETE FROM billing.\"CreditNotes\" WHERE \"InvoiceId\" = {0}", invoice.Id));

        Assert.True(updateState == CheckViolation, $"UPDATE on a credit note must fail with {CheckViolation}, got {updateState ?? "no error"}");
        Assert.True(deleteState == CheckViolation, $"DELETE on a credit note must fail with {CheckViolation}, got {deleteState ?? "no error"}");
    }

    [Fact]
    public async Task AC_I17_InvoiceBalance_WithCreditNoteAndPayment_OpenAmount()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 15);
        var itemLine = invoice.Lines.Single(line => line.Code == Item);
        var credit = await CreditAsync(_postgres, new CreditNoteRequest(invoice.Id, "10 test leads", [new CreditLineRequest(itemLine.Id, 10m)]), CreditDay);
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, CreditDay, Amount: 1000m, Reference: "BANK-REF-1"));
        await using var context = _postgres.CreateContext();

        var balance = await new InvoiceBalanceReader(context).GetAsync(invoice.Id, CancellationToken.None);

        Assert.NotNull(balance);
        Assert.Equal(invoice.Gross, balance.Gross);
        Assert.Equal(-23.80m, balance.Credited);
        Assert.Equal(1000m, balance.Paid);
        Assert.Equal(invoice.Gross - 23.80m - 1000m, balance.Open);
        Assert.Equal(credit.Note?.Number, Assert.Single(balance.CreditNoteNumbers));
    }
}
