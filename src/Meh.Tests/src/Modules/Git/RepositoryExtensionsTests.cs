namespace Meh.Tests.Modules.Git;

using LibGit2Sharp;

using Meh.Modules.Git;

using GitCommands = LibGit2Sharp.Commands;

public sealed class RepositoryExtensionsTests
    : IDisposable
{
    private const string OriginFile = "src/Foo.cs";
    private const string TargetFile = "moved/Foo.cs";
    private const string Content = "staged content";

    private static readonly Signature Author = new("Test", "test@example.com", DateTimeOffset.UnixEpoch);

    private readonly TempDirectory _temp = new();
    private readonly Repository _repos;

    public RepositoryExtensionsTests()
    {
        _repos = new Repository(Repository.Init(_temp.Info.FullName));
    }

    [Fact]
    public void RestoreFile_RestoresStagedFile_NotYetCommitted()
    {
        CommitFile("README.md", "readme");
        StageFile(OriginFile, Content);
        DeleteFile(OriginFile);

        _repos.RestoreFile(OriginFile);

        Assert.Equal(Content, ReadFile(OriginFile));
        Assert.Equal(FileStatus.NewInIndex, _repos.RetrieveStatus(OriginFile));
    }

    [Fact]
    public void RestoreFile_RestoresStagedFile_WhenRepositoryHasNoCommits()
    {
        StageFile(OriginFile, Content);
        DeleteFile(OriginFile);

        _repos.RestoreFile(OriginFile);

        Assert.Equal(Content, ReadFile(OriginFile));
    }

    [Fact]
    public void RestoreFile_AllowsMove_OfStagedFile_NotYetCommitted()
    {
        CommitFile("README.md", "readme");
        StageFile(OriginFile, Content);
        DeleteFile(OriginFile);
        Directory.CreateDirectory(Path.GetDirectoryName(FullPath(TargetFile))!);

        _repos.RestoreFile(OriginFile);
        GitCommands.Move(_repos, OriginFile, TargetFile);

        Assert.Equal(FileStatus.Nonexistent, _repos.RetrieveStatus(OriginFile));
        Assert.Equal(FileStatus.NewInIndex, _repos.RetrieveStatus(TargetFile));
    }

    [Fact]
    public void RestoreFile_RestoresCommittedFile()
    {
        CommitFile(OriginFile, Content);
        DeleteFile(OriginFile);

        _repos.RestoreFile(OriginFile);

        Assert.Equal(Content, ReadFile(OriginFile));
        Assert.Equal(FileStatus.Unaltered, _repos.RetrieveStatus(OriginFile));
    }

    [Fact]
    public void RestoreFile_Throws_WhenFileIsNotTracked()
    {
        CommitFile("README.md", "readme");

        Assert.Throws<FileNotFoundException>(() => _repos.RestoreFile(OriginFile));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _repos.Dispose();
        _temp.Dispose();
    }

    private string FullPath(
        string file)
        => Path.Combine(_temp.Info.FullName, file);

    private string ReadFile(
        string file)
        => File.ReadAllText(FullPath(file));

    private void DeleteFile(
        string file)
        => File.Delete(FullPath(file));

    private void StageFile(
        string file,
        string content)
    {
        var fullPath = FullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
        GitCommands.Stage(_repos, file);
    }

    private void CommitFile(
        string file,
        string content)
    {
        StageFile(file, content);
        _repos.Commit($"Add {file}", Author, Author);
    }
}
