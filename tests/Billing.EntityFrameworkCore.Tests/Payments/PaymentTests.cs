using Billing.EntityFrameworkCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Billing.EntityFrameworkCore.Tests.Infrastructure.MoneySeed;

namespace Billing.EntityFrameworkCore.Tests.Payments;

public sealed class PaymentTests : IClassFixture<PostgresFixture>
{
    private const string CheckViolation = "23514";
    private static readonly DateOnly PaidOn = new(2027, 2, 20);

    private readonly PostgresFixture _postgres;

    public PaymentTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task AC_I18_RecordPayment_Part_RestOpen()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-42");

        var result = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.Recorded, result.Outcome);
        Assert.Equal(invoice.Gross - 1000m, result.OpenAmount);
    }

    [Fact]
    public async Task AC_I18_RecordPayment_StoresDateAmountReferenceAndActor()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-43");

        await PayAsync(_postgres, request);

        await using var context = _postgres.CreateContext();
        var stored = await context.PaymentRecords.SingleAsync(payment => payment.InvoiceId == invoice.Id);
        Assert.Equal(PaidOn, stored.PaidOn);
        Assert.Equal(1000m, stored.Amount);
        Assert.Equal("BANK-REF-43", stored.Reference);
        Assert.Equal(Clerk, stored.RecordedBy);
        Assert.Equal(invoice.AccountId, stored.AccountId);
    }

    [Fact]
    public async Task RecordAsync_WithValidRequest_WritesOneRecordedAuditEntry()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var audit = new RecordingAuditWriter();
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-49");

        await PayAsync(_postgres, request, audit);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(PaymentRecorder.RecordedAction, entry.Action);
        Assert.Equal(invoice.AccountId, entry.AccountId);
        Assert.Equal(Clerk, entry.Actor);
        Assert.Null(entry.BeforeJson);
        Assert.Contains("BANK-REF-49", entry.AfterJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecordAsync_WhenAuditWriteFails_StoresNoPayment()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var failingAudit = new RecordingAuditWriter(failOnAction: PaymentRecorder.RecordedAction);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-50");

        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(_postgres, request, failingAudit));

        await using var context = _postgres.CreateContext();
        Assert.Equal(0, await context.PaymentRecords.CountAsync(payment => payment.InvoiceId == invoice.Id));
    }

    [Fact]
    public async Task AC_I18_RecordPayment_TwoParts_SumPaidNothingOpen()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-44"));

        var result = await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: invoice.Gross - 1000m, Reference: "BANK-REF-45"));

        Assert.Equal(0m, result.OpenAmount);
    }

    [Fact]
    public async Task AC_I18_RecordPayment_NoReference_ReferenceRequired()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: " ");

        var result = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.ReferenceRequired, result.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AC_I18_RecordPayment_ZeroOrNegativeAmount_InvalidAmount(int amount)
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        var request = new PaymentRequest(invoice.Id, PaidOn, Amount: amount, Reference: "BANK-REF-46");

        var result = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.InvalidAmount, result.Outcome);
    }

    [Fact]
    public async Task AC_I18_RecordPayment_UnknownInvoice_InvoiceNotFound()
    {
        var request = new PaymentRequest(InvoiceId: long.MaxValue, PaidOn, Amount: 1000m, Reference: "BANK-REF-47");

        var result = await PayAsync(_postgres, request);

        Assert.Equal(PaymentOutcome.InvoiceNotFound, result.Outcome);
    }

    [Fact]
    public async Task AC_I18_PaymentRecords_UpdateAndDelete_Rejected23514()
    {
        var invoice = await IssuedInvoiceAsync(_postgres, units: 0);
        await PayAsync(_postgres, new PaymentRequest(invoice.Id, PaidOn, Amount: 1000m, Reference: "BANK-REF-48"));
        await using var context = _postgres.CreateContext();

        var updateState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("UPDATE billing.\"PaymentRecords\" SET \"Amount\" = 1 WHERE \"InvoiceId\" = {0}", invoice.Id));
        var deleteState = await SqlStateOfAsync(() => context.Database.ExecuteSqlRawAsync("DELETE FROM billing.\"PaymentRecords\" WHERE \"InvoiceId\" = {0}", invoice.Id));

        Assert.True(updateState == CheckViolation, $"UPDATE on a payment must fail with {CheckViolation}, got {updateState ?? "no error"}");
        Assert.True(deleteState == CheckViolation, $"DELETE on a payment must fail with {CheckViolation}, got {deleteState ?? "no error"}");
    }
}
