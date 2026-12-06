using System.ComponentModel;
using Avalonia.Threading;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;

namespace LyricsClassIsland.ViewModels;

public sealed class MediaLyricsViewModel(
    MediaSessionService mediaSessionService,
    LyricsProvider lyricsProvider,
    PluginSettings pluginSettings) : INotifyPropertyChanged
{
    private readonly PluginSettings _globalSettings = pluginSettings;
    private MediaLyricsSettings? _settings;
    private EffectiveMediaLyricsSettings? _effectiveSettings;
    private MediaSnapshot _snapshot = mediaSessionService.Current;
    private CancellationTokenSource? _lyricsCancellation;
    private LyricsDocument? _lyrics;
    private string _lyricsSourceLabel = string.Empty;
    private string _lyricsTrackKey = string.Empty;
    private bool _isActive;

    private string _title = "等待媒体信息";
    private string _artist = string.Empty;
    private string _album = string.Empty;
    private string _mediaSubtitle = string.Empty;
    private string _statusMessage = "正在连接 Windows 媒体会话…";
    private string _playbackStatus = string.Empty;
    private string _previousLyric = string.Empty;
    private string _currentLyric = string.Empty;
    private string _nextLyric = string.Empty;
    private string _positionText = "0:00";
    private string _durationText = "0:00";
    private Avalonia.Media.Imaging.Bitmap? _cover;
    private bool _hasMedia;
    private bool _showContent = true;
    private bool _showCover;
    private bool _showProgress;
    private bool _hasCover;
    private double _coverColumnSpacing = 10;
    private double _titleFontSize = 14;
    private double _lyricsFontSize = 18;
    private Avalonia.Media.FontWeight _lyricsFontWeight = Avalonia.Media.FontWeight.SemiBold;
    private Avalonia.Media.TextAlignment _lyricsAlignment = Avalonia.Media.TextAlignment.Right;
    private double _coverSize = 32;
    private Avalonia.CornerRadius _coverCornerRadius = new(8);
    private double _progressHeight = 3;
    private double _progress;

    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public string Artist
    {
        get => _artist;
        private set
        {
            if (SetProperty(ref _artist, value))
            {
                UpdateMediaSubtitle();
            }
        }
    }

    public string Album
    {
        get => _album;
        private set
        {
            if (SetProperty(ref _album, value))
            {
                UpdateMediaSubtitle();
            }
        }
    }

    public string MediaSubtitle
    {
        get => _mediaSubtitle;
        private set => SetProperty(ref _mediaSubtitle, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string PlaybackStatus
    {
        get => _playbackStatus;
        private set => SetProperty(ref _playbackStatus, value);
    }

    public string PreviousLyric
    {
        get => _previousLyric;
        private set => SetProperty(ref _previousLyric, value);
    }

    public string CurrentLyric
    {
        get => _currentLyric;
        private set => SetProperty(ref _currentLyric, value);
    }

    public string NextLyric
    {
        get => _nextLyric;
        private set => SetProperty(ref _nextLyric, value);
    }

    public string PositionText
    {
        get => _positionText;
        private set => SetProperty(ref _positionText, value);
    }

    public string DurationText
    {
        get => _durationText;
        private set => SetProperty(ref _durationText, value);
    }

    public Avalonia.Media.Imaging.Bitmap? Cover
    {
        get => _cover;
        private set => SetProperty(ref _cover, value);
    }

    public bool HasMedia
    {
        get => _hasMedia;
        private set => SetProperty(ref _hasMedia, value);
    }

    public bool ShowContent
    {
        get => _showContent;
        private set => SetProperty(ref _showContent, value);
    }

    public bool ShowCover
    {
        get => _showCover;
        private set => SetProperty(ref _showCover, value);
    }

    public bool ShowProgress
    {
        get => _showProgress;
        private set => SetProperty(ref _showProgress, value);
    }

    public bool HasCover
    {
        get => _hasCover;
        private set => SetProperty(ref _hasCover, value);
    }

    public double CoverColumnSpacing
    {
        get => _coverColumnSpacing;
        private set => SetProperty(ref _coverColumnSpacing, value);
    }

    public double LyricsFontSize
    {
        get => _lyricsFontSize;
        private set => SetProperty(ref _lyricsFontSize, value);
    }

    public double TitleFontSize
    {
        get => _titleFontSize;
        private set => SetProperty(ref _titleFontSize, value);
    }

    public Avalonia.Media.FontWeight LyricsFontWeight
    {
        get => _lyricsFontWeight;
        private set => SetProperty(ref _lyricsFontWeight, value);
    }

    public Avalonia.Media.TextAlignment LyricsAlignment
    {
        get => _lyricsAlignment;
        private set => SetProperty(ref _lyricsAlignment, value);
    }

    public double CoverSize
    {
        get => _coverSize;
        private set => SetProperty(ref _coverSize, value);
    }

    public Avalonia.CornerRadius CoverCornerRadius
    {
        get => _coverCornerRadius;
        private set => SetProperty(ref _coverCornerRadius, value);
    }

    public double ProgressHeight
    {
        get => _progressHeight;
        private set => SetProperty(ref _progressHeight, value);
    }

    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public void Start(MediaLyricsSettings settings)
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        _settings = settings;
        _effectiveSettings = EffectiveMediaLyricsSettings.Resolve(settings, _globalSettings);
        _snapshot = mediaSessionService.Current;
        _lyricsTrackKey = string.Empty;
        _lyrics = null;
        _settings.PropertyChanged += OnSettingsPropertyChanged;
        _globalSettings.PropertyChanged += OnGlobalSettingsPropertyChanged;
        mediaSessionService.StateChanged += OnMediaStateChanged;
        ApplyVisualSettings();
        mediaSessionService.Start();
        Dispatcher.UIThread.Post(() => ApplyMedia(_snapshot));
    }

    public void Stop()
    {
        if (!_isActive)
        {
            return;
        }

        _isActive = false;
        if (_settings != null)
        {
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
        }

        mediaSessionService.StateChanged -= OnMediaStateChanged;
        _globalSettings.PropertyChanged -= OnGlobalSettingsPropertyChanged;
        _lyricsCancellation?.Cancel();
        _lyricsCancellation = null;
        _lyricsTrackKey = string.Empty;
        _lyrics = null;
        _lyricsSourceLabel = string.Empty;
    }

    private void OnMediaStateChanged(object? sender, MediaSnapshot snapshot)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_isActive)
            {
                ApplyMedia(snapshot);
            }
        });
    }

    private void ApplyMedia(MediaSnapshot snapshot)
    {
        if (!_isActive)
        {
            return;
        }

        _snapshot = snapshot;
        HasMedia = snapshot.HasMedia;
        Cover = snapshot.Thumbnail;
        HasCover = snapshot.Thumbnail != null;
        PositionText = FormatTime(snapshot.Position);
        DurationText = FormatTime(snapshot.Duration);
        Progress = snapshot.Duration > TimeSpan.Zero
            ? Math.Clamp(snapshot.Position.TotalMilliseconds / snapshot.Duration.TotalMilliseconds * 100d, 0d, 100d)
            : 0d;
        ApplyVisualSettings();

        if (!snapshot.HasMedia)
        {
            _lyricsCancellation?.Cancel();
            _lyricsTrackKey = string.Empty;
            _lyrics = null;
            _lyricsSourceLabel = string.Empty;
            Title = string.IsNullOrWhiteSpace(snapshot.ErrorMessage) ? "暂无正在播放的媒体" : "媒体会话不可用";
            Artist = string.Empty;
            Album = string.Empty;
            PlaybackStatus = string.Empty;
            StatusMessage = string.IsNullOrWhiteSpace(snapshot.ErrorMessage)
                ? "请先在音乐播放器中播放一首歌曲"
                : snapshot.ErrorMessage;
            PreviousLyric = string.Empty;
            CurrentLyric = "等待歌曲播放";
            NextLyric = string.Empty;
            UpdateMediaSubtitle();
            return;
        }

        Title = snapshot.Title;
        Artist = snapshot.Artist;
        Album = snapshot.AlbumTitle;
        PlaybackStatus = snapshot.IsPlaying ? "正在播放" : "已暂停";

        if (snapshot.TrackKey != _lyricsTrackKey)
        {
            _lyricsTrackKey = snapshot.TrackKey;
            _lyrics = null;
            _lyricsSourceLabel = string.Empty;
            StatusMessage = "正在匹配歌词…";
            _ = LoadLyricsAsync(snapshot, _lyricsTrackKey);
        }

        UpdateMediaSubtitle();
        UpdateLyricLines();
    }

    private async Task LoadLyricsAsync(MediaSnapshot snapshot, string trackKey)
    {
        if (_effectiveSettings == null)
        {
            return;
        }

        _lyricsCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _lyricsCancellation = cancellation;
        try
        {
            var result = await lyricsProvider.ResolveAsync(snapshot, _effectiveSettings, cancellation.Token).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isActive || trackKey != _lyricsTrackKey || cancellation.IsCancellationRequested)
                {
                    return;
                }

                _lyrics = result.Document;
                _lyricsSourceLabel = result.Document?.SourceLabel ?? string.Empty;
                StatusMessage = result.StatusMessage;
                UpdateMediaSubtitle();
                UpdateLyricLines();
            });
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_isActive && trackKey == _lyricsTrackKey)
                {
                    StatusMessage = "歌词加载失败，可以添加本地 LRC 文件。";
                    UpdateLyricLines();
                }
            });
        }
        finally
        {
            if (ReferenceEquals(_lyricsCancellation, cancellation))
            {
                _lyricsCancellation = null;
            }

            cancellation.Dispose();
        }
    }

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_isActive || _settings == null)
            {
                return;
            }

            _effectiveSettings = EffectiveMediaLyricsSettings.Resolve(_settings, _globalSettings);
            ApplyVisualSettings();
        });
    }

    private void OnGlobalSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_isActive || _settings == null)
            {
                return;
            }

            _effectiveSettings = EffectiveMediaLyricsSettings.Resolve(_settings, _globalSettings);
            ApplyVisualSettings();
            if (e.PropertyName is nameof(PluginSettings.EnableOnlineLyrics)
                or nameof(PluginSettings.EnableNetEaseLyrics)
                or nameof(PluginSettings.NetEaseLyricsApiUrl)
                or nameof(PluginSettings.NetEaseLyricsTranslation)
                or nameof(PluginSettings.LyricsDirectory))
            {
                if (_snapshot.HasMedia)
                {
                    _lyricsTrackKey = _snapshot.TrackKey;
                    _lyrics = null;
                    _ = LoadLyricsAsync(_snapshot, _lyricsTrackKey);
                }
            }
            else if (e.PropertyName == nameof(PluginSettings.LyricsOffsetSeconds))
            {
                UpdateLyricLines();
            }
            else if (e.PropertyName == nameof(PluginSettings.ShowLyricsSource))
            {
                UpdateMediaSubtitle();
            }
        });
    }

    private void UpdateMediaSubtitle()
    {
        var mode = _effectiveSettings?.SubtitleMode ?? 0;
        var parts = new List<string>();
        switch (mode)
        {
            case 1:
                AddSubtitlePart(parts, Artist);
                break;
            case 2:
                AddSubtitlePart(parts, Album);
                break;
            case 3:
                break;
            default:
                AddSubtitlePart(parts, Artist);
                AddSubtitlePart(parts, Album);
                break;
        }

        AppendLyricsSource(parts);

        MediaSubtitle = string.Join(" · ", parts);
    }

    private void AppendLyricsSource(List<string> parts)
    {
        // 来源只在歌词命中后存在，直接追加，不参与上面的歌名/歌手去重。
        if (_effectiveSettings is { ShowLyricsSource: true } && _lyricsSourceLabel.Length > 0)
        {
            parts.Add(_lyricsSourceLabel);
        }
    }

    private void AddSubtitlePart(List<string> parts, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        // 歌名、歌手、专辑重复时不再重复展示（如专辑与歌名同名）。
        if (parts.Any(existing => string.Equals(existing, value, StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(value, Title, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        parts.Add(value);
    }

    private void ApplyVisualSettings()
    {
        if (_effectiveSettings == null)
        {
            return;
        }

        ShowCover = _effectiveSettings.ShowCover;
        CoverColumnSpacing = _effectiveSettings.ShowCover ? 10 : 0;
        ShowProgress = _effectiveSettings.ShowProgress;
        TitleFontSize = _effectiveSettings.TitleFontSize;
        LyricsFontSize = _effectiveSettings.LyricsFontSize;
        LyricsFontWeight = _effectiveSettings.LyricsSemiBold
            ? Avalonia.Media.FontWeight.SemiBold
            : Avalonia.Media.FontWeight.Normal;
        LyricsAlignment = _effectiveSettings.LyricAlignment == 1
            ? Avalonia.Media.TextAlignment.Left
            : Avalonia.Media.TextAlignment.Right;
        CoverSize = _effectiveSettings.CoverSize;
        CoverCornerRadius = new Avalonia.CornerRadius(_effectiveSettings.CoverCornerRadius);
        ProgressHeight = _effectiveSettings.ProgressHeight;
        ShowContent = !_effectiveSettings.HideWhenIdle || HasMedia;
        UpdateMediaSubtitle();
    }

    private void UpdateLyricLines()
    {
        if (_lyrics == null || _lyrics.Lines.Count == 0)
        {
            PreviousLyric = string.Empty;
            CurrentLyric = _lyrics?.Instrumental == true
                ? "纯音乐，请欣赏"
                : StatusMessage.StartsWith("正在", StringComparison.Ordinal) ? "正在匹配歌词…" : "未找到歌词";
            NextLyric = string.Empty;
            return;
        }

        var offset = TimeSpan.FromSeconds(_effectiveSettings?.LyricsOffsetSeconds ?? 0);
        var index = _lyrics.GetActiveLineIndex(_snapshot.Position + offset, _snapshot.Duration);
        PreviousLyric = index > 0 ? _lyrics.Lines[index - 1].Text : string.Empty;
        CurrentLyric = index >= 0 ? _lyrics.Lines[index].Text : string.Empty;
        NextLyric = index >= 0 && index + 1 < _lyrics.Lines.Count ? _lyrics.Lines[index + 1].Text : string.Empty;
    }

    private static string FormatTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            time = TimeSpan.Zero;
        }

        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes}:{time.Seconds:00}";
    }

    private bool SetProperty<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        return true;
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}
