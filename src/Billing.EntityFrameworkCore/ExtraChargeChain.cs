namespace Billing.EntityFrameworkCore;

internal sealed class ExtraChargeChain
{
    private ExtraChargeChain(IReadOnlyList<ExtraCharge> living)
    {
        Living = living;
    }

    public IReadOnlyList<ExtraCharge> Living { get; }

    public static ExtraChargeChain Of(ExtraCharge member, IReadOnlyCollection<ExtraCharge> allOfAccount)
    {
        var byId = allOfAccount.ToDictionary(charge => charge.Id);
        var rootId = RootIdOf(member, byId);
        return new ExtraChargeChain(allOfAccount
            .Where(charge => charge.RemovedAtUtc is null && RootIdOf(charge, byId) == rootId)
            .OrderBy(charge => charge.FirstMonth.Start)
            .ThenBy(charge => charge.Id)
            .ToList());
    }

    public bool EndsWith(ExtraCharge charge) => Living.Count > 0 && Living[^1].Id == charge.Id;

    public ExtraCharge? EarlierThan(ExtraCharge removed) =>
        Living.Count > 0 && Living[^1].FirstMonth.Start < removed.FirstMonth.Start ? Living[^1] : null;

    private static long RootIdOf(ExtraCharge charge, Dictionary<long, ExtraCharge> byId)
    {
        var current = charge;
        while (current.ReplacesId is { } earlier)
        {
            current = byId[earlier];
        }

        return current.Id;
    }
}
