namespace Billing.Documents.Tests.Pdf;

public sealed class PdfDrawingTests
{
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan SeveralChecks = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Run_WhenTheCallerCancelsWhileWaiting_StopsWaiting()
    {
        using var other = new RunningDraw();
        using var source = new CancellationTokenSource(ShortWait);

        var waiting = Task.Run(() => PdfDrawing.Run(() => 1, source.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    [Fact]
    public async Task Run_WhenTheTurnDoesNotCome_ThrowsATimeout()
    {
        using var other = new RunningDraw();

        var waiting = Task.Run(() => PdfDrawing.Run(() => 1, ShortWait));

        await Assert.ThrowsAsync<TimeoutException>(() => waiting);
    }

    [Fact]
    public async Task Run_WithAnInfiniteWait_WaitsUntilTheOtherDrawEnds()
    {
        var other = new RunningDraw();
        var waiting = Task.Run(() => PdfDrawing.Run(() => 7, Timeout.InfiniteTimeSpan));
        await Task.WhenAny(waiting, Task.Delay(SeveralChecks));
        var gaveUpEarly = waiting.IsCompleted;
        other.Dispose();

        var drawn = await waiting;

        Assert.False(gaveUpEarly);
        Assert.Equal(7, drawn);
    }

    [Fact]
    public void Run_WithADrawInsideADraw_DoesNotWaitForItself()
    {
        var drawn = PdfDrawing.Run(() => PdfDrawing.Run(() => 7));

        Assert.Equal(7, drawn);
    }

    [Fact]
    public async Task Run_WhenADrawFails_LetsTheNextOneDraw()
    {
        Assert.Throws<InvalidDataException>(() => PdfDrawing.Run<int>(() => throw new InvalidDataException()));

        var next = await Task.Run(() => PdfDrawing.Run(() => 7));

        Assert.Equal(7, next);
    }

    private sealed class RunningDraw : IDisposable
    {
        private readonly ManualResetEventSlim _started = new();
        private readonly ManualResetEventSlim _end = new();
        private readonly Task _draw;

        public RunningDraw()
        {
            _draw = Task.Run(() => PdfDrawing.Run(() =>
            {
                _started.Set();
                _end.Wait();
                return 0;
            }));
            _started.Wait();
        }

        public void Dispose()
        {
            _end.Set();
            _draw.GetAwaiter().GetResult();
            _started.Dispose();
            _end.Dispose();
        }
    }
}
