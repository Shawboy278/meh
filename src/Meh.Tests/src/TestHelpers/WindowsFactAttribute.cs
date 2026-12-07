namespace Meh.Tests.TestHelpers;

/// <summary>
///     A <see cref="FactAttribute" /> that only runs on Windows.
/// </summary>
/// <remarks>
///     Used for tests relying on Win32 file-sharing semantics.
/// </remarks>
public sealed class WindowsFactAttribute
    : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows.";
        }
    }
}
