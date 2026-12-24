namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class RecordingReminderSender : IDunningReminderSender
{
    public List<DunningReminder> Sent { get; } = [];

    public Task SendAsync(DunningReminder reminder, CancellationToken cancellationToken)
    {
        Sent.Add(reminder);
        return Task.CompletedTask;
    }

    public List<DunningReminder> For(Guid accountId) => Sent.Where(reminder => reminder.AccountId == accountId).ToList();
}
