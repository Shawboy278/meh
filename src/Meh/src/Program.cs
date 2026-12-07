namespace Meh;

/// <summary>
///     Contains the entry method for the app.
/// </summary>
public static class Program
{
    /// <summary>
    ///     The initial point of execution for the app.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    public static async Task<int> Main(
        string[] args)
    {   
        var serviceProvider = ServiceProviderFactory.Create();
        var rootCommand = serviceProvider.GetRequiredService<RootCommand>();

        // Response files are disabled so '@<file>' arguments reach commands
        // as is (e.g. lock-file treats them as list files).
        var parserConfiguration = new ParserConfiguration
        {
            ResponseFileTokenReplacer = null,
        };

        return await rootCommand.Parse(args, parserConfiguration)
            .InvokeAsync();
    }
}
