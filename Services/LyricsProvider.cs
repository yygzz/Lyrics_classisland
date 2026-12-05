using Microsoft.Extensions.Logging;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public sealed class LyricsProvider(
    LocalLyricsResolver localLyricsResolver,
    LrclibClient lrclibClient,
    ILogger<LyricsProvider> logger)
{
    public async Task<LyricsLoadResult> ResolveAsync(
        MediaSnapshot track,
        EffectiveMediaLyricsSettings settings,
        CancellationToken cancellationToken)
    {
        var localMessage = string.Empty;
        if (!string.IsNullOrWhiteSpace(settings.LyricsDirectory))
        {
            // 目录不存在时视为未配置本地歌词，静默走在线歌词兜底。
            if (Directory.Exists(settings.LyricsDirectory))
            {
                try
                {
                    var local = await localLyricsResolver.ResolveAsync(track, settings.LyricsDirectory, cancellationToken).ConfigureAwait(false);
                    if (local is { Lines.Count: > 0 })
                    {
                        return new LyricsLoadResult(local, local.Source);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    logger.LogWarning(ex, "读取本地歌词失败。");
                    localMessage = "本地歌词读取失败，请检查文件权限和编码。";
                }
            }
        }

        if (settings.EnableOnlineLyrics)
        {
            try
            {
                return await lrclibClient.GetAsync(track, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                logger.LogWarning(ex, "查询在线歌词失败。");
                return new LyricsLoadResult(null, "在线歌词连接失败，请检查网络或添加本地 LRC。");
            }
        }

        return new LyricsLoadResult(null, localMessage.Length > 0
            ? localMessage
            : "未找到歌词：请启用在线歌词，或在插件设置中选择本地 LRC 目录。");
    }
}
