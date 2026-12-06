using System.ComponentModel;
using System.Reflection;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using LyricsClassIsland.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LyricsClassIsland.Tests;

public class MediaLyricsViewModelTests
{
    [Fact]
    public void ViewModel_ImplementsPropertyChangeNotification()
    {
        var globalSettings = new PluginSettings();
        var media = new MediaSessionService(globalSettings, NullLogger<MediaSessionService>.Instance);
        var lyrics = new LyricsProvider(
            new LocalLyricsResolver(),
            new LrclibClient(globalSettings),
            new NetEaseLyricsClient(globalSettings),
            NullLogger<LyricsProvider>.Instance);
        var viewModel = new MediaLyricsViewModel(media, lyrics, globalSettings);

        Assert.IsAssignableFrom<INotifyPropertyChanged>(viewModel);
        Assert.Equal(14, viewModel.TitleFontSize);
        Assert.Equal(18, viewModel.LyricsFontSize);
        Assert.Equal(Avalonia.Media.FontWeight.SemiBold, viewModel.LyricsFontWeight);
        Assert.Equal(Avalonia.Media.TextAlignment.Right, viewModel.LyricsAlignment);
        Assert.Equal(32, viewModel.CoverSize);
        Assert.Equal(new Avalonia.CornerRadius(8), viewModel.CoverCornerRadius);
        Assert.Equal(3, viewModel.ProgressHeight);
        Assert.Equal(10, viewModel.CoverColumnSpacing);
    }

    [Fact]
    public void MediaSubtitle_AppendsLyricsSourceOnlyWhenEnabled()
    {
        var globalSettings = new PluginSettings { ShowLyricsSource = true, SubtitleMode = 0 };
        var viewModel = CreateViewModel(globalSettings);
        ResolveEffective(viewModel, globalSettings);
        SetField(viewModel, "_title", "歌曲");
        SetField(viewModel, "_artist", "歌手");
        SetField(viewModel, "_album", "专辑");
        SetField(viewModel, "_lyricsSourceLabel", "LRCLIB");

        InvokeUpdateMediaSubtitle(viewModel);
        Assert.Equal("歌手 · 专辑 · LRCLIB", viewModel.MediaSubtitle);

        globalSettings.ShowLyricsSource = false;
        ResolveEffective(viewModel, globalSettings);
        InvokeUpdateMediaSubtitle(viewModel);
        Assert.Equal("歌手 · 专辑", viewModel.MediaSubtitle);

        // 副标题设为“不显示”时仍单独显示来源。
        globalSettings.ShowLyricsSource = true;
        globalSettings.SubtitleMode = 3;
        ResolveEffective(viewModel, globalSettings);
        InvokeUpdateMediaSubtitle(viewModel);
        Assert.Equal("LRCLIB", viewModel.MediaSubtitle);

        // 歌词未命中时没有来源可显示。
        SetField(viewModel, "_lyricsSourceLabel", string.Empty);
        InvokeUpdateMediaSubtitle(viewModel);
        Assert.Equal(string.Empty, viewModel.MediaSubtitle);
    }

    private static void ResolveEffective(MediaLyricsViewModel viewModel, PluginSettings globalSettings) =>
        SetField(viewModel, "_effectiveSettings", EffectiveMediaLyricsSettings.Resolve(new MediaLyricsSettings(), globalSettings));

    private static MediaLyricsViewModel CreateViewModel(PluginSettings globalSettings)
    {
        var media = new MediaSessionService(globalSettings, NullLogger<MediaSessionService>.Instance);
        var lyrics = new LyricsProvider(
            new LocalLyricsResolver(),
            new LrclibClient(globalSettings),
            new NetEaseLyricsClient(globalSettings),
            NullLogger<LyricsProvider>.Instance);
        return new MediaLyricsViewModel(media, lyrics, globalSettings);
    }

    private static void SetField(MediaLyricsViewModel viewModel, string fieldName, object value)
    {
        typeof(MediaLyricsViewModel)
            .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(viewModel, value);
    }

    private static void InvokeUpdateMediaSubtitle(MediaLyricsViewModel viewModel)
    {
        typeof(MediaLyricsViewModel)
            .GetMethod("UpdateMediaSubtitle", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, null);
    }
}
