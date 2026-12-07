namespace Meh.Core;

/// <summary>
///     Common exit codes.
/// </summary>
[Flags]
public enum ExitCodes
{
    /// <summary>
    ///     The command completed successfully.
    /// </summary>
    Success = 0,
    
    /// <summary>
    ///     The command failed.
    /// </summary>
    Failure = 1,

    /// <summary>
    ///     The command-line arguments were invalid.
    /// </summary>
    InvalidArguments = 2,

    /// <summary>
    ///     Administrator privileges were required but could not be obtained.
    /// </summary>
    InsufficientPrivileges = 4,
}
