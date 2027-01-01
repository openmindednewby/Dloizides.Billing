namespace Billing.EntityFrameworkCore;

internal static class ExtraChargeReplacement
{
    public static ExtraChargeOutcome? Apply(ExtraCharge old, bool isInvoiced, BillingMonth newFirstMonth, DateTime atUtc)
    {
        if (old.Kind == ChargeKind.OneOff || newFirstMonth.Start <= old.FirstMonth.Start)
        {
            if (isInvoiced)
            {
                return ExtraChargeOutcome.AlreadyInvoiced;
            }

            old.RemovedAtUtc = atUtc;
            return null;
        }

        if (old.LastMonth is { } last && newFirstMonth.Start > last.NextStart)
        {
            return ExtraChargeOutcome.InvalidMonths;
        }

        old.LastMonth = BillingMonth.Of(newFirstMonth.Start.AddMonths(-1));
        return null;
    }
}
