namespace LyricsClassIsland.Services;

internal sealed class MediaThumbnailLoadState
{
    private static readonly TimeSpan FailureCooldown = TimeSpan.FromSeconds(30);
    private string? _key;
    private bool _loading;
    private DateTimeOffset _retryAfter = DateTimeOffset.MinValue;

    public bool TryBegin(string key, DateTimeOffset now)
    {
        if (!string.Equals(_key, key, StringComparison.Ordinal))
        {
            _key = key;
            _loading = false;
            _retryAfter = DateTimeOffset.MinValue;
        }

        if (_loading || now < _retryAfter)
        {
            return false;
        }

        _loading = true;
        return true;
    }

    public void Succeed() => _loading = false;

    public void Fail(DateTimeOffset now)
    {
        _loading = false;
        _retryAfter = now + FailureCooldown;
    }

    public void Reset()
    {
        _key = null;
        _loading = false;
        _retryAfter = DateTimeOffset.MinValue;
    }
}
