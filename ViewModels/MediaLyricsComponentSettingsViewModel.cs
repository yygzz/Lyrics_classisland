using System.ComponentModel;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.ViewModels;

public sealed class MediaLyricsComponentSettingsViewModel : ObservableObject, IDisposable
{
    private readonly MediaLyricsSettings _settings;
    private readonly PluginSettings _globalSettings;

    public MediaLyricsComponentSettingsViewModel(MediaLyricsSettings settings, PluginSettings globalSettings)
    {
        _settings = settings;
        _globalSettings = globalSettings;
        _settings.PropertyChanged += OnSettingsChanged;
        _globalSettings.PropertyChanged += OnSettingsChanged;
    }

    public bool FollowGlobalShowCover
    {
        get => !_settings.ShowCover.HasValue;
        set
        {
            _settings.ShowCover = value ? null : _globalSettings.ShowCover;
            RaiseAll();
        }
    }

    public bool EffectiveShowCover
    {
        get => _settings.ShowCover ?? _globalSettings.ShowCover;
        set
        {
            _settings.ShowCover = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalShowProgress
    {
        get => !_settings.ShowProgress.HasValue;
        set
        {
            _settings.ShowProgress = value ? null : _globalSettings.ShowProgress;
            RaiseAll();
        }
    }

    public bool EffectiveShowProgress
    {
        get => _settings.ShowProgress ?? _globalSettings.ShowProgress;
        set
        {
            _settings.ShowProgress = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalHideWhenIdle
    {
        get => !_settings.HideWhenIdle.HasValue;
        set
        {
            _settings.HideWhenIdle = value ? null : _globalSettings.HideWhenIdle;
            RaiseAll();
        }
    }

    public bool EffectiveHideWhenIdle
    {
        get => _settings.HideWhenIdle ?? _globalSettings.HideWhenIdle;
        set
        {
            _settings.HideWhenIdle = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalTitleFontSize
    {
        get => !_settings.TitleFontSize.HasValue;
        set
        {
            _settings.TitleFontSize = value ? null : _globalSettings.TitleFontSize;
            RaiseAll();
        }
    }

    public double EffectiveTitleFontSize
    {
        get => _settings.TitleFontSize ?? _globalSettings.TitleFontSize;
        set
        {
            _settings.TitleFontSize = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalLyricsFontSize
    {
        get => !_settings.LyricsFontSize.HasValue;
        set
        {
            _settings.LyricsFontSize = value ? null : _globalSettings.LyricsFontSize;
            RaiseAll();
        }
    }

    public double EffectiveLyricsFontSize
    {
        get => _settings.LyricsFontSize ?? _globalSettings.LyricsFontSize;
        set
        {
            _settings.LyricsFontSize = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalLyricsSemiBold
    {
        get => !_settings.LyricsSemiBold.HasValue;
        set
        {
            _settings.LyricsSemiBold = value ? null : _globalSettings.LyricsSemiBold;
            RaiseAll();
        }
    }

    public bool EffectiveLyricsSemiBold
    {
        get => _settings.LyricsSemiBold ?? _globalSettings.LyricsSemiBold;
        set
        {
            _settings.LyricsSemiBold = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalLyricAlignment
    {
        get => !_settings.LyricAlignment.HasValue;
        set
        {
            _settings.LyricAlignment = value ? null : _globalSettings.LyricAlignment;
            RaiseAll();
        }
    }

    public int EffectiveLyricAlignment
    {
        get => _settings.LyricAlignment ?? _globalSettings.LyricAlignment;
        set
        {
            _settings.LyricAlignment = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalSubtitleMode
    {
        get => !_settings.SubtitleMode.HasValue;
        set
        {
            _settings.SubtitleMode = value ? null : _globalSettings.SubtitleMode;
            RaiseAll();
        }
    }

    public int EffectiveSubtitleMode
    {
        get => _settings.SubtitleMode ?? _globalSettings.SubtitleMode;
        set
        {
            _settings.SubtitleMode = value;
            RaiseAll();
        }
    }

    public bool FollowGlobalCoverSize
    {
        get => !_settings.CoverSize.HasValue;
        set
        {
            _settings.CoverSize = value ? null : _globalSettings.CoverSize;
            RaiseAll();
        }
    }

    public double EffectiveCoverSize
    {
        get => _settings.CoverSize ?? _globalSettings.CoverSize;
        set
        {
            _settings.CoverSize = value;
            RaiseAll();
        }
    }

    public void ResetOverrides()
    {
        _settings.ShowCover = null;
        _settings.ShowProgress = null;
        _settings.HideWhenIdle = null;
        _settings.TitleFontSize = null;
        _settings.LyricsFontSize = null;
        _settings.LyricsSemiBold = null;
        _settings.LyricAlignment = null;
        _settings.SubtitleMode = null;
        _settings.CoverSize = null;
        RaiseAll();
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e) => RaiseAll();

    private void RaiseAll()
    {
        RaisePropertyChanged(nameof(FollowGlobalShowCover));
        RaisePropertyChanged(nameof(EffectiveShowCover));
        RaisePropertyChanged(nameof(FollowGlobalShowProgress));
        RaisePropertyChanged(nameof(EffectiveShowProgress));
        RaisePropertyChanged(nameof(FollowGlobalHideWhenIdle));
        RaisePropertyChanged(nameof(EffectiveHideWhenIdle));
        RaisePropertyChanged(nameof(FollowGlobalTitleFontSize));
        RaisePropertyChanged(nameof(EffectiveTitleFontSize));
        RaisePropertyChanged(nameof(FollowGlobalLyricsFontSize));
        RaisePropertyChanged(nameof(EffectiveLyricsFontSize));
        RaisePropertyChanged(nameof(FollowGlobalLyricsSemiBold));
        RaisePropertyChanged(nameof(EffectiveLyricsSemiBold));
        RaisePropertyChanged(nameof(FollowGlobalLyricAlignment));
        RaisePropertyChanged(nameof(EffectiveLyricAlignment));
        RaisePropertyChanged(nameof(FollowGlobalSubtitleMode));
        RaisePropertyChanged(nameof(EffectiveSubtitleMode));
        RaisePropertyChanged(nameof(FollowGlobalCoverSize));
        RaisePropertyChanged(nameof(EffectiveCoverSize));
    }

    public void Dispose()
    {
        _settings.PropertyChanged -= OnSettingsChanged;
        _globalSettings.PropertyChanged -= OnSettingsChanged;
    }
}
