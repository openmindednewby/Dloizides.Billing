namespace Billing;

/// <summary>What one dunning run did: reminders sent and holds placed.</summary>
public sealed record DunningRun(int RemindersSent, int HoldsPlaced)
{
    /// <summary>Reminders whose send failed; each is tried again on the next run.</summary>
    public int RemindersFailed { get; init; }

    /// <summary>Accounts whose hold could not be decided because their own hold setting cannot be read.</summary>
    public int HoldsFailed { get; init; }
}
