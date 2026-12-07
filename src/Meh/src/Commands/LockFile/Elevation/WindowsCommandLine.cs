namespace Meh.Commands.LockFile;

using System.Text;

/// <summary>
///     Builds Windows command lines that <c>CommandLineToArgvW</c> parses back
///     into the original arguments.
/// </summary>
internal static class WindowsCommandLine
{
    private static readonly char[] CharsRequiringQuotes = [' ', '\t', '"'];

    /// <summary>
    ///     Joins and quotes the arguments into a single command line.
    /// </summary>
    /// <param name="arguments">
    ///     The arguments.
    /// </param>
    /// <returns>
    ///     The command line.
    /// </returns>
    public static string Join(
            IEnumerable<string> arguments)
        => string.Join(' ', arguments.Select(Quote));

    /// <summary>
    ///     Quotes a single argument, if needed.
    /// </summary>
    /// <param name="argument">
    ///     The argument.
    /// </param>
    /// <returns>
    ///     The argument, wrapped in quotes and escaped when it is empty or
    ///     contains a space, tab or <c>"</c>.
    /// </returns>
    public static string Quote(
            string argument)
        => argument.Length == 0 || argument.IndexOfAny(CharsRequiringQuotes) >= 0
            ? QuoteAndEscape(argument)
            : argument;

    private static string QuoteAndEscape(
        string argument)
    {
        var builder = new StringBuilder(argument.Length + 2).Append('"');
        var pendingBackslashes = 0;
        foreach (var c in argument)
        {
            pendingBackslashes = AppendEscaped(builder, c, pendingBackslashes);
        }

        // Backslashes before the closing quote are doubled.
        return builder
            .Append('\\', pendingBackslashes * 2)
            .Append('"')
            .ToString();
    }

    /// <summary>
    ///     Appends a character, escaping it and any backslashes before it.
    /// </summary>
    /// <returns>
    ///     The number of backslashes still to be appended. They're held back
    ///     until it's known whether a quote follows them.
    /// </returns>
    private static int AppendEscaped(
        StringBuilder builder,
        char c,
        int pendingBackslashes)
    {
        if (c == '"')
        {
            // Backslashes before a quote are doubled, plus one to escape the
            // quote itself.
            builder.Append('\\', (pendingBackslashes * 2) + 1).Append('"');
        }
        else if (c != '\\')
        {
            builder.Append('\\', pendingBackslashes).Append(c);
        }

        return c == '\\' ? pendingBackslashes + 1 : 0;
    }
}
