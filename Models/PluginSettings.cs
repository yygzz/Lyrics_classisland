namespace LyricsClassIsland.Models;

public sealed class PluginSettings : ObservableObject
{
    public static string DefaultLyricsDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Lyrics");

    /// <summary>留空表示直连 music.163.com，填写时作为可选的反向代理基地址。</summary>
    public const string DefaultNetEaseLyricsApiUrl = "";

    private bool _enableOnlineLyrics = true;
    private bool _enableNetEaseLyrics = true;
    private string _netEaseLyricsApiUrl = DefaultNetEaseLyricsApiUrl;
    private bool _netEaseLyricsTranslation;
    private bool _showLyricsSource = true;
    private string _lyricsDirectory = DefaultLyricsDirectory;
    private double _titleFontSize = 14;
    private double _lyricsFontSize = 18;
    private bool _lyricsSemiBold = true;
    private int _lyricAlignment;
    private int _subtitleMode;
    private double _lyricsOffsetSeconds;
    private bool _showCover = true;
    private double _coverSize = 32;
    private double _coverCornerRadius = 8;
    private bool _showProgress = true;
    private double _progressHeight = 3;
    private bool _hideWhenIdle;
    private int _thumbnailTimeoutMilliseconds = 1500;
    private int _lyricsRequestTimeoutSeconds = 6;
    private int _progressRefreshIntervalMilliseconds = 250;

    public bool EnableOnlineLyrics
    {
        get => _enableOnlineLyrics;
        set => SetProperty(ref _enableOnlineLyrics, value);
    }

    public string LyricsDirectory
    {
        get => _lyricsDirectory;
        set => SetProperty(ref _lyricsDirectory, value);
    }

    public bool EnableNetEaseLyrics
    {
        get => _enableNetEaseLyrics;
        set => SetProperty(ref _enableNetEaseLyrics, value);
    }

    public string NetEaseLyricsApiUrl
    {
        get => _netEaseLyricsApiUrl;
        set => SetProperty(ref _netEaseLyricsApiUrl, value);
    }

    public bool NetEaseLyricsTranslation
    {
        get => _netEaseLyricsTranslation;
        set => SetProperty(ref _netEaseLyricsTranslation, value);
    }

    /// <summary>在副标题末尾显示当前歌词的来源（本地 LRC / LRCLIB / 网易云音乐）。</summary>
    public bool ShowLyricsSource
    {
        get => _showLyricsSource;
        set => SetProperty(ref _showLyricsSource, value);
    }

    public double TitleFontSize
    {
        get => _titleFontSize;
        set => SetProperty(ref _titleFontSize, Math.Clamp(value, 12, 18));
    }

    public double LyricsFontSize
    {
        get => _lyricsFontSize;
        set => SetProperty(ref _lyricsFontSize, Math.Clamp(value, 14, 20));
    }

    public bool LyricsSemiBold
    {
        get => _lyricsSemiBold;
        set => SetProperty(ref _lyricsSemiBold, value);
    }

    /// <summary>0 = 右对齐，1 = 左对齐。</summary>
    public int LyricAlignment
    {
        get => _lyricAlignment;
        set => SetProperty(ref _lyricAlignment, Math.Clamp(value, 0, 1));
    }

    /// <summary>0 = 歌手 · 专辑，1 = 仅歌手，2 = 仅专辑，3 = 隐藏。</summary>
    public int SubtitleMode
    {
        get => _subtitleMode;
        set => SetProperty(ref _subtitleMode, Math.Clamp(value, 0, 3));
    }

    public double LyricsOffsetSeconds
    {
        get => _lyricsOffsetSeconds;
        set => SetProperty(ref _lyricsOffsetSeconds, Math.Clamp(value, -10, 10));
    }

    public bool ShowCover
    {
        get => _showCover;
        set => SetProperty(ref _showCover, value);
    }

    public double CoverSize
    {
        get => _coverSize;
        set => SetProperty(ref _coverSize, Math.Clamp(value, 20, 40));
    }

    public double CoverCornerRadius
    {
        get => _coverCornerRadius;
        set => SetProperty(ref _coverCornerRadius, Math.Clamp(value, 0, 16));
    }

    public bool ShowProgress
    {
        get => _showProgress;
        set => SetProperty(ref _showProgress, value);
    }

    public double ProgressHeight
    {
        get => _progressHeight;
        set => SetProperty(ref _progressHeight, Math.Clamp(value, 2, 6));
    }

    public bool HideWhenIdle
    {
        get => _hideWhenIdle;
        set => SetProperty(ref _hideWhenIdle, value);
    }

    public int ThumbnailTimeoutMilliseconds
    {
        get => _thumbnailTimeoutMilliseconds;
        set => SetProperty(ref _thumbnailTimeoutMilliseconds, Math.Clamp(value, 200, 5000));
    }

    public int LyricsRequestTimeoutSeconds
    {
        get => _lyricsRequestTimeoutSeconds;
        set => SetProperty(ref _lyricsRequestTimeoutSeconds, Math.Clamp(value, 1, 30));
    }

    public int ProgressRefreshIntervalMilliseconds
    {
        get => _progressRefreshIntervalMilliseconds;
        set => SetProperty(ref _progressRefreshIntervalMilliseconds, Math.Clamp(value, 100, 2000));
    }

    public void ResetToDefaults()
    {
        EnableOnlineLyrics = true;
        EnableNetEaseLyrics = true;
        NetEaseLyricsApiUrl = DefaultNetEaseLyricsApiUrl;
        NetEaseLyricsTranslation = false;
        ShowLyricsSource = true;
        LyricsDirectory = DefaultLyricsDirectory;
        TitleFontSize = 14;
        LyricsFontSize = 18;
        LyricsSemiBold = true;
        LyricAlignment = 0;
        SubtitleMode = 0;
        LyricsOffsetSeconds = 0;
        ShowCover = true;
        CoverSize = 32;
        CoverCornerRadius = 8;
        ShowProgress = true;
        ProgressHeight = 3;
        HideWhenIdle = false;
        ThumbnailTimeoutMilliseconds = 1500;
        LyricsRequestTimeoutSeconds = 6;
        ProgressRefreshIntervalMilliseconds = 250;
    }
}
