namespace Meh.Commands.LockFile;

/// <summary>
///     The console interactions used by the <c>lock-file</c> command.
/// </summary>
/// <param name="Output">
///     Where progress, prompts and results are written (stdout).
/// </param>
/// <param name="Error">
///     Where errors, skips and failures are written (stderr).
/// </param>
/// <param name="IsInputRedirected">
///     Indicates if stdin is redirected.
/// </param>
/// <param name="WaitForLineAsync">
///     Completes when the user enters a line.
/// </param>
/// <param name="WaitForKey">
///     Blocks until the user presses a key.
/// </param>
internal sealed record LockFileTerminal(
    TextWriter Output,
    TextWriter Error,
    bool IsInputRedirected,
    Func<Task> WaitForLineAsync,
    Action WaitForKey)
{
    /// <summary>
    ///     Creates a <see cref="LockFileTerminal" /> for the process' console.
    /// </summary>
    public static LockFileTerminal Create()
        => new(
            Console.Out,
            Console.Error,
            Console.IsInputRedirected,
            // Console.ReadLine can't be cancelled, so it runs on its own
            // thread and is abandoned if another trigger fires first.
            () => Task.Run(Console.ReadLine),
            () => Console.ReadKey(intercept: true));
}
