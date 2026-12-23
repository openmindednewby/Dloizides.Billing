using Microsoft.EntityFrameworkCore;

namespace Billing.EntityFrameworkCore;

/// <summary>Idempotent appends to the usage and seat ledgers.</summary>
public sealed class UsageLedgerStore : IUsageRecorder
{
    private readonly BillingDbContext _context;

    public UsageLedgerStore(BillingDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc/>
    public async Task<bool> RecordUsageAsync(UsageEvent usage, CancellationToken cancellationToken)
    {
        var exists = await _context.UsageEvents.AnyAsync(
            row => row.AccountId == usage.AccountId && row.Code == usage.Code && row.SubjectId == usage.SubjectId,
            cancellationToken);
        if (exists)
        {
            return false;
        }

        _context.UsageEvents.Add(usage);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc/>
    public Task<bool> RecordSeatChangeAsync(SeatChange change, CancellationToken cancellationToken) =>
        _context.Database.CreateExecutionStrategy().ExecuteAsync(
            change,
            (_, pending, token) => AppendUnlessLatestKindAsync(pending, token),
            verifySucceeded: null,
            cancellationToken);

    private async Task<bool> AppendUnlessLatestKindAsync(SeatChange change, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var seatLockKey = $"{change.AccountId:N}:{change.SeatId}";
        await _context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({seatLockKey}, 0))",
            cancellationToken);
        var latestKind = await _context.SeatChanges
            .Where(row => row.AccountId == change.AccountId && row.SeatId == change.SeatId)
            .OrderByDescending(row => row.AtUtc)
            .ThenByDescending(row => row.Id)
            .Select(row => (SeatChangeKind?)row.Kind)
            .FirstOrDefaultAsync(cancellationToken);
        if (latestKind == change.Kind)
        {
            return false;
        }

        _context.SeatChanges.Add(change);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
