using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public sealed record EffectiveMediaLyricsSettings(
    bool EnableOnlineLyrics,
    bool EnableNetEaseLyrics,
    string NetEaseLyricsApiUrl,
    bool ShowLyricsSource,
    string LyricsDirectory,
    double TitleFontSize,
    double LyricsFontSize,
    bool LyricsSemiBold,
    int LyricAlignment,
    int SubtitleMode,
    double LyricsOffsetSeconds,
    bool ShowCover,
    double CoverSize,
    double CoverCornerRadius,
    bool ShowProgress,
    double ProgressHeight,
    bool HideWhenIdle)
{
    public static EffectiveMediaLyricsSettings Resolve(
        MediaLyricsSettings component,
        PluginSettings global)
    {
        return new EffectiveMediaLyricsSettings(
            global.EnableOnlineLyrics,
            global.EnableNetEaseLyrics,
            global.NetEaseLyricsApiUrl,
            global.ShowLyricsSource,
            global.LyricsDirectory,
            component.TitleFontSize ?? global.TitleFontSize,
            component.LyricsFontSize ?? global.LyricsFontSize,
            component.LyricsSemiBold ?? global.LyricsSemiBold,
            component.LyricAlignment ?? global.LyricAlignment,
            component.SubtitleMode ?? global.SubtitleMode,
            global.LyricsOffsetSeconds,
            component.ShowCover ?? global.ShowCover,
            component.CoverSize ?? global.CoverSize,
            global.CoverCornerRadius,
            component.ShowProgress ?? global.ShowProgress,
            global.ProgressHeight,
            component.HideWhenIdle ?? global.HideWhenIdle);
    }
}
