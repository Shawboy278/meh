namespace Meh.Tests.Commands.LockFile;

/// <summary>
///     Integration tests for the Win32 sharing semantics (spec §11, 1–4, 9, 13).
/// </summary>
public sealed class FileLockerTests
    : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly string _a;
    private readonly string _b;

    public FileLockerTests()
    {
        _a = _temp.CreateFile("a.txt", DateTime.UtcNow).FullName;
        _b = _temp.CreateFile("b.txt", DateTime.UtcNow).FullName;
    }

    [WindowsFact]
    public void Lock_Default_BlocksWrite()
    {
        using var locker = FileLocker.Lock([_a], isExclusive: false);

        Assert.Throws<IOException>(() => File.AppendAllText(_a, "x"));
    }

    [WindowsFact]
    public void Lock_Default_AllowsRead()
    {
        using var locker = FileLocker.Lock([_a], isExclusive: false);

        Assert.Equal(string.Empty, File.ReadAllText(_a));
    }

    [WindowsFact]
    public void Lock_Default_BlocksDeleteAndRename()
    {
        using var locker = FileLocker.Lock([_a], isExclusive: false);

        Assert.Throws<IOException>(() => File.Delete(_a));
        Assert.Throws<IOException>(() => File.Move(_a, _a + ".moved"));
    }

    [WindowsFact]
    public void Lock_Exclusive_BlocksRead()
    {
        using var locker = FileLocker.Lock([_a], isExclusive: true);

        Assert.Throws<IOException>(() => File.ReadAllText(_a));
    }

    [WindowsFact]
    public void Lock_FileOpenForWriting_Fails()
    {
        using var writer = new FileStream(_a, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        var results = new List<FileLockResult>();

        using var locker = FileLocker.Lock([_a], isExclusive: false, results.Add);

        Assert.Equal(0, locker.LockedCount);
        Assert.Equal(1, locker.FailedCount);
        Assert.Equal(FileLockStatus.Failed, Assert.Single(results).Status);
    }

    [WindowsFact]
    public void Dispose_ReleasesLocks()
    {
        var locker = FileLocker.Lock([_a, _b], isExclusive: false);
        Assert.Equal(2, locker.LockedCount);

        locker.Dispose();

        File.Delete(_b);
        Assert.False(File.Exists(_b));
    }

    [Fact]
    public void Lock_MissingFile_ReportsFailure_AndContinues()
    {
        var missing = Path.Combine(_temp.Info.FullName, "missing.txt");
        var results = new List<FileLockResult>();

        using var locker = FileLocker.Lock([missing, _a], isExclusive: false, results.Add);

        Assert.Equal(1, locker.LockedCount);
        Assert.Equal(1, locker.FailedCount);
        Assert.Equal(
            [FileLockStatus.Failed, FileLockStatus.Locked],
            results.Select(r => r.Status));
    }

    /// <inheritdoc />
    public void Dispose() => _temp.Dispose();
}
