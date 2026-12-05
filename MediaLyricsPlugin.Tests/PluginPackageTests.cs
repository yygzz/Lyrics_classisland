using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace LyricsClassIsland.Tests;

public class PluginPackageTests
{
    [Fact]
    public void Package_ContainsRequiredResources()
    {
        var root = FindRepositoryRoot();
        var packagePath = Path.Combine(root, "cipx", "MediaLyricsPlugin.cipx");
        Assert.True(File.Exists(packagePath), $"插件包不存在：{packagePath}");

        using var package = ZipFile.OpenRead(packagePath);
        var manifest = package.GetEntry("manifest.yml");
        Assert.NotNull(manifest);
        using var manifestStream = manifest!.Open();
        using var manifestReader = new StreamReader(manifestStream, Encoding.UTF8);
        var manifestText = manifestReader.ReadToEnd();
        Assert.Contains("version: 1.3.0.0", manifestText);
        Assert.Contains("icon: icon.png", manifestText);
        Assert.Contains("readme: README.md", manifestText);
        Assert.DoesNotContain("dependencies:", manifestText);
        var entranceAssembly = Regex.Match(manifestText, @"(?m)^entranceAssembly:\s*[""']?([^""'\r\n]+)[""']?\s*$").Groups[1].Value.Trim();
        Assert.False(string.IsNullOrWhiteSpace(entranceAssembly));
        var plugin = package.GetEntry(entranceAssembly);
        Assert.NotNull(plugin);
        Assert.True(plugin!.Length > 0);

        var icon = package.GetEntry("icon.png");
        Assert.NotNull(icon);

        using var stream = icon!.Open();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        Assert.True(bytes.Length > 8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal(256, (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19]);
        Assert.Equal(256, (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23]);

        var readme = package.GetEntry("README.md");
        Assert.NotNull(readme);
        using var readmeStream = readme!.Open();
        using var readmeReader = new StreamReader(readmeStream, Encoding.UTF8);
        Assert.Contains("## 安装", readmeReader.ReadToEnd());
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MediaLyricsPlugin.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("无法定位插件项目根目录。");
    }
}
