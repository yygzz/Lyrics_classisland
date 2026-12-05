using System.Runtime.InteropServices;

namespace LyricsClassIsland.Services;

internal static class MediaSessionRetry
{
    private const int NotReadyHResult = unchecked((int)0x80070015);
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(300),
        TimeSpan.FromMilliseconds(800)
    ];

    public static async Task<bool> ExecuteAsync(
        Func<Task> operation,
        Func<bool> isCurrentSession,
        CancellationToken cancellationToken,
        Func<TimeSpan, CancellationToken, Task> delay)
    {
        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!isCurrentSession())
            {
                return false;
            }

            try
            {
                await operation().ConfigureAwait(false);
                return true;
            }
            catch (COMException ex) when (ex.HResult == NotReadyHResult)
            {
                if (attempt >= RetryDelays.Length || !isCurrentSession())
                {
                    return false;
                }

                await delay(RetryDelays[attempt], cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
