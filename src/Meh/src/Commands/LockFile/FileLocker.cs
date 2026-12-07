namespace Meh.Commands.LockFile;

using Microsoft.Win32.SafeHandles;

/// <summary>
///     The status of a file processed by the <c>lock-file</c> command.
/// </summary>
internal enum FileLockStatus
{
    /// <summary>
    ///     The file is locked.
    /// </summary>
    Locked,

    /// <summary>
    ///     The file could not be locked.
    /// </summary>
    Failed,
}

/// <summary>
///     The outcome of locking a single file.
/// </summary>
/// <param name="Path">
///     The file's absolute path.
/// </param>
/// <param name="Status">
///     Indicates if the file was locked.
/// </param>
/// <param name="Message">
///     Why the file could not be locked, if it failed.
/// </param>
internal sealed record FileLockResult(
    string Path,
    FileLockStatus Status,
    string? Message = null);

/// <summary>
///     Holds open handles that prevent other processes from modifying, deleting,
///     renaming or moving files.
/// </summary>
/// <remarks>
///     The handles are opened for reading and never share write or delete
///     access. Disposing the instance releases every lock.
/// </remarks>
internal sealed class FileLocker
    : IDisposable
{
    private readonly List<SafeFileHandle> _handles = [];

    private FileLocker()
    {
    }

    /// <summary>
    ///     The number of files that are locked.
    /// </summary>
    public int LockedCount => _handles.Count;

    /// <summary>
    ///     The number of files that could not be locked.
    /// </summary>
    public int FailedCount { get; private set; }

    /// <summary>
    ///     Locks the files.
    /// </summary>
    /// <param name="paths">
    ///     The absolute paths of the files to lock, in the order to lock them.
    /// </param>
    /// <param name="isExclusive">
    ///     <c>true</c> to stop other processes from reading the files too.
    /// </param>
    /// <param name="onResult">
    ///     Invoked as each file is processed.
    /// </param>
    /// <returns>
    ///     The <see cref="FileLocker" /> holding the locks.
    /// </returns>
    public static FileLocker Lock(
        IEnumerable<string> paths,
        bool isExclusive,
        Action<FileLockResult>? onResult = null)
    {
        // FileShare.Write and FileShare.Delete are never granted; withholding
        // delete sharing is what blocks deletes, renames and moves.
        var share = isExclusive ? FileShare.None : FileShare.Read;
        var locker = new FileLocker();

        foreach (var path in paths)
        {
            var result = locker.TryLock(path, share);
            onResult?.Invoke(result);
        }

        return locker;
    }

    /// <summary>
    ///     Releases every lock.
    /// </summary>
    public void Dispose()
    {
        foreach (var handle in _handles)
        {
            handle.Dispose();
        }

        _handles.Clear();
    }

    private FileLockResult TryLock(
        string path,
        FileShare share)
    {
        FileLockResult result;
        try
        {
            _handles.Add(File.OpenHandle(path, FileMode.Open, FileAccess.Read, share));
            result = new(path, FileLockStatus.Locked);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            FailedCount++;
            result = new(path, FileLockStatus.Failed, ex.Message);
        }

        return result;
    }
}
