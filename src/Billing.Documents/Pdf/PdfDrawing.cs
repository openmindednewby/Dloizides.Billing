using System.Diagnostics;

namespace Billing.Documents;

/// <summary>Draws one PDF at a time in this process: MigraDoc keeps the last used font in shared static fields.</summary>
public static class PdfDrawing
{
    private static readonly TimeSpan CancellationCheck = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan UsualLongestWait = TimeSpan.FromSeconds(10);
    private static readonly Lock OneAtATime = new();

    /// <summary>Waits at most 10 seconds for its turn, then draws; a draw may start another one inside itself.</summary>
    public static T Run<T>(Func<T> draw, CancellationToken cancellationToken = default) => Run(draw, UsualLongestWait, cancellationToken);

    /// <summary>Waits for its turn, then draws; throws <see cref="TimeoutException"/> after the longest wait, never with <see cref="Timeout.InfiniteTimeSpan"/>.</summary>
    public static T Run<T>(Func<T> draw, TimeSpan longestWait, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draw);
        WaitForTurn(longestWait, cancellationToken);
        try
        {
            return draw();
        }
        finally
        {
            OneAtATime.Exit();
        }
    }

    private static void WaitForTurn(TimeSpan longestWait, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = Stopwatch.GetTimestamp();
        while (!OneAtATime.TryEnter(CancellationCheck))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (longestWait != Timeout.InfiniteTimeSpan && Stopwatch.GetElapsedTime(start) >= longestWait)
            {
                throw new TimeoutException($"Another PDF was still being drawn after {longestWait.TotalSeconds:0.#} seconds.");
            }
        }
    }
}
