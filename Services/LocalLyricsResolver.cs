using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public sealed class LocalLyricsResolver
{
    private readonly ConcurrentDictionary<string, IndexCacheEntry> _indexes = new(StringComparer.OrdinalIgnoreCase);
    private long _indexRequestVersion;

    public async Task<LyricsDocument?> ResolveAsync(
        MediaSnapshot track,
        string? directory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory) || string.IsNullOrWhiteSpace(track.Title))
        {
            return null;
        }

        var artist = string.IsNullOrWhiteSpace(track.Artist) ? track.AlbumArtist : track.Artist;
        var directPath = FindDirectFile(directory, track.Title, artist);
        if (directPath != null)
        {
            return await LrcParser.ReadFileAsync(directPath, cancellationToken).ConfigureAwait(false);
        }

        var requestVersion = Interlocked.Increment(ref _indexRequestVersion);
        var entries = await Task.Run(
            () => GetIndexAsync(directory, requestVersion, CancellationToken.None),
            cancellationToken).ConfigureAwait(false);
        var match = FindBestMatch(entries, track.Title, artist);
        if (match == null)
        {
            return null;
        }

        return await LrcParser.ReadFileAsync(match.FilePath, cancellationToken).ConfigureAwait(false);
    }

    private static string? FindDirectFile(string directory, string title, string artist)
    {
        var safeTitle = ToSafeFileName(title);
        var safeArtist = ToSafeFileName(artist);
        var candidates = new[]
        {
            $"{safeTitle}.lrc",
            $"{safeArtist} - {safeTitle}.lrc",
            $"{safeTitle} [{safeArtist}].lrc",
            $"{safeArtist}_{safeTitle}.lrc"
        };

        return candidates
            .Select(name => Path.Combine(directory, name))
            .FirstOrDefault(File.Exists);
    }

    private Task<IReadOnlyList<LocalLyricsEntry>> GetIndexAsync(
        string directory,
        long requestVersion,
        CancellationToken cancellationToken)
    {
        var key = Path.GetFullPath(directory);
        if (_indexes.TryGetValue(key, out var existing) && existing.Version >= requestVersion)
        {
            return existing.Index.Value.WaitAsync(cancellationToken);
        }

        var fingerprint = GetFingerprint(key, cancellationToken);
        if (_indexes.TryGetValue(key, out existing) && existing.Fingerprint == fingerprint)
        {
            return existing.Index.Value.WaitAsync(cancellationToken);
        }

        var candidate = new IndexCacheEntry(
            requestVersion,
            fingerprint,
            new Lazy<Task<IReadOnlyList<LocalLyricsEntry>>>(() => BuildIndexAsync(key)));
        var current = _indexes.AddOrUpdate(key, candidate, (_, cached) =>
        {
            if (cached.Version > requestVersion)
            {
                return cached;
            }

            return cached.Fingerprint == fingerprint ? cached : candidate;
        });
        return current.Index.Value.WaitAsync(cancellationToken);
    }

    private static string GetFingerprint(string directory, CancellationToken cancellationToken)
    {
        var signature = new StringBuilder();
        try
        {
            var files = Directory.EnumerateFiles(directory, "*.lrc", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var info = new FileInfo(file);
                signature.Append(info.FullName)
                    .Append('|')
                    .Append(info.Length)
                    .Append('|')
                    .Append(info.LastWriteTimeUtc.Ticks)
                    .Append('\n');
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"unavailable:{ex.GetType().Name}";
        }

        return signature.ToString();
    }

    private static async Task<IReadOnlyList<LocalLyricsEntry>> BuildIndexAsync(string directory)
    {
        var entries = new List<LocalLyricsEntry>();
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(directory, "*.lrc", SearchOption.AllDirectories).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return entries;
        }

        foreach (var file in files)
        {
            try
            {
                var bytes = await File.ReadAllBytesAsync(file).ConfigureAwait(false);
                if (bytes.Length > 4 * 1024 * 1024)
                {
                    continue;
                }

                var content = LrcParser.Decode(bytes);
                var metadata = LrcParser.ReadMetadata(content);
                var fileName = Path.GetFileNameWithoutExtension(file);
                var title = GetMetadata(metadata, "ti");
                var artist = GetMetadata(metadata, "ar");
                var album = GetMetadata(metadata, "al");
                if (string.IsNullOrWhiteSpace(title))
                {
                    var separator = fileName.IndexOf(" - ", StringComparison.Ordinal);
                    title = separator > 0 ? fileName[(separator + 3)..] : fileName;
                    if (string.IsNullOrWhiteSpace(artist) && separator > 0)
                    {
                        artist = fileName[..separator];
                    }
                }

                entries.Add(new LocalLyricsEntry(file, title, artist, album, fileName));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A single unreadable file should not prevent other local lyrics from loading.
            }
        }

        return entries;
    }

    private static LocalLyricsEntry? FindBestMatch(
        IReadOnlyList<LocalLyricsEntry> entries,
        string trackTitle,
        string artist)
    {
        var normalizedTitle = Normalize(trackTitle);
        if (normalizedTitle.Length == 0)
        {
            return null;
        }

        var best = entries
            .Where(entry => Normalize(entry.Title) == normalizedTitle || Normalize(entry.FileName) == normalizedTitle)
            .Select(entry => (Entry: entry, Score: Score(entry, normalizedTitle, artist)))
            .Where(item => item.Score >= 0)
            .OrderByDescending(item => item.Score)
            .FirstOrDefault();

        return best.Score > 0 ? best.Entry : null;
    }

    private static int Score(LocalLyricsEntry entry, string normalizedTitle, string artist)
    {
        var score = Normalize(entry.Title) == normalizedTitle ? 10 : 6;
        if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(entry.Artist))
        {
            if (ArtistMatches(entry.Artist, artist))
            {
                score += 8;
            }
            else
            {
                return -1;
            }
        }

        if (!string.IsNullOrWhiteSpace(entry.Artist) &&
            Normalize(entry.FileName) == Normalize($"{entry.Artist} - {entry.Title}"))
        {
            score += 2;
        }

        return score;
    }

    private static bool ArtistMatches(string entryArtist, string artist)
    {
        if (Normalize(entryArtist) == Normalize(artist))
        {
            return true;
        }

        return entryArtist
            .Split(['/', ';', '&', ',', '，', '、'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(value => Normalize(value) == Normalize(artist));
    }

    private static string GetMetadata(IReadOnlyDictionary<string, string> metadata, string key) =>
        metadata.TryGetValue(key, out var value) ? value : string.Empty;

    private static string ToSafeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(value.Select(character => invalid.Contains(character) ? '_' : character)).Trim();
    }

    private static string Normalize(string value)
    {
        var normalized = value.Trim().Normalize(NormalizationForm.FormD);
        return string.Concat(normalized.Where(character =>
            CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark &&
            char.IsLetterOrDigit(character))).ToLowerInvariant();
    }

    private sealed record LocalLyricsEntry(string FilePath, string Title, string Artist, string Album, string FileName);

    private sealed record IndexCacheEntry(
        long Version,
        string Fingerprint,
        Lazy<Task<IReadOnlyList<LocalLyricsEntry>>> Index);
}
