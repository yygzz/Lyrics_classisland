using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using LyricsClassIsland.Models;
using LyricsClassIsland.ViewModels;

namespace LyricsClassIsland.Views;

public partial class MediaLyricsSettingsControl : ComponentBase<MediaLyricsSettings>
{
    private readonly PluginSettings _globalSettings;
    private MediaLyricsComponentSettingsViewModel? _viewModel;

    public MediaLyricsSettingsControl(PluginSettings globalSettings)
    {
        _globalSettings = globalSettings;
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _viewModel = new MediaLyricsComponentSettingsViewModel(Settings, _globalSettings);
        DataContext = _viewModel;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _viewModel?.Dispose();
        _viewModel = null;
        DataContext = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void ResetOverrides(object? sender, RoutedEventArgs e)
    {
        _viewModel?.ResetOverrides();
    }
}
