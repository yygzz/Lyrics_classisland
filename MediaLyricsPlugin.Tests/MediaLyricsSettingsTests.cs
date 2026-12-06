using System.Text.Json;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaLyricsSettingsTests
{
    [Fact]
    public void PluginSettings_ClampsCompactAndPerformanceValues()
    {
        var settings = new PluginSettings();

        settings.TitleFontSize = 99;
        settings.LyricsFontSize = 40;
        settings.LyricsOffsetSeconds = 20;
        settings.LyricAlignment = 5;
        settings.SubtitleMode = 9;
        settings.CoverSize = 1;
        settings.CoverCornerRadius = 99;
        settings.ProgressHeight = 1;
        settings.ThumbnailTimeoutMilliseconds = 1;
        settings.LyricsRequestTimeoutSeconds = 100;
        settings.ProgressRefreshIntervalMilliseconds = 0;

        Assert.Equal(18, settings.TitleFontSize);
        Assert.Equal(20, settings.LyricsFontSize);
        Assert.Equal(10, settings.LyricsOffsetSeconds);
        Assert.Equal(1, settings.LyricAlignment);
        Assert.Equal(3, settings.SubtitleMode);
        Assert.Equal(20, settings.CoverSize);
        Assert.Equal(16, settings.CoverCornerRadius);
        Assert.Equal(2, settings.ProgressHeight);
        Assert.Equal(200, settings.ThumbnailTimeoutMilliseconds);
        Assert.Equal(30, settings.LyricsRequestTimeoutSeconds);
        Assert.Equal(100, settings.ProgressRefreshIntervalMilliseconds);
    }

    [Fact]
    public void EffectiveSettings_UsesGlobalDefaultsAndComponentOverrides()
    {
        var global = new PluginSettings
        {
            EnableNetEaseLyrics = false,
            NetEaseLyricsApiUrl = "http://127.0.0.1:3000",
            ShowLyricsSource = false,
            TitleFontSize = 14,
            LyricsFontSize = 18,
            LyricsSemiBold = true,
            LyricAlignment = 0,
            SubtitleMode = 0,
            ShowCover = false,
            CoverSize = 32,
            CoverCornerRadius = 6,
            ShowProgress = false,
            ProgressHeight = 4,
            HideWhenIdle = true
        };
        var component = new MediaLyricsSettings();

        var inherited = EffectiveMediaLyricsSettings.Resolve(component, global);
        Assert.False(inherited.EnableNetEaseLyrics);
        Assert.Equal("http://127.0.0.1:3000", inherited.NetEaseLyricsApiUrl);
        Assert.False(inherited.ShowLyricsSource);
        Assert.Equal(14, inherited.TitleFontSize);
        Assert.Equal(18, inherited.LyricsFontSize);
        Assert.True(inherited.LyricsSemiBold);
        Assert.Equal(0, inherited.LyricAlignment);
        Assert.Equal(0, inherited.SubtitleMode);
        Assert.False(inherited.ShowCover);
        Assert.Equal(32, inherited.CoverSize);
        Assert.Equal(6, inherited.CoverCornerRadius);
        Assert.False(inherited.ShowProgress);
        Assert.Equal(4, inherited.ProgressHeight);
        Assert.True(inherited.HideWhenIdle);

        component.TitleFontSize = 12;
        component.LyricsFontSize = 20;
        component.LyricsSemiBold = false;
        component.LyricAlignment = 1;
        component.SubtitleMode = 2;
        component.ShowCover = true;
        component.CoverSize = 40;
        component.ShowProgress = true;
        var overridden = EffectiveMediaLyricsSettings.Resolve(component, global);
        Assert.Equal(12, overridden.TitleFontSize);
        Assert.Equal(20, overridden.LyricsFontSize);
        Assert.False(overridden.LyricsSemiBold);
        Assert.Equal(1, overridden.LyricAlignment);
        Assert.Equal(2, overridden.SubtitleMode);
        Assert.True(overridden.ShowCover);
        Assert.Equal(40, overridden.CoverSize);
        // 封面圆角与进度条高度仅跟随全局，不可按组件覆盖。
        Assert.Equal(6, overridden.CoverCornerRadius);
        Assert.Equal(4, overridden.ProgressHeight);
        Assert.True(overridden.ShowProgress);
        // 歌词来源显示仅跟随全局，不可按组件覆盖。
        Assert.False(overridden.ShowLyricsSource);
    }

    [Fact]
    public void LegacyComponentSettings_RemainExplicitOverrides()
    {
        const string json = """
        {
          "ShowCover": true,
          "ShowProgress": false,
          "HideWhenIdle": true,
          "LyricsFontSize": 20,
          "EnableOnlineLyrics": false,
          "LyricsDirectory": "E:\\music\\Lyrics"
        }
        """;

        var settings = JsonSerializer.Deserialize<MediaLyricsSettings>(json)!;
        Assert.True(settings.ShowCover);
        Assert.False(settings.ShowProgress);
        Assert.True(settings.HideWhenIdle);
        Assert.Equal(20, settings.LyricsFontSize);

        var fresh = JsonSerializer.Deserialize<MediaLyricsSettings>("{}")!;
        Assert.Null(fresh.ShowCover);
        Assert.Null(fresh.ShowProgress);
        Assert.Null(fresh.HideWhenIdle);
        Assert.Null(fresh.LyricsFontSize);
    }

    [Fact]
    public void PluginSettings_DefaultLyricsDirectoryUsesDocumentsFolder()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Lyrics");
        Assert.Equal(expected, PluginSettings.DefaultLyricsDirectory);

        var settings = new PluginSettings();
        Assert.Equal(expected, settings.LyricsDirectory);

        settings.LyricsDirectory = @"E:\music\Lyrics";
        settings.ResetToDefaults();
        Assert.Equal(expected, settings.LyricsDirectory);
    }

    [Fact]
    public void PluginSettings_ResetRestoresDefaults()
    {
        var settings = new PluginSettings
        {
            EnableOnlineLyrics = false,
            EnableNetEaseLyrics = false,
            NetEaseLyricsApiUrl = "http://127.0.0.1:3000",
            NetEaseLyricsTranslation = true,
            ShowLyricsSource = false,
            TitleFontSize = 18,
            LyricsFontSize = 20,
            LyricsSemiBold = false,
            LyricAlignment = 1,
            SubtitleMode = 3,
            CoverSize = 40,
            CoverCornerRadius = 0,
            ProgressHeight = 6,
            ThumbnailTimeoutMilliseconds = 5000
        };

        settings.ResetToDefaults();

        Assert.True(settings.EnableOnlineLyrics);
        Assert.True(settings.EnableNetEaseLyrics);
        Assert.Equal(PluginSettings.DefaultNetEaseLyricsApiUrl, settings.NetEaseLyricsApiUrl);
        Assert.False(settings.NetEaseLyricsTranslation);
        Assert.True(settings.ShowLyricsSource);
        Assert.Equal(14, settings.TitleFontSize);
        Assert.Equal(18, settings.LyricsFontSize);
        Assert.True(settings.LyricsSemiBold);
        Assert.Equal(0, settings.LyricAlignment);
        Assert.Equal(0, settings.SubtitleMode);
        Assert.Equal(32, settings.CoverSize);
        Assert.Equal(8, settings.CoverCornerRadius);
        Assert.Equal(3, settings.ProgressHeight);
        Assert.Equal(1500, settings.ThumbnailTimeoutMilliseconds);
    }
}
