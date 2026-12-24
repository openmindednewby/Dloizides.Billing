namespace Billing.Documents;

/// <summary>Keeps issued document bytes under a key, for example in object storage.</summary>
public interface IDocumentStore
{
    /// <summary>Stores the document bytes under the key.</summary>
    Task WriteAsync(string key, byte[] content, CancellationToken cancellationToken);

    /// <summary>Returns the bytes stored under the key.</summary>
    Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken);
}
