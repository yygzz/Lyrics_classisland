using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Shared.Helpers;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;
using LyricsClassIsland.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LyricsClassIsland;

[PluginEntrance]
public sealed class Plugin : PluginBase, IDisposable
{
    private readonly object _saveGate = new();
    private System.Timers.Timer? _saveTimer;
    private bool _disposed;

    public PluginSettings Settings { get; private set; } = new();

    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        Settings = ConfigureFileHelper.LoadConfig<PluginSettings>(
            Path.Combine(PluginConfigFolder, "Settings.json")) ?? new PluginSettings();
        _saveTimer = new System.Timers.Timer(300)
        {
            AutoReset = false
        };
        _saveTimer.Elapsed += (_, _) => SaveSettings();
        Settings.PropertyChanged += OnSettingsChanged;

        services.AddSingleton(Settings);
        services.AddSingleton<MediaSessionService>();
        services.AddSingleton<LocalLyricsResolver>();
        services.AddSingleton<LrclibClient>();
        services.AddSingleton<NetEaseLyricsClient>();
        services.AddSingleton<LyricsProvider>();
        services.AddComponent<MediaLyricsComponent, MediaLyricsSettingsControl>();
        services.AddSettingsPage<MediaLyricsSettingsPage>();
    }

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        lock (_saveGate)
        {
            if (_disposed || _saveTimer == null)
            {
                return;
            }

            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }

    private void SaveSettings()
    {
        lock (_saveGate)
        {
            if (!_disposed)
            {
                SaveSettingsCore();
            }
        }
    }

    private void SaveSettingsCore()
    {
        try
        {
            ConfigureFileHelper.SaveConfig(
                Path.Combine(PluginConfigFolder, "Settings.json"), Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    public void Dispose()
    {
        lock (_saveGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Settings.PropertyChanged -= OnSettingsChanged;
            _saveTimer?.Stop();
            _saveTimer?.Dispose();
            SaveSettingsCore();
        }
    }
}
