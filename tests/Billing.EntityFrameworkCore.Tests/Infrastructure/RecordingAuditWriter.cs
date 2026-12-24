namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public sealed class RecordingAuditWriter : IBillingAuditWriter
{
    private readonly string? _failOnAction;

    public RecordingAuditWriter(string? failOnAction = null)
    {
        _failOnAction = failOnAction;
    }

    public List<BillingAuditEntry> Entries { get; } = [];

    public Task WriteAsync(BillingAuditEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Action == _failOnAction)
        {
            throw new InvalidOperationException($"audit write refused for {entry.Action}");
        }

        Entries.Add(entry);
        return Task.CompletedTask;
    }
}
