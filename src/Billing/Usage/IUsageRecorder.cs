namespace Billing;

/// <summary>Appends ledger rows idempotently; a repeated call for the same key writes nothing.</summary>
public interface IUsageRecorder
{
    /// <summary>Appends the usage event unless one with the same account, code and subject exists; returns true when written.</summary>
    Task<bool> RecordUsageAsync(UsageEvent usage, CancellationToken cancellationToken);

    /// <summary>Appends the seat change unless the seat's latest change has the same kind, serialized per seat; returns true when written.</summary>
    Task<bool> RecordSeatChangeAsync(SeatChange change, CancellationToken cancellationToken);
}
