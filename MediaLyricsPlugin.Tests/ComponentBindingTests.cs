using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassIsland.Core.Abstractions.Controls;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using LyricsClassIsland.ViewModels;
using LyricsClassIsland.Views;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LyricsClassIsland.Tests;

public class ComponentBindingTests
{
    private static readonly object InitializationGate = new();
    private static bool _initialized;

    [Fact]
    public void Views_AnchorDataContextWhenHostOverridesComponentDataContext()
    {
        EnsureInitialized();
        using var media = new MediaSessionService(new PluginSettings(), NullLogger<MediaSessionService>.Instance);
        var component = CreateComponent(media);
        component.DataContext = new object();
        var componentWindow = new Window
        {
            Width = 400,
            Height = 300,
            Content = component
        };
        componentWindow.Show();
        Dispatcher.UIThread.RunJobs();

        var componentRoot = Assert.IsType<Border>(component.Content);
        Assert.Same(component, componentRoot.DataContext);
        var title = Assert.Single(componentRoot.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("media-title"));
        var subtitle = Assert.Single(componentRoot.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("media-subtitle"));
        Assert.Equal(Avalonia.Media.FontWeight.SemiBold, title.FontWeight);
        Assert.Equal(11, subtitle.FontSize);
        componentWindow.Close();

        var globalSettings = new PluginSettings { ShowCover = false };
        var settingsControl = new MediaLyricsSettingsControl(globalSettings);
        Assert.Null(settingsControl.Background);
        typeof(ComponentBase).GetProperty("SettingsInternal", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(settingsControl, new MediaLyricsSettings());
        settingsControl.DataContext = new object();
        var settingsWindow = new Window
        {
            Width = 400,
            Height = 300,
            Content = settingsControl
        };
        settingsWindow.Show();
        Dispatcher.UIThread.RunJobs();

        var settingsRoot = Assert.IsType<ScrollViewer>(settingsControl.Content);
        var settingsViewModel = Assert.IsType<MediaLyricsComponentSettingsViewModel>(settingsRoot.DataContext);
        var settingsStack = Assert.Single(settingsRoot.GetVisualDescendants().OfType<StackPanel>(), panel => panel.Classes.Contains("component-settings-container"));
        Assert.DoesNotContain("settings-stack", settingsStack.Classes);
        Assert.False(settingsViewModel.EffectiveShowCover);
        settingsWindow.Close();
    }

    [Fact]
    public void Component_BlendsWithIslandThemeWithoutSelfPaintedCard()
    {
        EnsureInitialized();
        using var media = new MediaSessionService(new PluginSettings(), NullLogger<MediaSessionService>.Instance);
        var component = CreateComponent(media);
        var window = new Window
        {
            Width = 400,
            Height = 100,
            Content = component
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // 组件不自带卡片背景，跟随主界面主题显示
        var root = Assert.IsType<Border>(component.Content);
        Assert.Null(root.Background);
        Assert.Null(root.BorderBrush);
        Assert.Equal(default(Thickness), root.BorderThickness);
        Assert.Equal(default(Thickness), root.Padding);
        Assert.Equal(0, root.BoxShadow.Count);

        var title = Assert.Single(root.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("media-title"));
        var subtitle = Assert.Single(root.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("media-subtitle"));
        var lyric = Assert.Single(root.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("media-lyric"));
        Assert.Equal(14, title.FontSize);
        Assert.Equal(Avalonia.Media.FontWeight.SemiBold, title.FontWeight);
        Assert.Equal(11, subtitle.FontSize);
        Assert.Equal(18, lyric.FontSize);
        Assert.Equal(Avalonia.Media.FontWeight.SemiBold, lyric.FontWeight);
        Assert.Equal(Avalonia.Media.TextAlignment.Right, lyric.TextAlignment);

        var cover = Assert.Single(root.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("media-cover"));
        Assert.Equal(new CornerRadius(8), cover.CornerRadius);
        Assert.Equal(32, cover.Width);
        Assert.Equal(32, cover.Height);

        var progress = Assert.Single(root.GetVisualDescendants().OfType<ProgressBar>(), bar => bar.Classes.Contains("media-progress"));
        Assert.Equal(3, progress.Height);
        Assert.Equal(new Thickness(0, 3, 0, 1), progress.Margin);
        window.Close();
    }

    [Fact]
    public void PluginSettingsPage_AnchorsDataContextAndShowsAllSections()
    {
        EnsureInitialized();
        var page = new MediaLyricsSettingsPage(new PluginSettings());
        Assert.Null(page.Background);
        page.DataContext = new object();
        var window = new Window
        {
            Width = 760,
            Height = 620,
            Content = page
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var root = Assert.IsType<ScrollViewer>(page.Content);
        Assert.Same(page, root.DataContext);
        var sections = root.GetVisualDescendants()
            .OfType<StackPanel>()
            .Where(panel => panel.Classes.Contains("media-settings-section"))
            .ToList();
        Assert.Equal(4, sections.Count);
        Assert.Equal(new[] { "歌词来源", "文字显示", "封面与进度", "高级" }, sections.Select(section => section.Children.OfType<TextBlock>().Last().Text));
        Assert.Empty(root.GetVisualDescendants().OfType<TabControl>());
        var expanders = root.GetVisualDescendants().OfType<global::FluentAvalonia.UI.Controls.SettingsExpander>().ToList();
        Assert.Equal(19, expanders.Count);
        Assert.Contains(expanders, expander => expander.Header as string == "显示歌词来源");
        window.Close();
    }

    [Fact]
    public void Component_FitsClassIslandStripConstraints()
    {
        EnsureInitialized();
        using var media = new MediaSessionService(new PluginSettings(), NullLogger<MediaSessionService>.Instance);
        var component = CreateComponent(media);
        var root = Assert.IsType<Border>(component.Content);
        root.DataContext = component;
        const string longTitle = "iPhone 18 Pro Max不是苹果今年行 是乱世容易出枭雄";
        const string longSubtitle = "非常长的歌手名称 · 非常长的专辑名称 · 非常长的版本说明";
        const string longLyric = "这是一行非常非常长的同步歌词，用于验证在有限宽度下不会溢出卡片";
        SetViewModelProperty(component, "Title", longTitle);
        SetViewModelProperty(component, "MediaSubtitle", longSubtitle);
        SetViewModelProperty(component, "CurrentLyric", longLyric);

        var grid = Assert.IsType<Grid>(root.Child);
        foreach (var showCover in new[] { true, false })
        foreach (var showProgress in new[] { true, false })
        foreach (var fontSize in new[] { 14d, 20d })
        foreach (var width in new[] { 280, 360, 657 })
        {
            component.Settings.ShowCover = showCover;
            component.Settings.ShowProgress = showProgress;
            component.Settings.LyricsFontSize = fontSize;
            Dispatcher.UIThread.RunJobs();

            root.Measure(new Size(width, double.PositiveInfinity));
            Assert.InRange(root.DesiredSize.Height, 0, 51);
            Assert.InRange(root.DesiredSize.Width, 0, width);
            root.Arrange(new Rect(0, 0, width, 51));

            foreach (var child in grid.Children.OfType<Control>())
            {
                Assert.True(child.Bounds.Left >= -0.5, $"{child.GetType().Name} 超出左边界");
                Assert.True(child.Bounds.Right <= width + 0.5, $"{child.GetType().Name} 超出右边界");
                Assert.True(child.Bounds.Bottom <= 51.5, $"{child.GetType().Name} 超出底部边界");
            }

            var lyric = Assert.Single(grid.Children.OfType<TextBlock>(), text => text.Text == longLyric);
            Assert.Equal(longLyric, ToolTip.GetTip(lyric));
        }

        component.Settings.ShowCover = true;
        component.Settings.ShowProgress = true;
        component.Settings.TitleFontSize = 18;
        component.Settings.CoverSize = 40;
        var globalSettings = (PluginSettings)typeof(MediaLyricsViewModel)
            .GetField("_globalSettings", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(component.ViewModel)!;
        globalSettings.ProgressHeight = 6;
        Dispatcher.UIThread.RunJobs();
        root.Measure(new Size(280, double.PositiveInfinity));
        Assert.InRange(root.DesiredSize.Height, 0, 51);
    }

    private static void SetViewModelProperty(MediaLyricsComponent component, string propertyName, object value)
    {
        component.ViewModel.GetType().GetProperty(propertyName)!.SetValue(component.ViewModel, value);
    }

    private static MediaLyricsComponent CreateComponent(MediaSessionService media)
    {
        var settings = new PluginSettings();
        var lyrics = new LyricsProvider(
            new LocalLyricsResolver(),
            new LrclibClient(settings),
            new NetEaseLyricsClient(settings),
            NullLogger<LyricsProvider>.Instance);
        var component = new MediaLyricsComponent(media, lyrics, new PluginSettings());
        typeof(ComponentBase).GetProperty("SettingsInternal", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(component, new MediaLyricsSettings());
        typeof(MediaSessionService).GetField("_started", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(media, 1);
        return component;
    }

    private static void EnsureInitialized()
    {
        lock (InitializationGate)
        {
            if (_initialized)
            {
                return;
            }

            AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
            _initialized = true;
        }
    }
}
