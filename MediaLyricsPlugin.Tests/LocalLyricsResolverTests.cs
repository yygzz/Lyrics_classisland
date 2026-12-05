using Xunit;
using LyricsClassIsland.Models;
using LyricsClassIsland.Services;

namespace LyricsClassIsland.Tests;

public class LocalLyricsResolverTests
{
    [Fact]
    public async Task Resolve_DirectArtistTitleFile()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "Artist - Title.lrc"), "[00:01.00]hello\n");
            var document = await new LocalLyricsResolver().ResolveAsync(CreateTrack("Title", "Artist"), directory, CancellationToken.None);

            Assert.NotNull(document);
            Assert.Equal("hello", Assert.Single(document.Lines).Text);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task Resolve_UsesEmbeddedMetadata()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "custom.lrc"), "[ti:Title]\n[ar:Artist]\n[00:02.00]hello\n");
            var document = await new LocalLyricsResolver().ResolveAsync(CreateTrack("Title", "Artist"), directory, CancellationToken.None);

            Assert.NotNull(document);
            Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(document.Lines).Time);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task Resolve_SeesFilesAddedAfterIndexBuild()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "first.lrc"), "[ti:First]\n[ar:Artist]\n[00:01.00]one\n");
            var resolver = new LocalLyricsResolver();
            Assert.NotNull(await resolver.ResolveAsync(CreateTrack("First", "Artist"), directory, CancellationToken.None));

            await File.WriteAllTextAsync(Path.Combine(directory, "second.lrc"), "[ti:Second]\n[ar:Artist]\n[00:02.00]two\n");
            var second = await resolver.ResolveAsync(CreateTrack("Second", "Artist"), directory, CancellationToken.None);

            Assert.NotNull(second);
            Assert.Equal("two", Assert.Single(second.Lines).Text);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task Resolve_SeesFilesDeletedAfterIndexBuild()
    {
        var directory = CreateTempDirectory();
        var file = Path.Combine(directory, "track.lrc");
        try
        {
            await File.WriteAllTextAsync(file, "[ti:Track]\n[ar:Artist]\n[00:01.00]line\n");
            var resolver = new LocalLyricsResolver();
            Assert.NotNull(await resolver.ResolveAsync(CreateTrack("Track", "Artist"), directory, CancellationToken.None));

            File.Delete(file);
            var deleted = await resolver.ResolveAsync(CreateTrack("Track", "Artist"), directory, CancellationToken.None);
            Assert.Null(deleted);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task Resolve_HonorsCallerCancellation()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "track.lrc"), "[ti:Track]\n[ar:Artist]\n[00:01.00]line\n");
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new LocalLyricsResolver().ResolveAsync(CreateTrack("Missing", "Artist"), directory, cancellation.Token));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task Resolve_RejectsDifferentArtistWithSameTitle()
    {
        var directory = CreateTempDirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "custom.lrc"), "[ti:Title]\n[ar:Other]\n[00:02.00]hello\n");
            var document = await new LocalLyricsResolver().ResolveAsync(CreateTrack("Title", "Artist"), directory, CancellationToken.None);

            Assert.Null(document);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static MediaSnapshot CreateTrack(string title, string artist) =>
        new("session", title, artist, string.Empty, "Album", TimeSpan.Zero, TimeSpan.FromMinutes(3), true, null, DateTimeOffset.UtcNow);

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"lyrics-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
