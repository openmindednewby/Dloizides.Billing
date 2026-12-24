namespace Billing.Documents;

public sealed class DocumentChecksumMismatchException : InvalidOperationException
{
    public DocumentChecksumMismatchException(string key)
        : base($"Stored document {key} does not match its recorded checksum; it is not served.")
    {
        Key = key;
    }

    public string Key { get; }
}
