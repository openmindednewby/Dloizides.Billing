namespace Billing;

/// <summary>The gap-free counter of one document series in one year; written only by an atomic increment.</summary>
public sealed class DocumentSeries
{
    public required string Series { get; init; }

    public required int Year { get; init; }

    public required int Next { get; init; }
}
