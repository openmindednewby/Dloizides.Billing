namespace Billing;

/// <summary>The billed party; mutable, every change audited by the consumer through IBillingAuditWriter.</summary>
public sealed class BillingAccount
{
    public required Guid AccountId { get; init; }

    public required DateOnly ActivationDate { get; set; }

    public string? BillingEmail { get; set; }

    public required AccountStatus Status { get; set; }

    public VatTreatment? Vat { get; set; }

    public PartMonthMode Mode { get; set; }
}
