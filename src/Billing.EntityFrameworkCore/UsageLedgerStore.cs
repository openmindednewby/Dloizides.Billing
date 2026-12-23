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
    public async Task<bool> RecordSeatChangeAsync(SeatChange change, CancellationToken cancellationToken)
    {
        var dayStart = change.AtUtc.Date;
        var dayEnd = dayStart.AddDays(1);
        var exists = await _context.SeatChanges.AnyAsync(
            row => row.AccountId == change.AccountId && row.SeatId == change.SeatId && row.Kind == change.Kind
                && row.AtUtc >= dayStart && row.AtUtc < dayEnd,
            cancellationToken);
        if (exists)
        {
            return false;
        }

        _context.SeatChanges.Add(change);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
