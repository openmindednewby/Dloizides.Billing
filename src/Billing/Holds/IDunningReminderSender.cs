namespace Billing;

/// <summary>Port to the consumer's mailer for payment reminders.</summary>
public interface IDunningReminderSender
{
    /// <summary>Sends one reminder; a failure leaves it unsent for the next run, a failed dependency stops the run.</summary>
    Task SendAsync(DunningReminder reminder, CancellationToken cancellationToken);
}
