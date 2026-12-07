namespace Meh.Commands.LockFile;

/// <summary>
///     Writes all of the <c>lock-file</c> command's user-facing text.
/// </summary>
/// <remarks>
///     Text is written without markup so paths containing <c>[</c> or
///     <c>]</c> are output as is.
/// </remarks>
internal sealed class LockFileReporter(
    TextWriter output,
    TextWriter error)
{
    private readonly TextWriter _output = output;
    private readonly TextWriter _error = error;

    /// <summary>
    ///     Reports a command-line error.
    /// </summary>
    public void InvalidArguments(
        string message)
    {
        _error.WriteLine($"Error: {message}");
        _error.WriteLine();
        _error.WriteLine("Run 'meh lock-file --help' for usage information.");
    }

    /// <summary>
    ///     Reports the command is not supported on this platform.
    /// </summary>
    public void UnsupportedPlatform()
        => _error.WriteLine("Error: lock-file is only supported on Windows.");

    /// <summary>
    ///     Reports the process is running with administrator privileges.
    /// </summary>
    public void RunningElevated()
        => _output.WriteLine("Running with administrator privileges.");

    /// <summary>
    ///     Reports an input that was skipped.
    /// </summary>
    public void Skipped(
        string message)
        => _error.WriteLine($"  [SKIP]   {message}");

    /// <summary>
    ///     Reports there are no files to lock.
    /// </summary>
    public void NoFilesToLock()
        => _error.WriteLine("No files to lock.");

    /// <summary>
    ///     Reports locking is starting.
    /// </summary>
    public void Locking(
        int count,
        bool isExclusive)
    {
        var mode = isExclusive ? "exclusive" : "read-only sharing";
        _output.WriteLine($"Locking {count} file(s) ({mode})...");
    }

    /// <summary>
    ///     Reports the outcome of locking a file.
    /// </summary>
    public void LockResult(
        FileLockResult result)
    {
        if (result.Status == FileLockStatus.Locked)
        {
            _output.WriteLine($"  [LOCKED] {result.Path}");
        }
        else
        {
            _error.WriteLine($"  [FAILED] {result.Path}: {result.Message}");
        }
    }

    /// <summary>
    ///     Reports no files could be locked.
    /// </summary>
    public void NoFilesCouldBeLocked()
        => _error.WriteLine("No files could be locked.");

    /// <summary>
    ///     Reports the locking summary.
    /// </summary>
    public void Summary(
        int lockedCount,
        int failedOrSkippedCount)
    {
        _output.WriteLine();
        _output.WriteLine(
            $"{lockedCount} file(s) locked, {failedOrSkippedCount} failed/skipped.");
    }

    /// <summary>
    ///     Tells the user how the locks are released.
    /// </summary>
    public void ReleasePrompt(
        bool isInputRedirected,
        TimeSpan? timeout)
    {
        var message = (isInputRedirected, timeout) switch
        {
            (false, null) => "Press Enter or Ctrl+C to release the locks.",
            (false, { } t) => $"Press Enter or Ctrl+C to release the locks (auto-release in {t}).",
            (true, null) => "Press Ctrl+C (or terminate the process) to release the locks.",
            (true, { } t) => $"Locks will be released in {t} or on Ctrl+C.",
        };
        _output.WriteLine(message);
    }

    /// <summary>
    ///     Reports the locks were released.
    /// </summary>
    public void Released()
        => _output.WriteLine("All locks released.");

    /// <summary>
    ///     Reports <c>--require-admin</c> was used without elevation.
    /// </summary>
    public void AdminRequired()
        => _error.WriteLine(
            "Error: administrator privileges are required. Run from an elevated prompt, or use --elevate.");

    /// <summary>
    ///     Reports elevation is being requested.
    /// </summary>
    public void RequestingElevation()
        => _output.WriteLine("Requesting administrator privileges...");

    /// <summary>
    ///     Reports the elevated child was started.
    /// </summary>
    public void ElevatedChildStarted()
        => _output.WriteLine(
            "meh is running elevated in a new window. Release the locks there; this window will exit when it does.");

    /// <summary>
    ///     Reports the user declined elevation.
    /// </summary>
    public void ElevationCancelled()
        => _error.WriteLine("Error: elevation was cancelled.");

    /// <summary>
    ///     Reports elevation failed.
    /// </summary>
    public void ElevationFailed(
        string message)
        => _error.WriteLine($"Error: could not elevate: {message}");

    /// <summary>
    ///     Reports the elevated child could not switch to the parent's working
    ///     directory.
    /// </summary>
    public void WorkingDirectoryFailed(
        string directory,
        string message)
        => _error.WriteLine($"Error: could not change to directory '{directory}': {message}");

    /// <summary>
    ///     Asks the user to close the elevated child's window.
    /// </summary>
    public void PressAnyKeyToClose()
    {
        _output.WriteLine();
        _output.WriteLine("Press any key to close this window.");
    }
}
