using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

namespace Billing.Documents.Tests.Pdf;

internal static class ColdPdfLibrary
{
    private static readonly string Folder = Path.GetDirectoryName(typeof(MigraDocInvoiceRenderer).Assembly.Location)!;

    public static IReadOnlyList<byte[]> DrawAtTheSameTime(IReadOnlyList<InvoiceDocument> documents)
    {
        var fresh = new FreshCopies();
        var documentsLibrary = fresh.LoadFromAssemblyPath(typeof(MigraDocInvoiceRenderer).Assembly.Location);
        var rendererType = documentsLibrary.GetType(typeof(MigraDocInvoiceRenderer).FullName!)!;
        var documentType = documentsLibrary.GetType(typeof(InvoiceDocument).FullName!)!;
        var render = rendererType.GetMethod(nameof(MigraDocInvoiceRenderer.Render), [documentType])!;
        using var start = new Barrier(documents.Count);
        var draws = documents.Select(document => JsonSerializer.Deserialize(JsonSerializer.Serialize(document), documentType))
            .Select(document => Task.Factory.StartNew(
                () =>
                {
                    start.SignalAndWait();
                    return (byte[])render.Invoke(Activator.CreateInstance(rendererType), [document])!;
                },
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))
            .ToArray();
        return [.. Task.WhenAll(draws).GetAwaiter().GetResult()];
    }

    private sealed class FreshCopies : AssemblyLoadContext
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var isPdfLibrary = assemblyName.Name!.StartsWith("PdfSharp", StringComparison.Ordinal) || assemblyName.Name.StartsWith("MigraDoc", StringComparison.Ordinal);
            return isPdfLibrary ? LoadFromAssemblyPath(Path.Combine(Folder, assemblyName.Name + ".dll")) : null;
        }
    }
}
