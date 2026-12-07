namespace Meh.Commands.LockFile;

/// <summary>
///     The outcome of relaunching elevated.
/// </summary>
internal enum ElevationStatus
{
    /// <summary>
    ///     The elevated child ran and exited.
    /// </summary>
    Completed,

    /// <summary>
    ///     The user declined the UAC prompt.
    /// </summary>
    Cancelled,

    /// <summary>
    ///     The elevated child could not be launched.
    /// </summary>
    Failed,
}

/// <summary>
///     The result of relaunching elevated.
/// </summary>
/// <param name="Status">
///     The outcome.
/// </param>
/// <param name="ExitCode">
///     The elevated child's exit code, when <see cref="Status" /> is
///     <see cref="ElevationStatus.Completed" />.
/// </param>
/// <param name="Message">
///     Why the launch failed, when <see cref="Status" /> is
///     <see cref="ElevationStatus.Failed" />.
/// </param>
internal sealed record ElevationResult(
    ElevationStatus Status,
    int ExitCode = 0,
    string? Message = null);

/// <summary>
///     Checks for, and obtains, administrator privileges.
/// </summary>
internal interface IElevationService
{
    /// <summary>
    ///     Indicates if the process has administrator privileges.
    /// </summary>
    bool IsElevated { get; }

    /// <summary>
    ///     Relaunches meh elevated (showing the UAC prompt) and waits for it to
    ///     exit.
    /// </summary>
    /// <param name="arguments">
    ///     The arguments for the elevated child, excluding the executable.
    /// </param>
    /// <param name="onStarted">
    ///     Invoked once the elevated child has started.
    /// </param>
    /// <param name="ct">
    ///     Stops waiting for the elevated child when cancelled. The child keeps
    ///     running.
    /// </param>
    /// <returns>
    ///     The outcome of the relaunch.
    /// </returns>
    Task<ElevationResult> RelaunchAsync(
        IReadOnlyList<string> arguments,
        Action onStarted,
        CancellationToken ct);
}
