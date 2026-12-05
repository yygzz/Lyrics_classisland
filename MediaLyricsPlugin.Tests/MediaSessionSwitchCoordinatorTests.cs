using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaSessionSwitchCoordinatorTests
{
    [Fact]
    public async Task ExecuteAsync_IgnoresStaleSwitch()
    {
        var coordinator = new MediaSessionSwitchCoordinator();
        var staleGeneration = coordinator.BeginSwitch();
        var currentGeneration = coordinator.BeginSwitch();
        var staleOperationCalled = false;

        var staleRan = await coordinator.ExecuteAsync(staleGeneration, () =>
        {
            staleOperationCalled = true;
            return Task.CompletedTask;
        }, CancellationToken.None);
        var currentRan = await coordinator.ExecuteAsync(currentGeneration, () => Task.CompletedTask, CancellationToken.None);

        Assert.False(staleRan);
        Assert.False(staleOperationCalled);
        Assert.True(currentRan);
    }

    [Fact]
    public async Task ExecuteAsync_SerializesConcurrentSwitches()
    {
        var coordinator = new MediaSessionSwitchCoordinator();
        var generation = coordinator.BeginSwitch();
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstFinished = false;

        var first = coordinator.ExecuteAsync(generation, async () =>
        {
            await releaseFirst.Task;
            firstFinished = true;
        }, CancellationToken.None);
        var second = coordinator.ExecuteAsync(generation, () => Task.CompletedTask, CancellationToken.None);

        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);
        releaseFirst.SetResult();
        await Task.WhenAll(first, second);
        Assert.True(firstFinished);
    }

    [Fact]
    public async Task ExecuteAsync_CancelsWhileWaitingForGate()
    {
        var coordinator = new MediaSessionSwitchCoordinator();
        var generation = coordinator.BeginSwitch();
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        var first = coordinator.ExecuteAsync(generation, () => releaseFirst.Task, CancellationToken.None);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            coordinator.ExecuteAsync(generation, () => Task.CompletedTask, cancellation.Token));
        releaseFirst.SetResult();
        await first;
    }
}
