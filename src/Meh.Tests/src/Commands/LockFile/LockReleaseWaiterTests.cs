namespace Meh.Tests.Commands.LockFile;

public sealed class LockReleaseWaiterTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task WaitAsync_Timeout()
    {
        var trigger = await LockReleaseWaiter.WaitAsync(
                null,
                TimeSpan.FromMilliseconds(50),
                TimeProvider.System,
                CancellationToken.None)
            .WaitAsync(TestTimeout);

        Assert.Equal(ReleaseTrigger.Timeout, trigger);
    }

    [Fact]
    public async Task WaitAsync_Input()
    {
        var input = new TaskCompletionSource();
        var waiting = LockReleaseWaiter.WaitAsync(
            () => input.Task,
            null,
            TimeProvider.System,
            CancellationToken.None);

        input.SetResult();

        Assert.Equal(ReleaseTrigger.Input, await waiting.WaitAsync(TestTimeout));
    }

    [Fact]
    public async Task WaitAsync_Cancelled()
    {
        using var cts = new CancellationTokenSource();
        var waiting = LockReleaseWaiter.WaitAsync(
            () => new TaskCompletionSource().Task,
            TimeSpan.FromHours(1),
            TimeProvider.System,
            cts.Token);

        await cts.CancelAsync();

        Assert.Equal(ReleaseTrigger.Cancelled, await waiting.WaitAsync(TestTimeout));
    }

    [Fact]
    public async Task WaitAsync_LongTimeout_DoesNotThrow()
    {
        using var cts = new CancellationTokenSource();
        var waiting = LockReleaseWaiter.WaitAsync(
            null,
            TimeSpan.FromSeconds(int.MaxValue),
            TimeProvider.System,
            cts.Token);

        await cts.CancelAsync();

        Assert.Equal(ReleaseTrigger.Cancelled, await waiting.WaitAsync(TestTimeout));
    }
}
