using Xunit;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;

namespace LyricsClassIsland.Tests;

public class LrcParserTests
{
    [Fact]
    public void Parse_MultipleTimestampsAndOffset()
    {
        var document = LrcParser.Parse("[offset:500]\n[ti:Test]\n[00:01.00][00:03.50]Line\n", "test");

        Assert.True(document.IsSynced);
        Assert.Equal(2, document.Lines.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(500), document.Lines[0].Time);
        Assert.Equal(TimeSpan.FromSeconds(3), document.Lines[1].Time);
        Assert.All(document.Lines, line => Assert.Equal("Line", line.Text));
    }

    [Fact]
    public void Parse_PlainLyrics()
    {
        var document = LrcParser.Parse("first\n\nsecond\n", "test");

        Assert.False(document.IsSynced);
        Assert.Equal(["first", "second"], document.Lines.Select(line => line.Text));
    }

    [Fact]
    public void SourceLabel_ShortensKnownSources()
    {
        Assert.Equal("本地 LRC", LrcParser.Parse("[00:01.00]line\n", "本地 LRC · 歌手 - 歌曲名.lrc").SourceLabel);
        Assert.Equal("LRCLIB", new LyricsDocument([], true, false, "LRCLIB").SourceLabel);
        Assert.Equal("LRCLIB", new LyricsDocument([], false, false, "LRCLIB（无时间轴）").SourceLabel);
        Assert.Equal("网易云音乐", new LyricsDocument([], true, false, "网易云音乐").SourceLabel);
        Assert.Equal("网易云音乐", new LyricsDocument([], true, false, "网易云音乐 · 翻译").SourceLabel);
        Assert.Equal("自定义来源", new LyricsDocument([], false, false, "自定义来源").SourceLabel);
        Assert.Equal(string.Empty, LyricsDocument.Empty.SourceLabel);
    }

    [Fact]
    public void ActiveLine_UsesLatestTimestamp()
    {
        var document = LrcParser.Parse("[00:00]a\n[00:10]b\n[00:20]c\n", "test");

        Assert.Equal(0, document.GetActiveLineIndex(TimeSpan.Zero, TimeSpan.FromSeconds(30)));
        Assert.Equal(1, document.GetActiveLineIndex(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30)));
        Assert.Equal(2, document.GetActiveLineIndex(TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task ReadFile_SupportsGbk()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.lrc");
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        await File.WriteAllBytesAsync(path, System.Text.Encoding.GetEncoding(936).GetBytes("[00:01.00]你好\n"));

        try
        {
            var document = await LrcParser.ReadFileAsync(path, CancellationToken.None);
            Assert.Equal("你好", Assert.Single(document.Lines).Text);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
