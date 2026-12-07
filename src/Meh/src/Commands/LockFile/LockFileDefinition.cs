namespace Meh.Commands.LockFile;

/// <summary>
///     Defines the <c>lock-file</c> command.
/// </summary>
/// <remarks>
///     Holds read handles that deny write and delete sharing, so other
///     processes can't modify, delete, rename or move the files until the
///     locks are released.
/// </remarks>
internal sealed class LockFileDefinition(
        Argument<string[]> pathsArg,
        Option<bool> exclusiveOption,
        Option<string[]> listOption,
        Option<int?> timeoutOption,
        Option<bool> elevateOption,
        Option<bool> requireAdminOption,
        Option<string?> elevatedFromOption,
        IElevationService elevationService,
        LockFileTerminal terminal,
        TimeProvider timeProvider,
        bool isSupportedPlatform)
    : ICommandDefinition
{
    private readonly Argument<string[]> _pathsArg = pathsArg;
    private readonly Option<bool> _exclusiveOption = exclusiveOption;
    private readonly Option<string[]> _listOption = listOption;
    private readonly Option<int?> _timeoutOption = timeoutOption;
    private readonly Option<bool> _elevateOption = elevateOption;
    private readonly Option<bool> _requireAdminOption = requireAdminOption;
    private readonly Option<string?> _elevatedFromOption = elevatedFromOption;
    private readonly IElevationService _elevationService = elevationService;
    private readonly LockFileTerminal _terminal = terminal;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly bool _isSupportedPlatform = isSupportedPlatform;

    /// <inheritdoc />
    public string Name => "lock-file";

    /// <inheritdoc />
    public string Description
        => "Locks files against modification, deletion, renaming and moving until released (Windows only).";
    
    /// <inheritdoc />
    public string[] Aliases => ["lock-files"];

    /// <inheritdoc />
    public Argument[] Arguments => [_pathsArg];

    /// <inheritdoc />
    public Option[] Options =>
    [
        _exclusiveOption,
        _listOption,
        _timeoutOption,
        _elevateOption,
        _requireAdminOption,
        _elevatedFromOption,
    ];

    /// <inheritdoc />
    public async Task<ExitCodes?> ExecuteAsync(
        ParseResult parseResult,
        CancellationToken ct)
    {
        var reporter = new LockFileReporter(_terminal.Output, _terminal.Error);
        var inputs = ReadInputs(parseResult);
        var error = GetInputError(inputs);

        var exitCode = error is null
            ? await ExecuteRequestAsync(parseResult, CreateRequest(parseResult, inputs), reporter, ct)
            : Report(() => reporter.InvalidArguments(error), ExitCodes.InvalidArguments);

        return exitCode;
    }

    /// <summary>
    ///     Reads the positional paths and list files in command-line order.
    /// </summary>
    /// <remarks>
    ///     Token positions are used to keep list files in command-line order
    ///     and to stop treating '-' and '@' prefixes specially after '--'.
    /// </remarks>
    private IReadOnlyList<CommandInput> ReadInputs(
        ParseResult parseResult)
    {
        var positions = parseResult.Tokens
            .Select((token, index) => (token, index))
            .ToDictionary(
                p => p.token,
                p => p.index,
                (IEqualityComparer<Token>)ReferenceEqualityComparer.Instance);
        var doubleDashIndex = positions
            .Where(p => p.Key.Type == TokenType.DoubleDash)
            .Select(p => p.Value)
            .DefaultIfEmpty(int.MaxValue)
            .Min();

        var listFiles = (parseResult.GetResult(_listOption)?.Tokens ?? [])
            .Select(t => new CommandInput(positions[t], InputKind.ListFile, t.Value));
        var positionals = (parseResult.GetResult(_pathsArg)?.Tokens ?? [])
            .Select(t => ClassifyPositional(t.Value, positions[t], positions[t] < doubleDashIndex));

        return [.. listFiles.Concat(positionals).OrderBy(i => i.Index)];
    }

    private static CommandInput ClassifyPositional(
        string value,
        int index,
        bool isBeforeDoubleDash)
    {
        // A zero-or-more argument accepts unrecognised options as values, so
        // they're flagged here and rejected by GetInputError.
        var prefix = isBeforeDoubleDash && value.Length > 1 ? value[0] : '\0';
        var kind = prefix switch
        {
            '-' => InputKind.UnknownOption,
            '@' => InputKind.ListFile,
            _ => InputKind.Path,
        };

        return new(index, kind, kind == InputKind.ListFile ? value[1..] : value);
    }

    private static string? GetInputError(
        IReadOnlyList<CommandInput> inputs)
    {
        var unknownOption = inputs.FirstOrDefault(i => i.Kind == InputKind.UnknownOption);

        return unknownOption is not null
            ? $"Unknown option '{unknownOption.Value}'."
            : inputs.Count == 0
                ? "No files specified."
                : null;
    }

    private LockFileRequest CreateRequest(
        ParseResult parseResult,
        IReadOnlyList<CommandInput> inputs)
    {
        var timeoutSeconds = parseResult.GetValue(_timeoutOption);

        return new(
            ValuesOf(inputs, InputKind.Path),
            ValuesOf(inputs, InputKind.ListFile),
            parseResult.GetValue(_exclusiveOption),
            timeoutSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
            parseResult.GetValue(_elevateOption),
            parseResult.GetValue(_requireAdminOption),
            parseResult.GetValue(_elevatedFromOption));
    }

    private static string[] ValuesOf(
            IReadOnlyList<CommandInput> inputs,
            InputKind kind)
        => [.. inputs.Where(i => i.Kind == kind).Select(i => i.Value)];

    private async Task<ExitCodes> ExecuteRequestAsync(
            ParseResult parseResult,
            LockFileRequest request,
            LockFileReporter reporter,
            CancellationToken ct)
        => GetRunMode(request) switch
        {
            RunMode.Unsupported => Report(reporter.UnsupportedPlatform, ExitCodes.Failure),
            RunMode.ElevatedChild => await RunElevatedChildAsync(request, reporter, ct),
            RunMode.Inline => await RunAsync(request, reporter, ct),
            RunMode.AdminRequired => Report(reporter.AdminRequired, ExitCodes.InsufficientPrivileges),
            _ => await RelaunchElevatedAsync(parseResult, reporter, ct),
        };

    /// <summary>
    ///     Decides how the request runs, in the order the checks must happen.
    /// </summary>
    /// <remarks>
    ///     The elevated child is checked before elevation so it doesn't
    ///     relaunch itself again, since its arguments still include
    ///     <c>--elevate</c>.
    /// </remarks>
    private RunMode GetRunMode(
            LockFileRequest request)
        => request switch
        {
            _ when !_isSupportedPlatform => RunMode.Unsupported,
            { IsElevatedChild: true } => RunMode.ElevatedChild,
            { Elevate: false, RequireAdmin: false } => RunMode.Inline,
            _ when _elevationService.IsElevated => RunMode.Inline,
            { Elevate: false } => RunMode.AdminRequired,
            _ => RunMode.Relaunch,
        };

    private async Task<ExitCodes> RunAsync(
        LockFileRequest request,
        LockFileReporter reporter,
        CancellationToken ct)
    {
        if (_elevationService.IsElevated)
        {
            reporter.RunningElevated();
        }

        var resolution = Resolve(request, reporter);
        var exitCode = resolution.Paths.Count == 0
            ? Report(reporter.NoFilesToLock, ExitCodes.Failure)
            : await LockAndHoldAsync(request, resolution, reporter, ct);

        return exitCode;
    }

    private static PathResolution Resolve(
        LockFileRequest request,
        LockFileReporter reporter)
    {
        var resolution = PathResolver.Resolve(
            request.Paths,
            request.ListFiles,
            Environment.CurrentDirectory);
        foreach (var message in resolution.Skipped)
        {
            reporter.Skipped(message);
        }

        return resolution;
    }

    private async Task<ExitCodes> LockAndHoldAsync(
        LockFileRequest request,
        PathResolution resolution,
        LockFileReporter reporter,
        CancellationToken ct)
    {
        reporter.Locking(resolution.Paths.Count, request.IsExclusive);
        using var locker = FileLocker.Lock(
            resolution.Paths,
            request.IsExclusive,
            reporter.LockResult);

        var exitCode = locker.LockedCount == 0
            ? Report(reporter.NoFilesCouldBeLocked, ExitCodes.Failure)
            : await HoldAsync(request, locker, resolution.Skipped.Count, reporter, ct);

        return exitCode;
    }

    private async Task<ExitCodes> HoldAsync(
        LockFileRequest request,
        FileLocker locker,
        int skippedCount,
        LockFileReporter reporter,
        CancellationToken ct)
    {
        var failedOrSkippedCount = locker.FailedCount + skippedCount;
        reporter.Summary(locker.LockedCount, failedOrSkippedCount);
        reporter.ReleasePrompt(_terminal.IsInputRedirected, request.Timeout);

        await WaitForReleaseAsync(request.Timeout, ct);
        locker.Dispose();
        reporter.Released();

        return failedOrSkippedCount == 0 ? ExitCodes.Success : ExitCodes.Failure;
    }

    private async Task WaitForReleaseAsync(
        TimeSpan? timeout,
        CancellationToken ct)
    {
        // System.CommandLine cancels the token on Ctrl+C and process
        // termination; Ctrl+Break is handled here.
        using var releaseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var breakRegistration = RegisterCtrlBreak(releaseCts);

        await LockReleaseWaiter.WaitAsync(
            _terminal.IsInputRedirected ? null : _terminal.WaitForLineAsync,
            timeout,
            _timeProvider,
            releaseCts.Token);
    }

    /// <summary>
    ///     Cancels <paramref name="cts" /> on Ctrl+Break (SIGQUIT on Windows)
    ///     instead of terminating the process.
    /// </summary>
    private static PosixSignalRegistration? RegisterCtrlBreak(
            CancellationTokenSource cts)
        => OperatingSystem.IsWindows()
            ? PosixSignalRegistration.Create(
                PosixSignal.SIGQUIT,
                context =>
                {
                    context.Cancel = true;
                    cts.Cancel();
                })
            : null;

    private async Task<ExitCodes> RunElevatedChildAsync(
        LockFileRequest request,
        LockFileReporter reporter,
        CancellationToken ct)
    {
        // Relative paths and list files resolve as they would have in the
        // parent.
        var exitCode = TrySetWorkingDirectory(request.ElevatedFrom!, reporter)
            ? await RunAsync(request, reporter, ct)
            : ExitCodes.Failure;

        // Keeps the elevated console window open so its output can be read.
        if (!_terminal.IsInputRedirected)
        {
            reporter.PressAnyKeyToClose();
            _terminal.WaitForKey();
        }

        return exitCode;
    }

    private static bool TrySetWorkingDirectory(
        string directory,
        LockFileReporter reporter)
    {
        var isSet = false;
        try
        {
            Environment.CurrentDirectory = directory;
            isSet = true;
        }
        catch (Exception ex) when (ex is IOException
                                       or UnauthorizedAccessException
                                       or ArgumentException)
        {
            reporter.WorkingDirectoryFailed(directory, ex.Message);
        }

        return isSet;
    }

    private async Task<ExitCodes> RelaunchElevatedAsync(
        ParseResult parseResult,
        LockFileReporter reporter,
        CancellationToken ct)
    {
        var childArguments = WindowsElevationService.BuildChildArguments(
            Environment.GetCommandLineArgs()[1..],
            parseResult.CommandResult.IdentifierToken.Value,
            Environment.CurrentDirectory,
            _elevatedFromOption.Name);
        reporter.RequestingElevation();

        ExitCodes exitCode;
        try
        {
            var result = await _elevationService.RelaunchAsync(
                childArguments,
                reporter.ElevatedChildStarted,
                ct);
            exitCode = ToExitCode(result, reporter);
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C in the parent ends the parent only; the elevated child
            // keeps running and keeps its locks.
            exitCode = ExitCodes.Failure;
        }

        return exitCode;
    }

    private static ExitCodes ToExitCode(
        ElevationResult result,
        LockFileReporter reporter)
        => result.Status switch
        {
            ElevationStatus.Completed => (ExitCodes)result.ExitCode,
            ElevationStatus.Cancelled => Report(
                reporter.ElevationCancelled,
                ExitCodes.InsufficientPrivileges),
            _ => Report(
                () => reporter.ElevationFailed(result.Message ?? "unknown error."),
                ExitCodes.InsufficientPrivileges),
        };

    /// <summary>
    ///     Reports a message and returns the exit code to go with it.
    /// </summary>
    private static ExitCodes Report(
        Action report,
        ExitCodes exitCode)
    {
        report();

        return exitCode;
    }

    /// <summary>
    ///     How a request runs.
    /// </summary>
    private enum RunMode
    {
        Unsupported,
        ElevatedChild,
        Inline,
        AdminRequired,
        Relaunch,
    }

    /// <summary>
    ///     What a command-line input represents.
    /// </summary>
    private enum InputKind
    {
        Path,
        ListFile,
        UnknownOption,
    }

    /// <summary>
    ///     A positional path or list file, with its position on the command
    ///     line.
    /// </summary>
    private sealed record CommandInput(
        int Index,
        InputKind Kind,
        string Value);
}
