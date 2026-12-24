using System.Security.Cryptography;

namespace Billing.Documents.Tests.Storage;

public sealed class VerifiedDocumentReaderTests
{
    private const string Key = "billing/7d1c2a4e-5b6f-4c3d-9e8a-1f2b3c4d5e6f/FR-2027-0001.pdf";
    private static readonly byte[] StoredBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31];

    [Fact]
    public async Task AC_F4_Read_ChecksumMismatch_ThrowsAndNotServed()
    {
        var store = new InMemoryDocumentStore();
        await store.WriteAsync(Key, StoredBytes, CancellationToken.None);
        var wrongSha = Convert.ToHexString(SHA256.HashData([0x00]));

        var act = () => new VerifiedDocumentReader(store).ReadAsync(Key, wrongSha, CancellationToken.None);

        await Assert.ThrowsAsync<DocumentChecksumMismatchException>(act);
    }

    [Fact]
    public async Task AC_F4_Read_ChecksumMatches_ServesBytes()
    {
        var store = new InMemoryDocumentStore();
        await store.WriteAsync(Key, StoredBytes, CancellationToken.None);
        var sha = Convert.ToHexString(SHA256.HashData(StoredBytes));

        var served = await new VerifiedDocumentReader(store).ReadAsync(Key, sha, CancellationToken.None);

        Assert.Equal(StoredBytes, served);
    }

    private sealed class InMemoryDocumentStore : IDocumentStore
    {
        private readonly Dictionary<string, byte[]> _documents = new(StringComparer.Ordinal);

        public Task WriteAsync(string key, byte[] content, CancellationToken cancellationToken)
        {
            _documents[key] = content;
            return Task.CompletedTask;
        }

        public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken) => Task.FromResult(_documents[key]);
    }
}
