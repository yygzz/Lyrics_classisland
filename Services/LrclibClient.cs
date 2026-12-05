using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public class LrclibClient
{
    private static readonly HttpClient Client = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private readonly PluginSettings _settings;
    private readonly ConcurrentDictionary<string, LyricsDocument> _cache = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _requestLock = new(1, 1);

    public LrclibClient(PluginSettings settings)
    {
        _settings = settings;
    }

    static LrclibClient()
    {
        var version = typeof(LrclibClient).Assembly.GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}"
            : "1.0.0";
        Client.DefaultRequestHeaders.UserAgent.ParseAdd($"ClassIslandMediaLyrics/{version} (https://classisland.tech/)");
        Client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public virtual async Task<LyricsLoadResult> GetAsync(MediaSnapshot track, CancellationToken cancellationToken)
    {
        var artist = string.IsNullOrWhiteSpace(track.Artist) ? track.AlbumArtist : track.Artist;
        if (string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(artist))
        {
            return new LyricsLoadResult(null, "媒体未提供歌曲名和歌手，无法查询在线歌词。");
        }

        var key = track.TrackKey;
        if (_cache.TryGetValue(key, out var cachedDocument))
        {
            return Success(cachedDocument);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.LyricsRequestTimeoutSeconds));
        var requestToken = timeout.Token;
        await _requestLock.WaitAsync(requestToken).ConfigureAwait(false);
        try
        {
            if (_cache.TryGetValue(key, out cachedDocument))
            {
                return Success(cachedDocument);
            }

            var result = await RequestAsync(track, artist, requestToken).ConfigureAwait(false);
            if (result.Document != null)
            {
                _cache[key] = result.Document;
            }

            return result;
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private static LyricsLoadResult Success(LyricsDocument document) =>
        new(document, document.Instrumental ? "歌词：LRCLIB · 纯音乐" : $"歌词：{document.Source}");

    private static async Task<LyricsLoadResult> RequestAsync(MediaSnapshot track, string artist, CancellationToken cancellationToken)
    {
        var query = new List<string>
        {
            $"track_name={Uri.EscapeDataString(track.Title)}",
            $"artist_name={Uri.EscapeDataString(artist)}"
        };
        if (!string.IsNullOrWhiteSpace(track.AlbumTitle))
        {
            query.Add($"album_name={Uri.EscapeDataString(track.AlbumTitle)}");
        }

        var duration = (int)Math.Round(track.Duration.TotalSeconds, MidpointRounding.AwayFromZero);
        if (duration is >= 1 and <= 3600)
        {
            query.Add($"duration={duration}");
        }

        using var response = await Client.GetAsync($"https://lrclib.net/api/get?{string.Join('&', query)}", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new LyricsLoadResult(null, "LRCLIB 未收录这首歌，可以添加本地 LRC 文件。");
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return new LyricsLoadResult(null, "在线歌词请求过于频繁，请稍后再试。");
        }

        if (!response.IsSuccessStatusCode)
        {
            return new LyricsLoadResult(null, $"LRCLIB 暂时不可用（HTTP {(int)response.StatusCode}）。");
        }

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = json.RootElement;
            if (root.TryGetProperty("instrumental", out var instrumental) && instrumental.ValueKind == JsonValueKind.True)
            {
                return Success(LyricsDocument.InstrumentalDocument("LRCLIB"));
            }

            var synced = ReadString(root, "syncedLyrics");
            if (!string.IsNullOrWhiteSpace(synced))
            {
                var document = LrcParser.Parse(synced, "LRCLIB");
                if (document.Lines.Count > 0)
                {
                    return Success(document);
                }
            }

            var plain = ReadString(root, "plainLyrics");
            if (!string.IsNullOrWhiteSpace(plain))
            {
                var document = LrcParser.Parse(plain, "LRCLIB（无时间轴）");
                if (document.Lines.Count > 0)
                {
                    return Success(document);
                }
            }

            return new LyricsLoadResult(null, "LRCLIB 没有可用歌词，可以添加本地 LRC 文件。");
        }
        catch (JsonException)
        {
            return new LyricsLoadResult(null, "在线歌词数据格式异常，请稍后重试。");
        }
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
