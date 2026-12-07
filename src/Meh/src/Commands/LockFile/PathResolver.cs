namespace Meh.Commands.LockFile;

/// <summary>
///     The outcome of resolving the <c>lock-file</c> inputs.
/// </summary>
/// <param name="Paths">
///     The ordered, de-duplicated absolute file paths.
/// </param>
/// <param name="Skipped">
///     The skip messages, in the order they were produced.
/// </param>
internal sealed record PathResolution(
    IReadOnlyList<string> Paths,
    IReadOnlyList<string> Skipped);

/// <summary>
///     Turns raw paths, wildcards and list files into absolute file paths.
/// </summary>
internal static class PathResolver
{
    private static readonly char[] WildcardChars = ['*', '?'];

    /// <summary>
    ///     Resolves the inputs.
    /// </summary>
    /// <param name="paths">
    ///     The positional paths.
    /// </param>
    /// <param name="listFiles">
    ///     The list files whose entries are resolved after <paramref name="paths" />.
    /// </param>
    /// <param name="baseDirectory">
    ///     The directory relative paths and list files are resolved against.
    /// </param>
    /// <returns>
    ///     The resolved paths and skip messages.
    /// </returns>
    public static PathResolution Resolve(
        IEnumerable<string> paths,
        IEnumerable<string> listFiles,
        string baseDirectory)
    {
        var collector = new ResolutionCollector();

        foreach (var entry in paths)
        {
            collector.Add(entry, ResolveEntry(entry, baseDirectory));
        }

        foreach (var listFile in listFiles)
        {
            AddListFile(listFile, baseDirectory, collector);
        }

        return collector.ToResolution();
    }

    /// <summary>
    ///     Extracts the entries from the lines of a list file.
    /// </summary>
    /// <param name="lines">
    ///     The list file's lines.
    /// </param>
    /// <returns>
    ///     The trimmed and unquoted entries, excluding blank and comment lines.
    /// </returns>
    private static IEnumerable<string> ReadListEntries(
        IEnumerable<string> lines)
        => lines
            .Select(line => line.Trim().Trim('"'))
            .Where(entry => entry.Length > 0 && !entry.StartsWith('#'));

    private static void AddListFile(
        string listFile,
        string baseDirectory,
        ResolutionCollector collector)
    {
        if (TryReadLines(listFile, baseDirectory, out var lines, out var error))
        {
            foreach (var entry in ReadListEntries(lines))
            {
                collector.Add(entry, ResolveEntry(entry, baseDirectory));
            }
        }
        else
        {
            collector.Skip($"List file '{listFile}': {error}");
        }
    }

    private static bool TryReadLines(
        string listFile,
        string baseDirectory,
        [NotNullWhen(true)] out string[]? lines,
        out string? error)
    {
        lines = null;
        error = null;
        try
        {
            lines = File.ReadAllLines(Path.GetFullPath(listFile, baseDirectory));
        }
        catch (Exception ex) when (IsPathException(ex))
        {
            error = ex.Message;
        }

        return lines is not null;
    }

    private static EntryResolution ResolveEntry(
        string input,
        string baseDirectory)
    {
        EntryResolution resolution;
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(input);
            resolution = Path.GetFileName(expanded).IndexOfAny(WildcardChars) >= 0
                ? ResolveWildcard(expanded, baseDirectory)
                : ResolveLiteral(input, expanded, baseDirectory);
        }
        catch (Exception ex) when (IsPathException(ex))
        {
            resolution = EntryResolution.Skip(ex.Message);
        }

        return resolution;
    }

    private static EntryResolution ResolveWildcard(
        string expanded,
        string baseDirectory)
    {
        var directory = GetWildcardDirectory(expanded, baseDirectory);

        // Directory.GetFiles(string, string) uses Win32 matching and, unlike
        // EnumerationOptions' defaults, includes hidden and system files.
        var files = Directory.Exists(directory)
            ? Directory.GetFiles(directory, Path.GetFileName(expanded))
            : null;

        return files switch
        {
            null => EntryResolution.Skip("directory not found"),
            [] => EntryResolution.Skip("no matching files"),
            _ => EntryResolution.Found([.. files.Order(StringComparer.OrdinalIgnoreCase)]),
        };
    }

    private static string GetWildcardDirectory(
        string expanded,
        string baseDirectory)
    {
        var directoryPart = Path.GetDirectoryName(expanded);

        return string.IsNullOrEmpty(directoryPart)
            ? baseDirectory
            : Path.GetFullPath(directoryPart, baseDirectory);
    }

    private static EntryResolution ResolveLiteral(
        string input,
        string expanded,
        string baseDirectory)
    {
        var fullPath = Path.GetFullPath(expanded, baseDirectory);

        return Directory.Exists(fullPath)
            ? EntryResolution.Skip(
                $"is a directory (use a wildcard such as '{input}{Path.DirectorySeparatorChar}*')")
            : File.Exists(fullPath)
                ? EntryResolution.Found([fullPath])
                : EntryResolution.Skip("file not found");
    }

    private static bool IsPathException(
        Exception ex)
        => ex is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException;

    /// <summary>
    ///     The outcome of resolving a single input entry.
    /// </summary>
    private sealed record EntryResolution(
        IReadOnlyList<string> Paths,
        string? SkipReason)
    {
        public static EntryResolution Found(
            IReadOnlyList<string> paths)
            => new(paths, null);

        public static EntryResolution Skip(
            string reason)
            => new([], reason);
    }

    /// <summary>
    ///     Accumulates the resolved paths, in order and without duplicates,
    ///     along with the skip messages.
    /// </summary>
    private sealed class ResolutionCollector
    {
        private readonly List<string> _paths = [];
        private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _skipped = [];

        public void Add(
            string input,
            EntryResolution resolution)
        {
            if (resolution.SkipReason is { } reason)
            {
                Skip($"{input}: {reason}");
            }

            foreach (var path in resolution.Paths)
            {
                if (_seen.Add(path))
                {
                    _paths.Add(path);
                }
            }
        }

        public void Skip(
            string message)
            => _skipped.Add(message);

        public PathResolution ToResolution()
            => new(_paths, _skipped);
    }
}
