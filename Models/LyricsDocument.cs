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
