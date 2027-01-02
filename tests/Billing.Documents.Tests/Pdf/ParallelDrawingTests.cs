namespace Billing.Documents.Tests.Pdf;

public sealed class ParallelDrawingTests
{
    private const int Draws = 200;
    private const int DrawsAtATime = 8;
    private const int ColdStarts = 5;

    [Fact]
    public void Render_WithTwoDocumentsInParallel_GivesEachTheBytesItHasAlone()
    {
        InvoiceDocument[] documents = [SampleInvoices.Example2(), CreditNote()];
        var renderer = new MigraDocInvoiceRenderer();
        var alone = documents.Select(renderer.Render).ToList();
        var different = 0;

        Parallel.For(0, Draws, new ParallelOptions { MaxDegreeOfParallelism = DrawsAtATime }, draw =>
        {
            var document = draw % documents.Length;
            if (!renderer.Render(documents[document]).AsSpan().SequenceEqual(alone[document]))
            {
                Interlocked.Increment(ref different);
            }
        });

        Assert.Equal(0, different);
    }

    [Fact]
    public void Render_WithTwoFirstDrawsOfAProcess_GivesEachTheBytesItHasAlone()
    {
        InvoiceDocument[] documents = [SampleInvoices.Example2(), CreditNote()];
        var alone = documents.Select(new MigraDocInvoiceRenderer().Render).ToList();

        var coldStarts = Enumerable.Range(0, ColdStarts).Select(_ => ColdPdfLibrary.DrawAtTheSameTime(documents)).ToList();

        Assert.All(coldStarts, drawn => Assert.Equal(alone, drawn));
    }

    private static InvoiceDocument CreditNote() => SampleInvoices.Example2() with
    {
        DocumentType = "Credit note", Number = "CN-2027-0002", Lines = [.. Enumerable.Repeat(new InvoiceDocumentLine("Reports", 25m, -50.00m, -1250.00m), 40)],
    };
}
