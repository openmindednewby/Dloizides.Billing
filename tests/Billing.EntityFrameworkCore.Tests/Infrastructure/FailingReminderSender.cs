namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class FailingReminderSender(Guid failsFor, Exception error) : IDunningReminderSender
{
    public List<Guid> Sent { get; } = [];

    public Task SendAsync(DunningReminder reminder, CancellationToken cancellationToken)
    {
        if (reminder.AccountId == failsFor)
        {
            return Task.FromException(error);
        }

        Sent.Add(reminder.AccountId);
        return Task.CompletedTask;
    }
}
