namespace Meh.Commands.LockFile;

/// <summary>
///     Obtains administrator privileges by relaunching meh through UAC.
/// </summary>
internal sealed class WindowsElevationService
    : IElevationService
{
    private const int ErrorCancelled = 1223;

    /// <inheritdoc />
    public bool IsElevated => Environment.IsPrivilegedProcess;

    /// <summary>
    ///     Builds the elevated child's arguments.
    /// </summary>
    /// <param name="originalArguments">
    ///     The original process arguments, excluding the executable.
    /// </param>
    /// <param name="commandToken">
    ///     The token (name or alias) used to invoke the command.
    /// </param>
    /// <param name="workingDirectory">
    ///     The parent's working directory.
    /// </param>
    /// <param name="elevatedFromOption">
    ///     The internal option's name.
    /// </param>
    /// <returns>
    ///     The original arguments with <paramref name="elevatedFromOption" />
    ///     and <paramref name="workingDirectory" /> inserted after the command
    ///     token. Any global options before the command are kept in place.
    /// </returns>
    public static IReadOnlyList<string> BuildChildArguments(
        IReadOnlyList<string> originalArguments,
        string commandToken,
        string workingDirectory,
        string elevatedFromOption)
    {
        // When the command token isn't found, it's prepended and all of the
        // original arguments follow it.
        var commandIndex = originalArguments.ToList().IndexOf(commandToken);
        string[] prefix = commandIndex < 0
            ? [commandToken]
            : [.. originalArguments.Take(commandIndex + 1)];

        return
        [
            .. prefix,
            elevatedFromOption,
            workingDirectory,
            .. originalArguments.Skip(commandIndex + 1),
        ];
    }

    /// <inheritdoc />
    public async Task<ElevationResult> RelaunchAsync(
        IReadOnlyList<string> arguments,
        Action onStarted,
        CancellationToken ct)
    {
        ElevationResult result;
        try
        {
            using var process = Process.Start(CreateStartInfo(arguments))
                                ?? throw new InvalidOperationException(
                                    "the process was not started.");
            onStarted();
            await process.WaitForExitAsync(ct);
            result = new(ElevationStatus.Completed, process.ExitCode);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            result = new(ElevationStatus.Cancelled);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            result = new(ElevationStatus.Failed, Message: ex.Message);
        }

        return result;
    }

    private static ProcessStartInfo CreateStartInfo(
        IReadOnlyList<string> arguments)
    {
        var (fileName, hostArguments) = GetLaunchCommand();

        return new(fileName, WindowsCommandLine.Join([.. hostArguments, .. arguments]))
        {
            // The shell is needed for the "runas" verb, which shows the UAC
            // prompt and opens a new console window.
            UseShellExecute = true,
            Verb = "runas",
        };
    }

    private static (string FileName, string[] HostArguments) GetLaunchCommand()
    {
        var processPath = Environment.ProcessPath
                          ?? throw new InvalidOperationException(
                              "The current executable could not be determined.");

        // A framework-dependent run (`dotnet meh.dll`) is relaunched through
        // dotnet with the app's .dll as the first argument.
        var isDotNetHost = string.Equals(
            Path.GetFileNameWithoutExtension(processPath),
            "dotnet",
            StringComparison.OrdinalIgnoreCase);

        return isDotNetHost
            ? (processPath, [Environment.GetCommandLineArgs()[0]])
            : (processPath, []);
    }
}
