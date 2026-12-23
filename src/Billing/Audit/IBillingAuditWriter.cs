namespace Billing;

/// <summary>Port to the consumer's audit trail; the consumer writes it in the same transaction as the change.</summary>
public interface IBillingAuditWriter
{
    /// <summary>Records one audited change.</summary>
    Task WriteAsync(BillingAuditEntry entry, CancellationToken cancellationToken);
}
