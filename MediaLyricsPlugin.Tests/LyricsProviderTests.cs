using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LyricsClassIsland.Tests;

public class LyricsProviderTests
{
    [Fact]
    public async Task ResolveAsync_LocalLyricsShortCircuitOnlineSources()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "许茹芸 - 泪海.lrc"), "[00:01.00]本地歌词\n");
            var settings = CreateSettings(directory);
            var lrclib = new StubLrclibClient(settings, Success("LRCLIB"));
            var netEase = new StubNetEaseLyricsClient(settings, Success("网易云歌词 API"));
            var provider = CreateProvider(settings, lrclib, netEase);

            var result = await provider.ResolveAsync(CreateTrack(), Effective(settings), CancellationToken.None);

            Assert.StartsWith("本地 LRC", result.Document!.Source);
            Assert.Equal(0, lrclib.Calls);
            Assert.Equal(0, netEase.Calls);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task ResolveAsync_LrclibShortCircuitsNetEase()
    {
        var settings = CreateSettings(string.Empty);
        var lrclib = new StubLrclibClient(settings, Success("LRCLIB"));
        var netEase = new StubNetEaseLyricsClient(settings, Success("网易云歌词 API"));
        var provider = CreateProvider(settings, lrclib, netEase);

        var result = await provider.ResolveAsync(CreateTrack(), Effective(settings), CancellationToken.None);

        Assert.Equal("LRCLIB", result.Document!.Source);
        Assert.Equal(1, lrclib.Calls);
        Assert.Equal(0, netEase.Calls);
    }

    [Fact]
    public async Task ResolveAsync_UsesNetEaseWhenLrclibHasNoLyrics()
    {
        var settings = CreateSettings(string.Empty);
        var lrclib = new StubLrclibClient(settings, new LyricsLoadResult(null, "LRCLIB 未收录"));
        var netEase = new StubNetEaseLyricsClient(settings, Success("网易云歌词 API"));
        var provider = CreateProvider(settings, lrclib, netEase);

        var result = await provider.ResolveAsync(CreateTrack(), Effective(settings), CancellationToken.None);

        Assert.Equal("网易云歌词 API", result.Document!.Source);
        Assert.Equal(1, lrclib.Calls);
        Assert.Equal(1, netEase.Calls);
    }

    [Fact]
    public async Task ResolveAsync_UsesNetEaseWhenLrclibFails()
    {
        var settings = CreateSettings(string.Empty);
        var lrclib = new StubLrclibClient(settings, new HttpRequestException("offline"));
        var netEase = new StubNetEaseLyricsClient(settings, Success("网易云歌词 API"));
        var provider = CreateProvider(settings, lrclib, netEase);

        var result = await provider.ResolveAsync(CreateTrack(), Effective(settings), CancellationToken.None);

        Assert.Equal("网易云歌词 API", result.Document!.Source);
        Assert.Equal(1, lrclib.Calls);
        Assert.Equal(1, netEase.Calls);
    }

    [Fact]
    public async Task ResolveAsync_DoesNotQueryNetEaseWhenIndependentSettingIsDisabled()
    {
        var settings = CreateSettings(string.Empty);
        settings.EnableNetEaseLyrics = false;
        var lrclib = new StubLrclibClient(settings, new LyricsLoadResult(null, "LRCLIB 未收录"));
        var netEase = new StubNetEaseLyricsClient(settings, Success("网易云歌词 API"));
        var provider = CreateProvider(settings, lrclib, netEase);

        var result = await provider.ResolveAsync(CreateTrack(), Effective(settings), CancellationToken.None);

        Assert.Null(result.Document);
        Assert.Equal("LRCLIB 未收录", result.StatusMessage);
        Assert.Equal(0, netEase.Calls);
    }

    private static LyricsProvider CreateProvider(
        PluginSettings settings,
        LrclibClient lrclib,
        NetEaseLyricsClient netEase) =>
        new(new LocalLyricsResolver(), lrclib, netEase, NullLogger<LyricsProvider>.Instance);

    private static PluginSettings CreateSettings(string directory) => new()
    {
        EnableOnlineLyrics = true,
        EnableNetEaseLyrics = true,
        LyricsDirectory = directory
    };

    private static EffectiveMediaLyricsSettings Effective(PluginSettings settings) =>
        EffectiveMediaLyricsSettings.Resolve(new MediaLyricsSettings(), settings);

    private static LyricsLoadResult Success(string source) =>
        new(new LyricsDocument([new LyricLine(TimeSpan.Zero, "歌词")], true, false, source), $"歌词：{source}");

    private static MediaSnapshot CreateTrack() =>
        new("session", "泪海", "许茹芸", string.Empty, "泪海", TimeSpan.Zero,
            TimeSpan.FromMinutes(3), true, null, DateTimeOffset.UtcNow);

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"lyrics-provider-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class StubLrclibClient : LrclibClient
    {
        private readonly LyricsLoadResult? _result;
        private readonly Exception? _exception;

        public StubLrclibClient(PluginSettings settings, LyricsLoadResult result) : base(settings) => _result = result;
        public StubLrclibClient(PluginSettings settings, Exception exception) : base(settings) => _exception = exception;
        public int Calls { get; private set; }

        public override Task<LyricsLoadResult> GetAsync(MediaSnapshot track, CancellationToken cancellationToken)
        {
            Calls++;
            return _exception != null ? Task.FromException<LyricsLoadResult>(_exception) : Task.FromResult(_result!);
        }
    }

    private sealed class StubNetEaseLyricsClient : NetEaseLyricsClient
    {
        private readonly LyricsLoadResult _result;

        public StubNetEaseLyricsClient(PluginSettings settings, LyricsLoadResult result) : base(settings) => _result = result;
        public int Calls { get; private set; }

        public override Task<LyricsLoadResult> GetAsync(MediaSnapshot track, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(_result);
        }
    }
}
