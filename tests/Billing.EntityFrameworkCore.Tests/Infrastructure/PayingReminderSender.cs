namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class PayingReminderSender : IDunningReminderSender
{
    private readonly PostgresFixture _postgres;
    private readonly IssuedInvoice _invoice;

    public PayingReminderSender(PostgresFixture postgres, IssuedInvoice invoice)
    {
        _postgres = postgres;
        _invoice = invoice;
    }

    public async Task SendAsync(DunningReminder reminder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (reminder.InvoiceId == _invoice.Id)
        {
            await MoneySeed.PayAsync(_postgres, new PaymentRequest(_invoice.Id, _invoice.DueDate, _invoice.Gross, "PAID-DURING-RUN"));
        }
    }
}
