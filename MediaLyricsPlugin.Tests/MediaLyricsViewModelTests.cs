using System.ComponentModel;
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
}
