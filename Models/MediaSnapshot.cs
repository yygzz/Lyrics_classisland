using Avalonia.Media.Imaging;

namespace LyricsClassIsland.Models;

public sealed record MediaSnapshot(
    string SessionId,
    string Title,
    string Artist,
    string AlbumArtist,
    string AlbumTitle,
    TimeSpan Position,
    TimeSpan Duration,
    bool IsPlaying,
    Bitmap? Thumbnail,
    DateTimeOffset UpdatedAt,
    string ErrorMessage = "")
{
    public bool HasMedia => !string.IsNullOrWhiteSpace(Title);

    public string TrackKey => string.Join("\u001f",
        Normalize(Title),
        Normalize(string.IsNullOrWhiteSpace(Artist) ? AlbumArtist : Artist),
        Normalize(AlbumTitle),
        Duration.TotalSeconds > 0 ? (long)Duration.TotalSeconds : 0);

    private static string Normalize(string value) => value.Trim().ToLowerInvariant();
}
