using ClassIsland.Shared.Helpers;
using LyricsClassIsland.Models;
using Xunit;

namespace LyricsClassIsland.Tests;

public class PluginSettingsPersistenceTests
{
    [Fact]
    public void Settings_RoundTripThroughConfigureFileHelper()
    {
        var path = Path.Combine(Path.GetTempPath(), $"plugin-settings-{Guid.NewGuid():N}.json");
        try
        {
            var expected = new PluginSettings
            {
                EnableOnlineLyrics = false,
                EnableNetEaseLyrics = false,
                NetEaseLyricsApiUrl = "",
                NetEaseLyricsTranslation = true,
                ShowLyricsSource = false,
                LyricsDirectory = @"D:\Lyrics",
                LyricsFontSize = 20,
                ThumbnailTimeoutMilliseconds = 800,
                LyricsRequestTimeoutSeconds = 4,
                ProgressRefreshIntervalMilliseconds = 500
            };

            ConfigureFileHelper.SaveConfig(path, expected);
            var actual = ConfigureFileHelper.LoadConfig<PluginSettings>(path);

            Assert.NotNull(actual);
            Assert.False(actual.EnableOnlineLyrics);
            Assert.False(actual.EnableNetEaseLyrics);
            Assert.Equal(string.Empty, actual.NetEaseLyricsApiUrl);
            Assert.True(actual.NetEaseLyricsTranslation);
            Assert.False(actual.ShowLyricsSource);
            Assert.Equal(@"D:\Lyrics", actual.LyricsDirectory);
            Assert.Equal(20, actual.LyricsFontSize);
            Assert.Equal(800, actual.ThumbnailTimeoutMilliseconds);
            Assert.Equal(4, actual.LyricsRequestTimeoutSeconds);
            Assert.Equal(500, actual.ProgressRefreshIntervalMilliseconds);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
