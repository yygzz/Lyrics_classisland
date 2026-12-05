using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using LyricsClassIsland.ViewModels;

namespace LyricsClassIsland.Views;

[ComponentInfo("2CF0D38F-9028-4F9A-AA81-9E10BF8A1C9E", "媒体歌词", "\uE9B0", "显示当前播放的歌曲、歌手、专辑、封面与进度；优先本地 LRC，缺失时查询 LRCLIB，支持逐行同步、进度偏移和显示覆盖。")]
public partial class MediaLyricsComponent : ComponentBase<MediaLyricsSettings>
{
    private readonly MediaLyricsViewModel _viewModel;

    public MediaLyricsViewModel ViewModel => _viewModel;

    public MediaLyricsComponent(
        MediaSessionService mediaSessionService,
        LyricsProvider lyricsProvider,
        PluginSettings pluginSettings)
    {
        _viewModel = new MediaLyricsViewModel(mediaSessionService, lyricsProvider, pluginSettings);
        InitializeComponent();
        AttachedToVisualTree += (_, _) => _viewModel.Start(Settings);
        DetachedFromVisualTree += (_, _) => _viewModel.Stop();
    }
}
