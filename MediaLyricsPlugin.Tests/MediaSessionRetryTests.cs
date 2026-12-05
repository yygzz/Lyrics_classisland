using System.Runtime.InteropServices;
using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaSessionRetryTests
{
    private const int NotReadyHResult = unchecked((int)0x80070015);

    [Fact]
    public async Task ExecuteAsync_RetriesNotReadyUntilSuccess()
    {
        var attempts = 0;
        var succeeded = await MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                return attempts < 3
                    ? Task.FromException(new COMException("Session is not ready", NotReadyHResult))
                    : Task.CompletedTask;
            },
            () => true,
            CancellationToken.None,
            (_, _) => Task.CompletedTask);

        Assert.True(succeeded);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_StopsWhenSessionChanges()
    {
        var attempts = 0;
        var isCurrent = true;
        var succeeded = await MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                isCurrent = false;
                return Task.FromException(new COMException("Session is not ready", NotReadyHResult));
            },
            () => isCurrent,
            CancellationToken.None,
            (_, _) => Task.CompletedTask);

        Assert.False(succeeded);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotRetryOtherErrors()
    {
        var attempts = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                return Task.FromException(new InvalidOperationException("Unexpected failure"));
            },
            () => true,
            CancellationToken.None,
            (_, _) => Task.CompletedTask));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_StopsAfterBoundedRetries()
    {
        var attempts = 0;
        var succeeded = await MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                return Task.FromException(new COMException("Session is not ready", NotReadyHResult));
            },
            () => true,
            CancellationToken.None,
            (_, _) => Task.CompletedTask);

        Assert.False(succeeded);
        Assert.Equal(4, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_UsesExpectedBackoffDelays()
    {
        var delays = new List<TimeSpan>();
        await MediaSessionRetry.ExecuteAsync(
            () => Task.FromException(new COMException("Session is not ready", NotReadyHResult)),
            () => true,
            CancellationToken.None,
            (delay, _) =>
            {
                delays.Add(delay);
                return Task.CompletedTask;
            });

        Assert.Equal(
            [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(800)],
            delays);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesCancellationDuringBackoff()
    {
        using var cancellation = new CancellationTokenSource();
        var attempts = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                return Task.FromException(new COMException("Session is not ready", NotReadyHResult));
            },
            () => true,
            cancellation.Token,
            (_, token) =>
            {
                cancellation.Cancel();
                return Task.FromCanceled(token);
            }));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task ExecuteAsync_StopsWhenSessionChangesDuringBackoff()
    {
        var attempts = 0;
        var isCurrent = true;
        var succeeded = await MediaSessionRetry.ExecuteAsync(
            () =>
            {
                attempts++;
                return Task.FromException(new COMException("Session is not ready", NotReadyHResult));
            },
            () => isCurrent,
            CancellationToken.None,
            (_, _) =>
            {
                isCurrent = false;
                return Task.CompletedTask;
            });

        Assert.False(succeeded);
        Assert.Equal(1, attempts);
    }
}
