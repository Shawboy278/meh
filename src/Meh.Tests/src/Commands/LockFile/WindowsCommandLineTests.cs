namespace Meh.Tests.Commands.LockFile;

public sealed class WindowsCommandLineTests
{
    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData(@"C:\dir\a.txt", @"C:\dir\a.txt")]
    [InlineData("", "\"\"")]
    [InlineData("has space", "\"has space\"")]
    [InlineData("tab\there", "\"tab\there\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\My Dir\", "\"C:\\My Dir\\\\\"")]
    [InlineData("a\\\"b", "\"a\\\\\\\"b\"")]
    [InlineData(@"no\space\", @"no\space\")]
    public void Quote(
        string argument,
        string expected)
    {
        Assert.Equal(expected, WindowsCommandLine.Quote(argument));
    }

    [Fact]
    public void Join_QuotesEachArgument()
    {
        var commandLine = WindowsCommandLine.Join(
            ["lock-file", "--elevated-from", @"C:\My Dir\", "a.txt"]);

        Assert.Equal("lock-file --elevated-from \"C:\\My Dir\\\\\" a.txt", commandLine);
    }

    [Fact]
    public void BuildChildArguments_InsertsAfterCommand()
    {
        var args = WindowsElevationService.BuildChildArguments(
            ["--global", "lock-file", "--elevate", "a.txt"],
            "lock-file",
            @"C:\work",
            "--elevated-from");

        Assert.Equal(
            ["--global", "lock-file", "--elevated-from", @"C:\work", "--elevate", "a.txt"],
            args);
    }

    [Fact]
    public void BuildChildArguments_PrependsCommand_WhenNotFound()
    {
        var args = WindowsElevationService.BuildChildArguments(
            ["--elevate", "a.txt"],
            "lock-file",
            @"C:\work",
            "--elevated-from");

        Assert.Equal(
            ["lock-file", "--elevated-from", @"C:\work", "--elevate", "a.txt"],
            args);
    }
}
