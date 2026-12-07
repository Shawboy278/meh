namespace Meh.Tests.Commands.LockFile;

public sealed class LockFileDefinitionTests
    : IDisposable
{
    private static readonly ParserConfiguration ParserConfiguration = new()
    {
        ResponseFileTokenReplacer = null,
    };

    private readonly TempDirectory _temp = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeElevationService _elevation = new();
    private readonly string _a;

    public LockFileDefinitionTests()
    {
        _a = _temp.CreateFile("a.txt", DateTime.UtcNow).FullName;
    }

    [Fact]
    public void Parse_AllOptions()
    {
        var result = CreateCommand().Parse(
            [_a, "-x", "-l", "list.txt", "-t", "5", "-e", "--require-admin"],
            ParserConfiguration);

        Assert.Empty(result.Errors);
        Assert.True(result.GetValue<bool>("--exclusive"));
        Assert.Equal(["list.txt"], result.GetValue<string[]>("--list")!);
        Assert.Equal(5, result.GetValue<int?>("--timeout"));
        Assert.True(result.GetValue<bool>("--elevate"));
        Assert.True(result.GetValue<bool>("--require-admin"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    public void Parse_InvalidTimeout_Errors(
        string timeout)
    {
        var result = CreateCommand().Parse(["-t", timeout, _a], ParserConfiguration);

        var error = Assert.Single(result.Errors);
        Assert.Equal($"-t expects a positive number of seconds, got '{timeout}'.", error.Message);
    }

    [Fact]
    public async Task Invoke_NoFiles_InvalidArguments()
    {
        var exitCode = await InvokeAsync();

        Assert.Equal((int)ExitCodes.InvalidArguments, exitCode);
        Assert.StartsWith("Error: No files specified.", _error.ToString());
    }

    [Fact]
    public async Task Invoke_UnknownOption_InvalidArguments()
    {
        var exitCode = await InvokeAsync("--bogus", _a);

        Assert.Equal((int)ExitCodes.InvalidArguments, exitCode);
        Assert.StartsWith("Error: Unknown option '--bogus'.", _error.ToString());
    }

    [Fact]
    public async Task Invoke_AfterDoubleDash_DashAndAtArePaths()
    {
        var exitCode = await InvokeAsync("-t", "1", "--", "-x", "@list");

        Assert.Equal((int)ExitCodes.Failure, exitCode);
        Assert.Contains("[SKIP]   -x: file not found", _error.ToString());
        Assert.Contains("[SKIP]   @list: file not found", _error.ToString());
    }

    [Fact]
    public async Task Invoke_AtFile_IsListFile()
    {
        var listFile = Path.Combine(_temp.Info.FullName, "list.txt");
        File.WriteAllLines(listFile, [_a]);

        var exitCode = await InvokeAsync("-t", "1", $"@{listFile}");

        Assert.Equal((int)ExitCodes.Success, exitCode);
        Assert.Contains($"  [LOCKED] {_a}", _output.ToString());
    }

    [Fact]
    public async Task Invoke_LocksUntilTimeout()
    {
        var exitCode = await InvokeAsync("-t", "1", _a);

        Assert.Equal((int)ExitCodes.Success, exitCode);
        var nl = Environment.NewLine;
        Assert.Equal(
            $"Locking 1 file(s) (read-only sharing)...{nl}"
            + $"  [LOCKED] {_a}{nl}"
            + nl
            + $"1 file(s) locked, 0 failed/skipped.{nl}"
            + $"Locks will be released in 00:00:01 or on Ctrl+C.{nl}"
            + $"All locks released.{nl}",
            _output.ToString());
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public async Task Invoke_SkippedFile_Fails_AfterRelease()
    {
        var exitCode = await InvokeAsync("-t", "1", _a, "missing.txt");

        Assert.Equal((int)ExitCodes.Failure, exitCode);
        Assert.Contains("  [SKIP]   missing.txt: file not found", _error.ToString());
        Assert.Contains("1 file(s) locked, 1 failed/skipped.", _output.ToString());
        Assert.Contains("All locks released.", _output.ToString());
    }

    [Fact]
    public async Task Invoke_NothingResolved_Fails()
    {
        var exitCode = await InvokeAsync(_temp.Info.FullName);

        Assert.Equal((int)ExitCodes.Failure, exitCode);
        Assert.Contains("is a directory", _error.ToString());
        Assert.EndsWith($"No files to lock.{Environment.NewLine}", _error.ToString());
    }

    [Fact]
    public async Task Invoke_UnsupportedPlatform_Fails()
    {
        var exitCode = await InvokeAsync(CreateCommand(isSupportedPlatform: false), _a);

        Assert.Equal((int)ExitCodes.Failure, exitCode);
        Assert.Contains("only supported on Windows", _error.ToString());
    }

    [Fact]
    public async Task Invoke_RequireAdmin_NotElevated_InsufficientPrivileges()
    {
        var exitCode = await InvokeAsync("--require-admin", _a);

        Assert.Equal((int)ExitCodes.InsufficientPrivileges, exitCode);
        Assert.StartsWith("Error: administrator privileges are required.", _error.ToString());
        Assert.DoesNotContain("[LOCKED]", _output.ToString());
    }

    [Fact]
    public async Task Invoke_Elevate_AlreadyElevated_RunsInline()
    {
        _elevation.IsElevated = true;

        var exitCode = await InvokeAsync("--elevate", "-t", "1", _a);

        Assert.Equal((int)ExitCodes.Success, exitCode);
        Assert.False(_elevation.WasRelaunched);
        Assert.StartsWith("Running with administrator privileges.", _output.ToString());
    }

    [Fact]
    public async Task Invoke_Elevate_ExitsWithChildCode()
    {
        _elevation.Result = new(ElevationStatus.Completed, ExitCode: 1);

        var exitCode = await InvokeAsync("--elevate", _a);

        Assert.Equal(1, exitCode);
        Assert.True(_elevation.WasRelaunched);
        Assert.Contains("Requesting administrator privileges...", _output.ToString());
        Assert.Contains("running elevated in a new window", _output.ToString());
    }

    [Fact]
    public async Task Invoke_Elevate_Cancelled_InsufficientPrivileges()
    {
        _elevation.Result = new(ElevationStatus.Cancelled);

        var exitCode = await InvokeAsync("--elevate", _a);

        Assert.Equal((int)ExitCodes.InsufficientPrivileges, exitCode);
        Assert.StartsWith("Error: elevation was cancelled.", _error.ToString());
    }

    [Fact]
    public async Task Invoke_Elevate_Failed_InsufficientPrivileges()
    {
        _elevation.Result = new(ElevationStatus.Failed, Message: "boom");

        var exitCode = await InvokeAsync("--elevate", _a);

        Assert.Equal((int)ExitCodes.InsufficientPrivileges, exitCode);
        Assert.StartsWith("Error: could not elevate: boom", _error.ToString());
    }

    [Fact]
    public async Task Invoke_Help_ShowsUsage_WithoutInternalOption()
    {
        var help = new StringWriter();

        // The help option is added by the root command.
        var rootCommand = new RootCommand { CreateCommand() };

        var exitCode = await rootCommand
            .Parse(["lock-file", "--help"], ParserConfiguration)
            .InvokeAsync(new() { Output = help });

        Assert.Equal(0, exitCode);
        Assert.Contains("--exclusive", help.ToString());
        Assert.Contains("--timeout <seconds>", help.ToString());
        Assert.DoesNotContain("--elevated-from", help.ToString());
    }

    [Fact]
    public void Command_IsListed_OnUnsupportedPlatform()
    {
        var command = CreateCommand(isSupportedPlatform: false);

        Assert.False(command.Hidden);
        Assert.EndsWith("(Windows only).", command.Description);
    }

    [Fact]
    public void ElevatedFrom_IsHidden()
    {
        var option = CreateCommand().Options.Single(o => o.Name == "--elevated-from");

        Assert.True(option.Hidden);
    }

    /// <inheritdoc />
    public void Dispose() => _temp.Dispose();

    private Command CreateCommand(
        bool isSupportedPlatform = true)
    {
        var terminal = new LockFileTerminal(
            _output,
            _error,
            IsInputRedirected: true,
            () => new TaskCompletionSource().Task,
            () => { });

        return LockFileDefinitionFactory.Create(
                _elevation,
                terminal,
                TimeProvider.System,
                isSupportedPlatform)
            .ToCommand();
    }

    private Task<int> InvokeAsync(
        params string[] args)
        => InvokeAsync(CreateCommand(), args);

    private static Task<int> InvokeAsync(
        Command command,
        params string[] args)
        => command.Parse(args, ParserConfiguration)
            .InvokeAsync();

    private sealed class FakeElevationService
        : IElevationService
    {
        public bool IsElevated { get; set; }

        public ElevationResult Result { get; set; } = new(ElevationStatus.Completed);

        public bool WasRelaunched { get; private set; }

        public Task<ElevationResult> RelaunchAsync(
            IReadOnlyList<string> arguments,
            Action onStarted,
            CancellationToken ct)
        {
            WasRelaunched = true;
            if (Result.Status == ElevationStatus.Completed)
            {
                onStarted();
            }

            return Task.FromResult(Result);
        }
    }
}
