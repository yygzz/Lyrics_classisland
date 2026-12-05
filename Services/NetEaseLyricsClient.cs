using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public class NetEaseLyricsClient
{
    private const string PublicBaseAddress = "https://music.163.com";

    private static readonly HttpClient SharedClient = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private readonly PluginSettings _settings;
    private readonly HttpClient _client;
    private readonly ConcurrentDictionary<string, LyricsDocument> _cache = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _requestLock = new(1, 1);

    public NetEaseLyricsClient(PluginSettings settings) : this(settings, SharedClient)
    {
    }

    internal NetEaseLyricsClient(PluginSettings settings, HttpClient client)
    {
        _settings = settings;
        _client = client;
    }

    static NetEaseLyricsClient()
    {
        var version = typeof(NetEaseLyricsClient).Assembly.GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}"
            : "1.0.0";
        SharedClient.DefaultRequestHeaders.UserAgent.ParseAdd($"ClassIslandMediaLyrics/{version} (https://classisland.tech/)");
        SharedClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        SharedClient.DefaultRequestHeaders.TryAddWithoutValidation("Referer", "https://music.163.com/");
    }

    public virtual async Task<LyricsLoadResult> GetAsync(MediaSnapshot track, CancellationToken cancellationToken)
    {
        if (!_settings.EnableNetEaseLyrics)
        {
            return new LyricsLoadResult(null, "网易云歌词未启用。");
        }

        if (!TryCreateBaseUri(_settings.NetEaseLyricsApiUrl, out var baseUri))
        {
            return new LyricsLoadResult(null, "网易云歌词反代地址无效，请检查插件设置。");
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

            var result = await RequestAsync(track, baseUri, requestToken).ConfigureAwait(false);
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
        new(document, $"歌词：{document.Source}");

    private async Task<LyricsLoadResult> RequestAsync(
        MediaSnapshot track,
        Uri baseUri,
        CancellationToken cancellationToken)
    {
        var artist = string.IsNullOrWhiteSpace(track.Artist) ? track.AlbumArtist : track.Artist;
        var searchText = string.Join(' ', new[] { track.Title, artist }.Where(value => !string.IsNullOrWhiteSpace(value)));
        var searchUri = new Uri(
            baseUri,
            $"api/search/get?s={Uri.EscapeDataString(searchText)}&type=1&offset=0&limit=10");

        long? songId;
        using (var searchResponse = await _client.GetAsync(searchUri, cancellationToken).ConfigureAwait(false))
        {
            if (!searchResponse.IsSuccessStatusCode)
            {
                return new LyricsLoadResult(null, $"网易云搜索暂时不可用（HTTP {(int)searchResponse.StatusCode}）。");
            }

            try
            {
                await using var stream = await searchResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
                if (!json.RootElement.TryGetProperty("result", out var result) ||
                    !result.TryGetProperty("songs", out var songs) ||
                    songs.ValueKind != JsonValueKind.Array)
                {
                    return new LyricsLoadResult(null, "网易云未找到匹配歌曲。");
                }

                songId = FindBestMatch(songs, track);
            }
            catch (JsonException)
            {
                return new LyricsLoadResult(null, "网易云歌词数据格式异常。");
            }
        }

        if (songId == null)
        {
            return new LyricsLoadResult(null, "网易云未找到匹配歌曲。");
        }

        var lyricUri = new Uri(baseUri, $"api/song/lyric?id={songId}&lv=-1&kv=-1&tv=-1");
        using var lyricResponse = await _client.GetAsync(lyricUri, cancellationToken).ConfigureAwait(false);
        if (lyricResponse.StatusCode == HttpStatusCode.NotFound)
        {
            return new LyricsLoadResult(null, "网易云未找到匹配歌词。");
        }

        if (!lyricResponse.IsSuccessStatusCode)
        {
            return new LyricsLoadResult(null, $"网易云歌词暂时不可用（HTTP {(int)lyricResponse.StatusCode}）。");
        }

        try
        {
            await using var stream = await lyricResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var lyricText = ReadNestedString(json.RootElement, "lrc", "lyric");
            if (string.IsNullOrWhiteSpace(lyricText))
            {
                return new LyricsLoadResult(null, "网易云未找到匹配歌词。");
            }

            var document = LrcParser.Parse(lyricText, "网易云音乐");
            if (document.Lines.Count == 0)
            {
                return new LyricsLoadResult(null, "网易云未找到匹配歌词。");
            }

            if (_settings.NetEaseLyricsTranslation)
            {
                var translationText = ReadNestedString(json.RootElement, "tlyric", "lyric");
                if (!string.IsNullOrWhiteSpace(translationText))
                {
                    document = ApplyTranslation(document, translationText);
                }
            }

            return Success(document);
        }
        catch (JsonException)
        {
            return new LyricsLoadResult(null, "网易云歌词数据格式异常。");
        }
    }

    private static bool TryCreateBaseUri(string? configuredAddress, out Uri baseUri)
    {
        var address = string.IsNullOrWhiteSpace(configuredAddress)
            ? PublicBaseAddress
            : configuredAddress.Trim().TrimEnd('/');
        if (Uri.TryCreate($"{address}/", UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            baseUri = uri;
            return true;
        }

        baseUri = null!;
        return false;
    }

    private static long? FindBestMatch(JsonElement songs, MediaSnapshot track)
    {
        var title = track.Title.Trim();
        if (title.Length == 0)
        {
            return null;
        }

        var artist = (string.IsNullOrWhiteSpace(track.Artist) ? track.AlbumArtist : track.Artist).Trim();
        var hasDuration = track.Duration > TimeSpan.Zero;
        long? bestId = null;
        var bestScore = 0;
        foreach (var song in songs.EnumerateArray())
        {
            if (song.ValueKind != JsonValueKind.Object ||
                !song.TryGetProperty("id", out var idElement) ||
                !idElement.TryGetInt64(out var id))
            {
                continue;
            }

            var name = ReadString(song, "name")?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            var titleScore = string.Equals(name, title, StringComparison.OrdinalIgnoreCase)
                ? 2
                : name.Contains(title, StringComparison.OrdinalIgnoreCase) ||
                  title.Contains(name, StringComparison.OrdinalIgnoreCase)
                    ? 1
                    : 0;
            if (titleScore == 0)
            {
                continue;
            }

            var score = titleScore;
            if (artist.Length > 0)
            {
                var songArtists = ReadArtists(song);
                if (songArtists.Length > 0)
                {
                    if (!ArtistMatches(songArtists, artist))
                    {
                        continue;
                    }

                    score += 2;
                }
            }

            if (hasDuration &&
                song.TryGetProperty("duration", out var durationElement) &&
                durationElement.TryGetInt64(out var durationMilliseconds) &&
                durationMilliseconds > 0)
            {
                var difference = Math.Abs(durationMilliseconds - track.Duration.TotalMilliseconds);
                if (difference <= 5000)
                {
                    score += 2;
                }
                else if (difference <= 15000)
                {
                    score += 1;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestId = id;
            }
        }

        return bestId;
    }

    private static string ReadArtists(JsonElement song)
    {
        if (!song.TryGetProperty("artists", out var artists) || artists.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        return string.Join(
            '/',
            artists.EnumerateArray()
                .Where(artist => artist.ValueKind == JsonValueKind.Object)
                .Select(artist => ReadString(artist, "name")?.Trim())
                .Where(name => !string.IsNullOrEmpty(name)));
    }

    private static LyricsDocument ApplyTranslation(LyricsDocument document, string translationText)
    {
        var translated = LrcParser.Parse(translationText, "网易云音乐 · 翻译");
        if (translated.Lines.Count == 0)
        {
            return document;
        }

        var translations = new Dictionary<long, string>();
        foreach (var line in translated.Lines)
        {
            if (!string.IsNullOrWhiteSpace(line.Text))
            {
                translations[(long)Math.Round(line.Time.TotalMilliseconds)] = line.Text;
            }
        }

        if (translations.Count == 0)
        {
            return document;
        }

        var lines = document.Lines
            .Select(line =>
            {
                var milliseconds = (long)Math.Round(line.Time.TotalMilliseconds);
                for (var offset = -100L; offset <= 100L; offset += 10)
                {
                    if (translations.TryGetValue(milliseconds + offset, out var text))
                    {
                        return line with { Text = text };
                    }
                }

                return line;
            })
            .ToList();
        return document with { Lines = lines, Source = "网易云音乐 · 翻译" };
    }

    private static bool ArtistMatches(string apiArtist, string mediaArtist)
    {
        if (string.Equals(apiArtist.Trim(), mediaArtist.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var separators = new[] { '/', ';', '&', ',', '，', '、' };
        var apiArtists = apiArtist.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var mediaArtists = mediaArtist.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return apiArtists.Any(api => mediaArtists.Any(media =>
            string.Equals(api, media, StringComparison.OrdinalIgnoreCase)));
    }

    private static string? ReadNestedString(JsonElement element, string objectName, string propertyName) =>
        element.TryGetProperty(objectName, out var nested) && nested.ValueKind == JsonValueKind.Object
            ? ReadString(nested, propertyName)
            : null;

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
