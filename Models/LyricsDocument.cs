namespace LyricsClassIsland.Models;

public sealed record LyricLine(TimeSpan Time, string Text);

public sealed record LyricsDocument(
    IReadOnlyList<LyricLine> Lines,
    bool IsSynced,
    bool Instrumental,
    string Source,
    string? FilePath = null)
{
    public static LyricsDocument Empty { get; } = new([], false, false, string.Empty);

    public static LyricsDocument InstrumentalDocument(string source) =>
        new([], false, true, source);

    /// <summary>副标题展示用的简短来源名，去掉文件名与「翻译」「无时间轴」等后缀。</summary>
    public string SourceLabel
    {
        get
        {
            if (Source.StartsWith("本地 LRC", StringComparison.Ordinal))
            {
                return "本地 LRC";
            }

            if (Source.StartsWith("LRCLIB", StringComparison.Ordinal))
            {
                return "LRCLIB";
            }

            if (Source.StartsWith("网易云音乐", StringComparison.Ordinal))
            {
                return "网易云音乐";
            }

            return Source;
        }
    }

    public int GetActiveLineIndex(TimeSpan position, TimeSpan duration)
    {
        if (Lines.Count == 0)
        {
            return -1;
        }

        if (!IsSynced)
        {
            if (duration <= TimeSpan.Zero)
            {
                return 0;
            }

            var ratio = Math.Clamp(position.TotalMilliseconds / duration.TotalMilliseconds, 0d, 0.999999d);
            return (int)(ratio * Lines.Count);
        }

        var low = 0;
        var high = Lines.Count - 1;
        var result = 0;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (Lines[middle].Time <= position)
            {
                result = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return result;
    }
}
