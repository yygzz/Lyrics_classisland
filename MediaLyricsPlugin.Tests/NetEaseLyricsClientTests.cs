using System.Net;
using System.Text;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class NetEaseLyricsClientTests
{
    private const string SearchResponse = """
    {
      "result": {
        "songs": [
          { "id": 111, "name": "泪海", "duration": 298000, "artists": [{ "name": "许茹芸" }] }
        ],
        "songCount": 1
      },
      "code": 200
    }
    """;

    private const string LyricResponse = """
    {
      "lrc": { "lyric": "[00:01.00]第一句\n[00:02.50]第二句" },
      "tlyric": { "lyric": "[00:01.00]first\n[00:02.50]second" },
      "code": 200
    }
    """;

    [Fact]
    public async Task GetAsync_UsesPublicApiByDefault_AndParsesLrc()
    {
        var handler = new RoutingStubHandler(SearchResponse, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(new PluginSettings(), httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.NotNull(result.Document);
        var document = result.Document!;
        Assert.True(document.IsSynced);
        Assert.Equal("网易云音乐", document.Source);
        Assert.Equal(2, document.Lines.Count);
        Assert.Equal(TimeSpan.FromSeconds(1), document.Lines[0].Time);
        Assert.Equal("第一句", document.Lines[0].Text);
        Assert.Equal(TimeSpan.FromMilliseconds(2500), document.Lines[1].Time);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.All(handler.RequestUris, uri => Assert.Equal("music.163.com", uri.Host));
        Assert.EndsWith("/api/search/get", handler.RequestUris[0].AbsolutePath);
        Assert.EndsWith("/api/song/lyric", handler.RequestUris[1].AbsolutePath);
        Assert.Contains("id=111", handler.RequestUris[1].Query);
    }

    [Fact]
    public async Task GetAsync_SkipsSongsWithDifferentArtist()
    {
        const string search = """
        {
          "result": {
            "songs": [
              { "id": 111, "name": "泪海", "duration": 298000, "artists": [{ "name": "其他歌手" }] },
              { "id": 222, "name": "泪海", "duration": 298000, "artists": [{ "name": "许茹芸" }] }
            ]
          },
          "code": 200
        }
        """;
        var handler = new RoutingStubHandler(search, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(new PluginSettings(), httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.NotNull(result.Document);
        Assert.Contains("id=222", handler.RequestUris[1].Query);
    }

    [Fact]
    public async Task GetAsync_ReturnsNoLyricsWhenNoCandidateMatches()
    {
        const string search = """
        { "result": { "songs": [
          { "id": 111, "name": "完全不同的歌", "duration": 298000, "artists": [{ "name": "许茹芸" }] }
        ] }, "code": 200 }
        """;
        var handler = new RoutingStubHandler(search, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(new PluginSettings(), httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.Null(result.Document);
        Assert.Equal("网易云未找到匹配歌曲。", result.StatusMessage);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task GetAsync_UsesTranslationWhenEnabled()
    {
        var settings = new PluginSettings { NetEaseLyricsTranslation = true };
        var handler = new RoutingStubHandler(SearchResponse, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(settings, httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.NotNull(result.Document);
        var document = result.Document!;
        Assert.Equal("网易云音乐 · 翻译", document.Source);
        Assert.Equal(new[] { "first", "second" }, document.Lines.Select(line => line.Text));
    }

    [Fact]
    public async Task GetAsync_KeepsOriginalLyricsWhenTranslationDisabled()
    {
        var handler = new RoutingStubHandler(SearchResponse, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(new PluginSettings(), httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.NotNull(result.Document);
        Assert.Equal(new[] { "第一句", "第二句" }, result.Document!.Lines.Select(line => line.Text));
        Assert.Equal("网易云音乐", result.Document.Source);
    }

    [Fact]
    public async Task GetAsync_UsesCustomProxyBaseAddress()
    {
        var settings = new PluginSettings { NetEaseLyricsApiUrl = "https://proxy.example.com/" };
        var handler = new RoutingStubHandler(SearchResponse, LyricResponse);
        using var httpClient = new HttpClient(handler);
        var client = new NetEaseLyricsClient(settings, httpClient);

        var result = await client.GetAsync(CreateTrack(), CancellationToken.None);

        Assert.NotNull(result.Document);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.All(handler.RequestUris, uri => Assert.Equal("proxy.example.com", uri.Host));
    }

    private static MediaSnapshot CreateTrack() =>
        new("session", "泪海", "许茹芸", string.Empty, "泪海", TimeSpan.Zero,
            TimeSpan.FromMinutes(3), true, null, DateTimeOffset.UtcNow);

    private sealed class RoutingStubHandler(string searchJson, string lyricJson) : HttpMessageHandler
    {
        public List<Uri> RequestUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri!);
            var content = request.RequestUri!.AbsolutePath.EndsWith("/api/song/lyric", StringComparison.Ordinal)
                ? lyricJson
                : searchJson;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
        }
    }
}
