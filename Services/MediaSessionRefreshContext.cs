namespace LyricsClassIsland.Services;

internal sealed class MediaSessionRefreshContext(int generation)
{
    private readonly object _stateGate = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _cancellation = new();
    private int _activeRefreshes;
    private bool _disposed;

    internal int Generation { get; } = generation;

    internal bool IsActive
    {
        get
        {
            lock (_stateGate)
            {
                return !_disposed && !_cancellation.IsCancellationRequested;
            }
        }
    }

    internal SemaphoreSlim Gate
    {
        get
        {
            lock (_stateGate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _gate;
            }
        }
    }

    internal CancellationTokenSource Cancellation
    {
        get
        {
            lock (_stateGate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _cancellation;
            }
        }
    }

    internal bool TryEnter()
    {
        lock (_stateGate)
        {
            if (_disposed || _cancellation.IsCancellationRequested)
            {
                return false;
            }

            _activeRefreshes++;
            return true;
        }
    }

    internal void Exit()
    {
        lock (_stateGate)
        {
            _activeRefreshes--;
            DisposeIfIdle();
        }
    }

    internal void Cancel()
    {
        _cancellation.Cancel();
        lock (_stateGate)
        {
            DisposeIfIdle();
        }
    }

    private void DisposeIfIdle()
    {
        if (_disposed || _activeRefreshes != 0 || !_cancellation.IsCancellationRequested)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
        _cancellation.Dispose();
    }
}
