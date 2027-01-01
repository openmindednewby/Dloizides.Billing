namespace Billing.EntityFrameworkCore;

internal sealed record ExtraChargeReplacement(ExtraChargeOutcome? Refusal, string? BeforeJson, IReadOnlyList<AuditedStep> OtherSteps)
{
    public static ExtraChargeReplacement None { get; } = new(Refusal: null, BeforeJson: null, []);

    public static ExtraChargeReplacement Refused(ExtraChargeOutcome outcome) => new(outcome, BeforeJson: null, []);

    public static ExtraChargeReplacement Apply(ExtraChargeChain chain, ExtraCharge replaced, BillingMonth from, Func<ExtraCharge, bool> isInvoiced, DateTime atUtc)
    {
        if (!chain.EndsWith(replaced))
        {
            return Refused(ExtraChargeOutcome.AlreadyReplaced);
        }

        if (replaced is { Kind: ChargeKind.PerPeriod, LastMonth: { } last } && from.Start > last.NextStart)
        {
            return Refused(ExtraChargeOutcome.InvalidMonths);
        }

        var reaching = chain.Living.Where(charge => charge.Id == replaced.Id || Reaches(charge, from)).ToList();
        if (reaching.Any(charge => GoesAway(charge, from) && isInvoiced(charge)))
        {
            return Refused(ExtraChargeOutcome.AlreadyInvoiced);
        }

        var before = ExtraChargeAudit.Json(replaced);
        var steps = reaching.ConvertAll(charge => new { charge.Id, Step = Shorten(charge, from, atUtc) });
        return new ExtraChargeReplacement(Refusal: null, before, steps.Where(taken => taken.Id != replaced.Id).Select(taken => taken.Step).ToList());
    }

    private static bool GoesAway(ExtraCharge charge, BillingMonth from) =>
        charge.Kind == ChargeKind.OneOff || charge.FirstMonth.Start >= from.Start;

    private static bool Reaches(ExtraCharge charge, BillingMonth from) =>
        charge.Kind == ChargeKind.OneOff
            ? charge.FirstMonth.Start >= from.Start
            : charge.LastMonth is not { } last || last.Start >= from.Start;

    private static AuditedStep Shorten(ExtraCharge charge, BillingMonth from, DateTime atUtc)
    {
        var before = ExtraChargeAudit.Json(charge);
        if (GoesAway(charge, from))
        {
            charge.RemovedAtUtc = atUtc;
            return new AuditedStep(ExtraChargeService.RemovedAction, before, AfterJson: null);
        }

        charge.LastMonth = BillingMonth.Of(from.Start.AddMonths(-1));
        return new AuditedStep(ExtraChargeService.EndedAction, before, ExtraChargeAudit.Json(charge));
    }
}
