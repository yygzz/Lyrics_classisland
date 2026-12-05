using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Views;

[SettingsPageInfo("lyricsclassisland.settings", "媒体歌词", "\uE9B0", "\uE9B0")]
public partial class MediaLyricsSettingsPage : SettingsPageBase
{
    public PluginSettings Settings { get; }

    public MediaLyricsSettingsPage(PluginSettings settings)
    {
        Settings = settings;
        InitializeComponent();
    }

    private async void BrowseLyricsDirectory(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null)
        {
            return;
        }

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择 LRC 歌词目录",
            AllowMultiple = false
        });
        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            Settings.LyricsDirectory = path;
        }
    }

    private void ResetToDefaults(object? sender, RoutedEventArgs e)
    {
        Settings.ResetToDefaults();
    }
}
