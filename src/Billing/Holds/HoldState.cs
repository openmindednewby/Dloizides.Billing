namespace Billing;

/// <summary>An account's hold state worked out from its hold events in order.</summary>
public sealed record HoldState(bool Active, HoldReason? Reason, DateTime? SinceUtc, DateOnly? PostponedUntil)
{
    public static readonly HoldState None = new(Active: false, Reason: null, SinceUtc: null, PostponedUntil: null);

    /// <summary>The state after the given events, oldest first.</summary>
    public static HoldState Of(IEnumerable<AccessHoldEvent> events) =>
        events.Aggregate(None, (state, row) => state.After(row));

    /// <summary>True when a postpone covers the given day.</summary>
    public bool IsPostponedOn(DateOnly day) => PostponedUntil is { } until && day <= until;

    /// <summary>The state after one more event.</summary>
    public HoldState After(AccessHoldEvent row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Kind switch
        {
            AccessHoldEventKind.Placed => this with { Active = true, Reason = row.Reason, SinceUtc = row.AtUtc },
            AccessHoldEventKind.Lifted => this with { Active = false, Reason = null, SinceUtc = null },
            _ => this with { PostponedUntil = row.Until },
        };
    }
}
