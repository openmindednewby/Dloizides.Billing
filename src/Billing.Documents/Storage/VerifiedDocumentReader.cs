namespace Billing.Documents;

/// <summary>Serves a stored document only when its bytes still match the recorded checksum.</summary>
public sealed class VerifiedDocumentReader
{
    private readonly IDocumentStore _store;

    public VerifiedDocumentReader(IDocumentStore store)
    {
        _store = store;
    }

    /// <summary>Returns the stored bytes; throws <see cref="DocumentChecksumMismatchException"/> if changed.</summary>
    public async Task<byte[]> ReadAsync(string key, string expectedSha256Hex, CancellationToken cancellationToken)
    {
        var content = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(DocumentChecksum.Sha256Hex(content), expectedSha256Hex, StringComparison.OrdinalIgnoreCase))
        {
            throw new DocumentChecksumMismatchException(key);
        }

        return content;
    }
}
