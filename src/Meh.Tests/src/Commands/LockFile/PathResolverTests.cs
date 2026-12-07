namespace Meh.Tests.Commands.LockFile;

public sealed class PathResolverTests
    : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly string _a;
    private readonly string _b;

    public PathResolverTests()
    {
        _a = _temp.CreateFile("a.txt", DateTime.UtcNow).FullName;
        _b = _temp.CreateFile("b.txt", DateTime.UtcNow).FullName;
    }

    private string Dir => _temp.Info.FullName;

    [Fact]
    public void Resolve_RelativeLiteral_AgainstBaseDirectory()
    {
        var result = PathResolver.Resolve(["a.txt"], [], Dir);

        Assert.Equal([_a], result.Paths);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Resolve_Wildcard_MatchesFilesInDirectory()
    {
        _temp.CreateFile("sub/c.txt", DateTime.UtcNow);
        _temp.CreateFile("d.log", DateTime.UtcNow);

        var result = PathResolver.Resolve([Path.Combine(Dir, "*.txt")], [], Dir);

        Assert.Equal([_a, _b], result.Paths);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Resolve_Wildcard_WithoutDirectory_UsesBaseDirectory()
    {
        var result = PathResolver.Resolve(["?.txt"], [], Dir);

        Assert.Equal([_a, _b], result.Paths);
    }

    [Fact]
    public void Resolve_Wildcard_NoMatches_Skips()
    {
        var result = PathResolver.Resolve(["*.log"], [], Dir);

        Assert.Empty(result.Paths);
        Assert.Equal(["*.log: no matching files"], result.Skipped);
    }

    [Fact]
    public void Resolve_Wildcard_MissingDirectory_Skips()
    {
        var input = Path.Combine("missing", "*.txt");

        var result = PathResolver.Resolve([input], [], Dir);

        Assert.Equal([$"{input}: directory not found"], result.Skipped);
    }

    [Fact]
    public void Resolve_MissingFile_Skips()
    {
        var result = PathResolver.Resolve(["a.txt", "missing.txt"], [], Dir);

        Assert.Equal([_a], result.Paths);
        Assert.Equal(["missing.txt: file not found"], result.Skipped);
    }

    [Fact]
    public void Resolve_Directory_SkipsWithHint()
    {
        var result = PathResolver.Resolve([Dir], [], Dir);

        Assert.Empty(result.Paths);
        Assert.Equal(
            [$"{Dir}: is a directory (use a wildcard such as '{Dir}{Path.DirectorySeparatorChar}*')"],
            result.Skipped);
    }

    [Fact]
    public void Resolve_Duplicates_KeepFirstOccurrence()
    {
        var result = PathResolver.Resolve(["b.txt", "*.txt", _b], [], Dir);

        Assert.Equal([_b, _a], result.Paths);
    }

    [WindowsFact]
    public void Resolve_Duplicates_ComparedCaseInsensitively()
    {
        var result = PathResolver.Resolve(["a.txt", "A.TXT"], [], Dir);

        Assert.Single(result.Paths);
    }

    [Fact]
    public void Resolve_ExpandsEnvironmentVariables()
    {
        const string variable = "MEH_TESTS_LOCK_FILE_DIR";
        Environment.SetEnvironmentVariable(variable, Dir);
        try
        {
            var input = Path.Combine($"%{variable}%", "a.txt");

            var result = PathResolver.Resolve([input, "%MEH_TESTS_UNKNOWN%"], [], Dir);

            Assert.Equal([_a], result.Paths);
            // Unknown variables are left as they are, and the message uses
            // the input as given.
            Assert.Equal(["%MEH_TESTS_UNKNOWN%: file not found"], result.Skipped);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Fact]
    public void Resolve_ListFile_IgnoresCommentsAndBlankLines_AndUnquotes()
    {
        var listFile = Path.Combine(Dir, "list.txt");
        File.WriteAllLines(
            listFile,
            ["# a comment", "", "   ", $"  \"{_b}\"  ", "  # indented comment", "a.txt"]);

        var result = PathResolver.Resolve([], ["list.txt"], Dir);

        Assert.Equal([_b, _a], result.Paths);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Resolve_PositionalPaths_BeforeListFiles()
    {
        var listFile = Path.Combine(Dir, "list.txt");
        File.WriteAllLines(listFile, ["a.txt"]);

        var result = PathResolver.Resolve(["b.txt"], [listFile], Dir);

        Assert.Equal([_b, _a], result.Paths);
    }

    [Fact]
    public void Resolve_UnreadableListFile_Skips_AndContinues()
    {
        var result = PathResolver.Resolve(["a.txt"], ["missing-list.txt"], Dir);

        Assert.Equal([_a], result.Paths);
        var message = Assert.Single(result.Skipped);
        Assert.StartsWith("List file 'missing-list.txt': ", message);
    }

    [Fact]
    public void Resolve_ListFileEntries_AreNotListFiles()
    {
        File.WriteAllLines(Path.Combine(Dir, "list.txt"), ["@other.txt"]);

        var result = PathResolver.Resolve([], ["list.txt"], Dir);

        Assert.Equal(["@other.txt: file not found"], result.Skipped);
    }

    /// <inheritdoc />
    public void Dispose() => _temp.Dispose();
}
