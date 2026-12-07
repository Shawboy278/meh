namespace Meh.Commands.LockFile;

/// <summary>
///     What caused the locks to be released.
/// </summary>
internal enum ReleaseTrigger
{
    /// <summary>
    ///     The user entered a line on stdin.
    /// </summary>
    Input,

    /// <summary>
    ///     The timeout expired.
    /// </summary>
    Timeout,

    /// <summary>
    ///     The command was cancelled (Ctrl+C, Ctrl+Break or process termination).
    /// </summary>
    Cancelled,
}

/// <summary>
///     Waits for the first trigger that releases the locks.
/// </summary>
internal static class LockReleaseWaiter
{
    // Task.Delay only accepts up to ~49.7 days, which is less than the
    // largest timeout (int.MaxValue seconds), so long delays are chunked.
    private static readonly TimeSpan MaxDelayChunk = TimeSpan.FromDays(1);

    /// <summary>
    ///     Waits for the first release trigger.
    /// </summary>
    /// <param name="waitForInput">
    ///     Completes when the user enters a line, or <c>null</c> if stdin is
    ///     redirected.
    /// </param>
    /// <param name="timeout">
    ///     When to release automatically, if at all.
    /// </param>
    /// <param name="timeProvider">
    ///     The <see cref="TimeProvider" /> used for the timeout.
    /// </param>
    /// <param name="ct">
    ///     Releases the locks when cancelled.
    /// </param>
    /// <returns>
    ///     The trigger that fired first.
    /// </returns>
    public static async Task<ReleaseTrigger> WaitAsync(
        Func<Task>? waitForInput,
        TimeSpan? timeout,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var waits = new List<(Task Task, ReleaseTrigger Trigger)>
        {
            (Task.Delay(Timeout.InfiniteTimeSpan, linkedCts.Token), ReleaseTrigger.Cancelled),
        };

        if (waitForInput is not null)
        {
            waits.Add((waitForInput(), ReleaseTrigger.Input));
        }

        if (timeout is { } delay)
        {
            waits.Add((DelayAsync(delay, timeProvider, linkedCts.Token), ReleaseTrigger.Timeout));
        }

        var completed = await Task.WhenAny(waits.Select(w => w.Task));
        await linkedCts.CancelAsync();

        return ct.IsCancellationRequested
            ? ReleaseTrigger.Cancelled
            : waits.First(w => w.Task == completed).Trigger;
    }

    private static async Task DelayAsync(
        TimeSpan delay,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        while (delay > TimeSpan.Zero)
        {
            var chunk = delay < MaxDelayChunk ? delay : MaxDelayChunk;
            await Task.Delay(chunk, timeProvider, ct);
            delay -= chunk;
        }
    }
}
