using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaSessionRefreshContextTests
{
    [Fact]
    public void Cancel_DisposesIdleContext()
    {
        var context = new MediaSessionRefreshContext(1);
        context.Cancel();

        Assert.False(context.TryEnter());
        Assert.Throws<ObjectDisposedException>(() => _ = context.Gate);
        Assert.Throws<ObjectDisposedException>(() => _ = context.Cancellation);
    }

    [Fact]
    public void Cancel_WaitsForActiveRefreshBeforeDisposing()
    {
        var context = new MediaSessionRefreshContext(1);
        Assert.True(context.TryEnter());
        context.Cancel();

        Assert.False(context.TryEnter());
        Assert.NotNull(context.Gate);
        Assert.NotNull(context.Cancellation);

        context.Exit();
        Assert.Throws<ObjectDisposedException>(() => _ = context.Gate);
        Assert.Throws<ObjectDisposedException>(() => _ = context.Cancellation);
    }

    [Fact]
    public void IsActive_RemainsReadableAfterCancellation()
    {
        var context = new MediaSessionRefreshContext(1);
        Assert.True(context.IsActive);
        context.Cancel();

        Assert.False(context.IsActive);
        Assert.False(context.TryEnter());
    }

    [Fact]
    public void Exit_DoesNotDisposeActiveContextBeforeCancellation()
    {
        var context = new MediaSessionRefreshContext(1);
        Assert.True(context.TryEnter());
        context.Exit();

        Assert.NotNull(context.Gate);
        Assert.NotNull(context.Cancellation);
        context.Cancel();
    }
}
