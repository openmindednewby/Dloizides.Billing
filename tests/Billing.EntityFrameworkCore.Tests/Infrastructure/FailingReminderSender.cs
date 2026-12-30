namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class FailingReminderSender(Exception error, params Guid[] failsFor) : IDunningReminderSender
{
    public List<Guid> Sent { get; } = [];

    public Task SendAsync(DunningReminder reminder, CancellationToken cancellationToken)
    {
        if (failsFor.Contains(reminder.AccountId))
        {
            return Task.FromException(error);
        }

        Sent.Add(reminder.AccountId);
        return Task.CompletedTask;
    }
}
