namespace LyricsClassIsland.Models;

public sealed class MediaLyricsSettings : ObservableObject
{
    private bool? _showCover;
    private bool? _showProgress;
    private bool? _hideWhenIdle;
    private double? _titleFontSize;
    private double? _lyricsFontSize;
    private bool? _lyricsSemiBold;
    private int? _lyricAlignment;
    private int? _subtitleMode;
    private double? _coverSize;

    public bool? ShowCover
    {
        get => _showCover;
        set => SetProperty(ref _showCover, value);
    }

    public bool? ShowProgress
    {
        get => _showProgress;
        set => SetProperty(ref _showProgress, value);
    }

    public bool? HideWhenIdle
    {
        get => _hideWhenIdle;
        set => SetProperty(ref _hideWhenIdle, value);
    }

    public double? TitleFontSize
    {
        get => _titleFontSize;
        set => SetProperty(ref _titleFontSize, value.HasValue ? Math.Clamp(value.Value, 12, 18) : null);
    }

    public double? LyricsFontSize
    {
        get => _lyricsFontSize;
        set => SetProperty(ref _lyricsFontSize, value.HasValue ? Math.Clamp(value.Value, 14, 20) : null);
    }

    public bool? LyricsSemiBold
    {
        get => _lyricsSemiBold;
        set => SetProperty(ref _lyricsSemiBold, value);
    }

    /// <summary>0 = 右对齐，1 = 左对齐；null = 跟随全局。</summary>
    public int? LyricAlignment
    {
        get => _lyricAlignment;
        set => SetProperty(ref _lyricAlignment, value.HasValue ? Math.Clamp(value.Value, 0, 1) : null);
    }

    /// <summary>0 = 歌手 · 专辑，1 = 仅歌手，2 = 仅专辑，3 = 隐藏；null = 跟随全局。</summary>
    public int? SubtitleMode
    {
        get => _subtitleMode;
        set => SetProperty(ref _subtitleMode, value.HasValue ? Math.Clamp(value.Value, 0, 3) : null);
    }

    public double? CoverSize
    {
        get => _coverSize;
        set => SetProperty(ref _coverSize, value.HasValue ? Math.Clamp(value.Value, 20, 40) : null);
    }
}
