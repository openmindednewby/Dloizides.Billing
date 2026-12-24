namespace Billing;

/// <summary>What one dunning run did: reminders sent and holds placed.</summary>
public sealed record DunningRun(int RemindersSent, int HoldsPlaced);
