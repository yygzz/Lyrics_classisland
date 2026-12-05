using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaThumbnailLoadStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryBegin_DeduplicatesActiveLoad()
    {
        var state = new MediaThumbnailLoadState();

        Assert.True(state.TryBegin("track", Now));
        Assert.False(state.TryBegin("track", Now));
    }

    [Fact]
    public void TryBegin_AppliesCooldownAfterFailure()
    {
        var state = new MediaThumbnailLoadState();
        Assert.True(state.TryBegin("track", Now));
        state.Fail(Now);

        Assert.False(state.TryBegin("track", Now.AddSeconds(29)));
        Assert.True(state.TryBegin("track", Now.AddSeconds(30)));
    }

    [Fact]
    public void TryBegin_StartsImmediatelyForNewTrack()
    {
        var state = new MediaThumbnailLoadState();
        Assert.True(state.TryBegin("first", Now));
        state.Fail(Now);

        Assert.True(state.TryBegin("second", Now.AddSeconds(1)));
    }

    [Fact]
    public void Reset_AllowsImmediateRetryForSameTrack()
    {
        var state = new MediaThumbnailLoadState();
        Assert.True(state.TryBegin("track", Now));
        state.Reset();

        Assert.True(state.TryBegin("track", Now));
    }

    [Fact]
    public void Succeed_ClearsLoadingState()
    {
        var state = new MediaThumbnailLoadState();
        Assert.True(state.TryBegin("track", Now));
        state.Succeed();

        Assert.True(state.TryBegin("track", Now));
    }
}
