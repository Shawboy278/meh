namespace Meh.Commands.LockFile;

/// <summary>
///     Creates new instances of <see cref="LockFileDefinition" />.
/// </summary>
internal sealed class LockFileDefinitionFactory
    : ICommandDefinitionFactory<LockFileDefinition>
{
    /// <summary>
    ///     The internal option added when relaunching elevated.
    /// </summary>
    private const string ElevatedFromOptionName = "--elevated-from";

    /// <inheritdoc />
    public LockFileDefinition Create()
        => Create(
            new WindowsElevationService(),
            LockFileTerminal.Create(),
            TimeProvider.System,
            OperatingSystem.IsWindows());

    /// <summary>
    ///     Creates a new <see cref="LockFileDefinition" /> with the given
    ///     dependencies.
    /// </summary>
    internal static LockFileDefinition Create(
        IElevationService elevationService,
        LockFileTerminal terminal,
        TimeProvider timeProvider,
        bool isSupportedPlatform)
    {
        var pathsArg = new Argument<string[]>("paths")
        {
            Description = "The files to lock. Accepts wildcards in the file name "
                          + "(e.g. 'dir\\*.txt') and '@<file>' for a list file.",
            Arity = ArgumentArity.ZeroOrMore,
        };

        var exclusiveOption = new Option<bool>("--exclusive", "-x")
        {
            Description = "Also prevents other processes from reading the files.",
        };

        var listOption = new Option<string[]>("--list", "-l")
        {
            Description = "A file listing the paths to lock, one per line. Repeatable.",
            HelpName = "file",
        };

        var timeoutOption = new Option<int?>("--timeout", "-t")
        {
            Description = "Releases the locks automatically after this many seconds.",
            HelpName = "seconds",
            CustomParser = ParseTimeout,
        };

        var elevateOption = new Option<bool>("--elevate", "-e")
        {
            Description = "Relaunches with administrator privileges (UAC) if needed.",
        };

        var requireAdminOption = new Option<bool>("--require-admin")
        {
            Description = "Fails if not running with administrator privileges.",
        };

        var elevatedFromOption = new Option<string?>(ElevatedFromOptionName)
        {
            Description = "Internal: the working directory of the non-elevated parent.",
            Hidden = true,
        };

        return new(
            pathsArg,
            exclusiveOption,
            listOption,
            timeoutOption,
            elevateOption,
            requireAdminOption,
            elevatedFromOption,
            elevationService,
            terminal,
            timeProvider,
            isSupportedPlatform);
    }

    private static int? ParseTimeout(
        ArgumentResult result)
    {
        var value = result.Tokens.Count > 0 ? result.Tokens[^1].Value : string.Empty;
        var isValid = int.TryParse(
                          value,
                          NumberStyles.None,
                          CultureInfo.InvariantCulture,
                          out var seconds)
                      && seconds > 0;
        if (!isValid)
        {
            var optionName = (result.Parent as OptionResult)?.IdentifierToken?.Value
                             ?? "--timeout";
            result.AddError($"{optionName} expects a positive number of seconds, got '{value}'.");
        }

        return isValid ? seconds : null;
    }
}
