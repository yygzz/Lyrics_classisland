namespace LyricsClassIsland.Services;

internal sealed class MediaSessionSwitchCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _generation;

    public int BeginSwitch() => Interlocked.Increment(ref _generation);

    public bool IsCurrent(int generation) => Volatile.Read(ref _generation) == generation;

    public async Task<bool> ExecuteAsync(
        int generation,
        Func<Task> operation,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsCurrent(generation))
            {
                return false;
            }

            await operation().ConfigureAwait(false);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }
}
