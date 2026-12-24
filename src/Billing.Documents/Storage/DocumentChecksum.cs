using System.Security.Cryptography;

namespace Billing.Documents;

/// <summary>The SHA-256 checksum recorded with every stored document.</summary>
public static class DocumentChecksum
{
    /// <summary>Returns the upper-case hex SHA-256 of the bytes.</summary>
    public static string Sha256Hex(byte[] content) => Convert.ToHexString(SHA256.HashData(content));
}
