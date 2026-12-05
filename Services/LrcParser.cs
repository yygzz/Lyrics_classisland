using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public static partial class LrcParser
{
    private const int MaxFileBytes = 4 * 1024 * 1024;

    [GeneratedRegex(@"\[(?<minutes>\d{1,3}):(?<seconds>\d{1,2})(?:[.:](?<fraction>\d{1,3}))?\]")]
    private static partial Regex TimestampRegex();

    [GeneratedRegex(@"^\s*\[(?<key>ti|ar|al|by|length|re|ve):(?<value>.*)\]\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex MetadataRegex();

    [GeneratedRegex(@"^\s*\[offset:(?<value>[+-]?\d+)\]\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OffsetRegex();

    public static LyricsDocument Parse(string content, string source, string? filePath = null)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return LyricsDocument.Empty;
        }

        var timedLines = new List<LyricLine>();
        var plainLines = new List<string>();
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var offsetMilliseconds = 0;
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');

        foreach (var rawLine in normalized.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var metadataMatch = MetadataRegex().Match(line);
            if (metadataMatch.Success)
            {
                metadata[metadataMatch.Groups["key"].Value] = metadataMatch.Groups["value"].Value.Trim();
                continue;
            }

            var offsetMatch = OffsetRegex().Match(line);
            if (offsetMatch.Success &&
                int.TryParse(offsetMatch.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset))
            {
                offsetMilliseconds = offset;
                continue;
            }

            var matches = TimestampRegex().Matches(line);
            if (matches.Count == 0)
            {
                plainLines.Add(line);
                continue;
            }

            var text = TimestampRegex().Replace(line, string.Empty).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            foreach (Match match in matches)
            {
                var minutes = int.Parse(match.Groups["minutes"].Value, CultureInfo.InvariantCulture);
                var seconds = int.Parse(match.Groups["seconds"].Value, CultureInfo.InvariantCulture);
                var fractionText = match.Groups["fraction"].Value;
                var milliseconds = fractionText.Length switch
                {
                    0 => 0,
                    1 => int.Parse(fractionText, CultureInfo.InvariantCulture) * 100,
                    2 => int.Parse(fractionText, CultureInfo.InvariantCulture) * 10,
                    _ => int.Parse(fractionText, CultureInfo.InvariantCulture)
                };
                var time = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds) + TimeSpan.FromMilliseconds(milliseconds);
                time -= TimeSpan.FromMilliseconds(offsetMilliseconds);
                if (time < TimeSpan.Zero)
                {
                    time = TimeSpan.Zero;
                }

                timedLines.Add(new LyricLine(time, text));
            }
        }

        if (timedLines.Count > 0)
        {
            timedLines.Sort((left, right) => left.Time.CompareTo(right.Time));
            return new LyricsDocument(timedLines, true, false, source, filePath);
        }

        if (plainLines.Count == 0)
        {
            return new LyricsDocument([], false, false, source, filePath);
        }

        var plain = plainLines
            .Select((text, index) => new LyricLine(TimeSpan.Zero, text))
            .ToList();
        return new LyricsDocument(plain, false, false, source, filePath);
    }

    public static async Task<LyricsDocument> ReadFileAsync(string filePath, CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileBytes)
        {
            throw new InvalidDataException($"歌词文件超过 {MaxFileBytes / 1024 / 1024} MB，无法读取。");
        }

        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        if (bytes.Length > MaxFileBytes)
        {
            throw new InvalidDataException($"歌词文件超过 {MaxFileBytes / 1024 / 1024} MB，无法读取。");
        }

        var content = Decode(bytes);
        return Parse(content, $"本地 LRC · {Path.GetFileName(filePath)}", filePath);
    }

    public static IReadOnlyDictionary<string, string> ReadMetadata(string content)
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Take(30))
        {
            var match = MetadataRegex().Match(rawLine.Trim());
            if (match.Success)
            {
                metadata[match.Groups["key"].Value] = match.Groups["value"].Value.Trim();
            }
        }

        return metadata;
    }

    internal static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936).GetString(bytes);
        }
    }
}
