namespace Meh.Commands.LockFile;

/// <summary>
///     The validated inputs for the <c>lock-file</c> command.
/// </summary>
/// <param name="Paths">
///     The positional paths, in command-line order.
/// </param>
/// <param name="ListFiles">
///     The list files (<c>--list</c> and <c>@file</c>), in command-line order.
/// </param>
/// <param name="IsExclusive">
///     Indicates if the files are locked with exclusive sharing.
/// </param>
/// <param name="Timeout">
///     When to automatically release the locks, if at all.
/// </param>
/// <param name="Elevate">
///     Indicates if the process should relaunch elevated when needed.
/// </param>
/// <param name="RequireAdmin">
///     Indicates if the command must run with administrator privileges.
/// </param>
/// <param name="ElevatedFrom">
///     The parent's working directory when running as the elevated child.
/// </param>
internal sealed record LockFileRequest(
    IReadOnlyList<string> Paths,
    IReadOnlyList<string> ListFiles,
    bool IsExclusive,
    TimeSpan? Timeout,
    bool Elevate,
    bool RequireAdmin,
    string? ElevatedFrom)
{
    /// <summary>
    ///     Indicates if this process is the elevated child of a relaunch.
    /// </summary>
    public bool IsElevatedChild => ElevatedFrom is not null;
}
