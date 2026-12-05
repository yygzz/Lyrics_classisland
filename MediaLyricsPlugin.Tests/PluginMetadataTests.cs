using System.Reflection;
using ClassIsland.Core.Attributes;
using LyricsClassIsland.Views;
using Xunit;

namespace LyricsClassIsland.Tests;

public class PluginMetadataTests
{
    [Fact]
    public void Component_DeclaresLinearIconAndDetailedDescription()
    {
        var attribute = typeof(MediaLyricsComponent).GetCustomAttributesData()
            .Single(item => item.AttributeType == typeof(ComponentInfo));

        Assert.Equal("\uE9B0", attribute.ConstructorArguments[2].Value);
        var description = Assert.IsType<string>(attribute.ConstructorArguments[3].Value);
        Assert.Contains("LRC", description);
        Assert.Contains("LRCLIB", description);
    }

    [Fact]
    public void SettingsPage_DeclaresStableIdAndLinearIcons()
    {
        var info = typeof(MediaLyricsSettingsPage).GetCustomAttributes(typeof(SettingsPageInfo), false)
            .Cast<SettingsPageInfo>().Single();

        Assert.Equal("lyricsclassisland.settings", info.Id);
        Assert.Equal("媒体歌词", info.Name);
        Assert.NotEmpty(info.UnSelectedIconGlyph);
        Assert.NotEmpty(info.SelectedIconGlyph);
    }
}
