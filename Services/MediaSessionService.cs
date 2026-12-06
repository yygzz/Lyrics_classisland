using System.Runtime.InteropServices.WindowsRuntime;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;
using LyricsClassIsland.Models;

namespace LyricsClassIsland.Services;

public sealed class MediaSessionService(PluginSettings settings, ILogger<MediaSessionService> logger) : IDisposable
{
    private static readonly TimeSpan MediaPropertiesTimeout = TimeSpan.FromSeconds(2);
    // 兜底重读间隔：播放器偶发漏发 MediaPropertiesChanged 时，仍能在数秒内自动恢复媒体信息。
    private static readonly TimeSpan SafetyRefreshInterval = TimeSpan.FromSeconds(2);
    private readonly PluginSettings _settings = settings;
    private readonly object _stateGate = new();
    private readonly object _lifecycleGate = new();
    private readonly object _publishGate = new();
    private readonly MediaSessionSwitchCoordinator _switchCoordinator = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private MediaSessionRefreshContext? _refreshContext;
    private CancellationTokenSource? _lifetime;
    private Task? _timerTask;
    private Task? _initializationTask;
    private int _started;
    private int _disposed;

    private string _sessionId = string.Empty;
    private string _title = string.Empty;
    private string _artist = string.Empty;
    private string _albumArtist = string.Empty;
    private string _albumTitle = string.Empty;
    private Bitmap? _thumbnail;
    private string _thumbnailKey = string.Empty;
    private bool _thumbnailLoaded;
    private readonly MediaThumbnailLoadState _thumbnailLoadState = new();
    private CancellationTokenSource? _thumbnailLoadCancellation;
    private Task? _thumbnailLoadTask;
    private TimeSpan _position;
    private TimeSpan _duration;
    private bool _isPlaying;
    private double _playbackRate = 1;
    private DateTimeOffset _lastUpdatedTime = DateTimeOffset.UtcNow;
    private DateTimeOffset _lastPropertiesRefreshUtc = DateTimeOffset.UtcNow;
    private bool _hasTimeline;
    private long _playbackRevision;
    private string _errorMessage = string.Empty;

    public event EventHandler<MediaSnapshot>? StateChanged;

    public MediaSnapshot Current { get; private set; } = CreateEmptySnapshot();

    private TimeSpan ThumbnailLoadTimeout => TimeSpan.FromMilliseconds(_settings.ThumbnailTimeoutMilliseconds);

    public void Start()
    {
        lock (_lifecycleGate)
        {
            if (_started != 0 || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            _started = 1;
            var lifetime = new CancellationTokenSource();
            _lifetime = lifetime;
            _initializationTask = Task.Run(() => InitializeAsync(lifetime.Token));
            _timerTask = Task.Run(() => RunTimerAsync(lifetime.Token));
        }
    }

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            lock (_lifecycleGate)
            {
                if (cancellationToken.IsCancellationRequested || Volatile.Read(ref _disposed) != 0)
                {
                    return;
                }

                _manager = manager;
                manager.CurrentSessionChanged += OnCurrentSessionChanged;
            }
            await SwitchCurrentSessionAsync(manager, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            logger.LogError(ex, "无法初始化 Windows 媒体会话服务。");
            lock (_stateGate)
            {
                _errorMessage = $"无法连接 Windows 媒体会话：{ex.Message}";
            }
            Publish();
        }
    }

    private async void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, object args)
    {
        var cancellationToken = _lifetime?.Token ?? CancellationToken.None;
        try
        {
            await SwitchCurrentSessionAsync(sender, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || Volatile.Read(ref _disposed) != 0)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "切换 Windows 媒体会话失败。");
        }
    }

    private async Task SwitchCurrentSessionAsync(
        GlobalSystemMediaTransportControlsSessionManager manager,
        CancellationToken cancellationToken)
    {
        var generation = _switchCoordinator.BeginSwitch();
        var switched = await _switchCoordinator.ExecuteAsync(generation, () =>
        {
            SwitchSessionCore(manager.GetCurrentSession(), generation);
            return Task.CompletedTask;
        }, cancellationToken).ConfigureAwait(false);
        if (!switched)
        {
            return;
        }

        GlobalSystemMediaTransportControlsSession? session;
        MediaSessionRefreshContext? context;
        lock (_stateGate)
        {
            session = _session;
            context = _refreshContext;
        }

        if (session != null && context != null)
        {
            await RefreshCurrentSessionAsync(session, context).ConfigureAwait(false);
        }
    }

    private void SwitchSessionCore(
        GlobalSystemMediaTransportControlsSession? session,
        int generation)
    {
        MediaSessionRefreshContext? previousContext;
        Bitmap? previousThumbnail;
        lock (_lifecycleGate)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new OperationCanceledException();
            }

            lock (_stateGate)
            {
                DetachSessionLocked();
                previousContext = _refreshContext;
                previousThumbnail = _thumbnail;
                _refreshContext = new MediaSessionRefreshContext(generation);
                _session = session;
                _sessionId = session?.SourceAppUserModelId ?? string.Empty;
                if (_sessionId.Length == 0)
                {
                    _sessionId = Guid.NewGuid().ToString("N");
                }

                _title = string.Empty;
                _artist = string.Empty;
                _albumArtist = string.Empty;
                _albumTitle = string.Empty;
                _thumbnail = null;
                _thumbnailKey = string.Empty;
                _thumbnailLoaded = false;
                _thumbnailLoadCancellation?.Cancel();
                _thumbnailLoadCancellation = null;
                _thumbnailLoadState.Reset();
                _position = TimeSpan.Zero;
                _duration = TimeSpan.Zero;
                _isPlaying = false;
                _playbackRate = 1;
                _hasTimeline = false;
                _errorMessage = string.Empty;
            }

            previousContext?.Cancel();
            if (session != null)
            {
                session.MediaPropertiesChanged += OnMediaPropertiesChanged;
                session.PlaybackInfoChanged += OnPlaybackInfoChanged;
                session.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
            }

            Publish(previousThumbnail);
        }
    }

    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, object args)
    {
        _ = RefreshSafelyAsync(sender);
    }

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, object args)
    {
        UpdatePlaybackState(sender);
    }

    private void OnTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, object args)
    {
        UpdatePlaybackState(sender);
    }

    private void UpdatePlaybackState(GlobalSystemMediaTransportControlsSession session)
    {
        MediaSessionRefreshContext? context;
        lock (_stateGate)
        {
            if (!ReferenceEquals(session, _session))
            {
                return;
            }

            context = _refreshContext;
        }

        if (context == null)
        {
            return;
        }

        try
        {
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            var isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var rate = playback?.PlaybackRate ?? 1d;
            if (!double.IsFinite(rate) || rate <= 0)
            {
                rate = 1d;
            }

            var hasTimeline = timeline != null;
            var position = timeline?.Position ?? TimeSpan.Zero;
            var duration = timeline != null ? timeline.EndTime - timeline.StartTime : TimeSpan.Zero;
            if (duration < TimeSpan.Zero)
            {
                duration = TimeSpan.Zero;
            }

            var updatedAt = timeline?.LastUpdatedTime ?? DateTimeOffset.UtcNow;
            if (updatedAt == default)
            {
                updatedAt = DateTimeOffset.UtcNow;
            }

            lock (_stateGate)
            {
                EnsureCurrent(session, context);
                _isPlaying = isPlaying;
                _playbackRate = rate;
                _hasTimeline = hasTimeline;
                _position = position;
                _duration = duration;
                _lastUpdatedTime = updatedAt.ToUniversalTime();
                _playbackRevision++;
            }

            Publish();
        }
        catch (OperationCanceledException) when (!IsCurrent(session, context))
        {
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "更新 Windows 播放状态失败。");
        }
    }

    private async Task RefreshSafelyAsync(GlobalSystemMediaTransportControlsSession session)
    {
        MediaSessionRefreshContext? context;
        lock (_stateGate)
        {
            if (!ReferenceEquals(session, _session))
            {
                return;
            }

            context = _refreshContext;
        }

        if (context != null)
        {
            await RefreshCurrentSessionAsync(session, context).ConfigureAwait(false);
        }
    }

    private async Task RefreshCurrentSessionAsync(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context)
    {
        if (!context.TryEnter())
        {
            return;
        }

        try
        {
            var refreshed = await MediaSessionRetry.ExecuteAsync(
                () => RefreshAsync(session, context),
                () => IsCurrent(session, context),
                context.Cancellation.Token,
                Task.Delay).ConfigureAwait(false);
            if (!refreshed && IsCurrent(session, context))
            {
                logger.LogDebug("Windows 媒体会话在重试后仍未就绪。");
            }
        }
        catch (OperationCanceledException) when (!IsCurrent(session, context))
        {
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "刷新 Windows 媒体信息失败。");
        }
        finally
        {
            context.Exit();
        }
    }

    private async Task RefreshAsync(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context)
    {
        var gate = context.Gate;
        var cancellationToken = context.Cancellation.Token;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrent(session, context);
            var propertiesOperation = session.TryGetMediaPropertiesAsync();
            GlobalSystemMediaTransportControlsSessionMediaProperties? properties;
            try
            {
                properties = await propertiesOperation.AsTask().WaitAsync(MediaPropertiesTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                CancelOperation(propertiesOperation);
                throw;
            }
            EnsureCurrent(session, context);
            if (properties == null)
            {
                return;
            }

            var playbackRevision = Volatile.Read(ref _playbackRevision);
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            var title = properties.Title?.Trim() ?? string.Empty;
            var artist = properties.Artist?.Trim() ?? string.Empty;
            var albumArtist = properties.AlbumArtist?.Trim() ?? string.Empty;
            var albumTitle = properties.AlbumTitle?.Trim() ?? string.Empty;
            var thumbnailKey = string.Join("\u001f", title, artist, albumTitle);
            var thumbnailReference = properties.Thumbnail;
            var isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var rate = playback?.PlaybackRate ?? 1d;
            if (!double.IsFinite(rate) || rate <= 0)
            {
                rate = 1d;
            }

            var hasTimeline = timeline != null;
            var position = timeline?.Position ?? TimeSpan.Zero;
            var duration = timeline != null ? timeline.EndTime - timeline.StartTime : TimeSpan.Zero;
            if (duration < TimeSpan.Zero)
            {
                duration = TimeSpan.Zero;
            }

            var updatedAt = timeline?.LastUpdatedTime ?? DateTimeOffset.UtcNow;
            if (updatedAt == default)
            {
                updatedAt = DateTimeOffset.UtcNow;
            }

            Bitmap? previousThumbnail;
            var thumbnailChanged = false;
            lock (_stateGate)
            {
                EnsureCurrent(session, context);
                previousThumbnail = _thumbnail;
                if (thumbnailKey != _thumbnailKey)
                {
                    thumbnailChanged = true;
                    _thumbnailKey = thumbnailKey;
                    _thumbnail = null;
                    _thumbnailLoaded = false;
                    _thumbnailLoadCancellation?.Cancel();
                    _thumbnailLoadCancellation = null;
                    _thumbnailLoadState.Reset();
                }

                if (thumbnailReference == null && !_thumbnailLoaded)
                {
                    _thumbnailLoadCancellation?.Cancel();
                    _thumbnailLoadCancellation = null;
                    _thumbnailLoadState.Reset();
                }

                _title = title;
                _artist = artist;
                _albumArtist = albumArtist;
                _albumTitle = albumTitle;
                if (Volatile.Read(ref _playbackRevision) == playbackRevision)
                {
                    _isPlaying = isPlaying;
                    _playbackRate = rate;
                    _hasTimeline = hasTimeline;
                    _position = position;
                    _duration = duration;
                    _lastUpdatedTime = updatedAt.ToUniversalTime();
                }
                _errorMessage = string.Empty;
                _lastPropertiesRefreshUtc = DateTimeOffset.UtcNow;
            }

            Publish(thumbnailChanged ? previousThumbnail : null);
            if (thumbnailReference != null)
            {
                StartThumbnailLoad(session, context, thumbnailReference, thumbnailKey);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private bool IsCurrent(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context) =>
        _switchCoordinator.IsCurrent(context.Generation) &&
        ReferenceEquals(session, _session) &&
        context.IsActive;

    private void EnsureCurrent(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context)
    {
        if (!IsCurrent(session, context))
        {
            throw new OperationCanceledException();
        }
    }

    private void StartThumbnailLoad(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context,
        IRandomAccessStreamReference reference,
        string thumbnailKey)
    {
        CancellationTokenSource cancellation;
        lock (_stateGate)
        {
            if (_thumbnailLoaded ||
                !IsCurrent(session, context) ||
                !_thumbnailLoadState.TryBegin(thumbnailKey, DateTimeOffset.UtcNow))
            {
                return;
            }

            _thumbnailLoadCancellation?.Cancel();
            cancellation = CancellationTokenSource.CreateLinkedTokenSource(context.Cancellation.Token);
            _thumbnailLoadCancellation = cancellation;
            _thumbnailLoadTask = LoadThumbnailAsync(session, context, reference, thumbnailKey, cancellation);
        }
    }

    private async Task LoadThumbnailAsync(
        GlobalSystemMediaTransportControlsSession session,
        MediaSessionRefreshContext context,
        IRandomAccessStreamReference reference,
        string thumbnailKey,
        CancellationTokenSource cancellation)
    {
        IAsyncOperation<IRandomAccessStreamWithContentType>? operation = null;
        Task<IRandomAccessStreamWithContentType>? openTask = null;
        Bitmap? bitmap = null;
        try
        {
            operation = reference.OpenReadAsync();
            openTask = operation.AsTask();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            timeout.CancelAfter(ThumbnailLoadTimeout);
            var randomAccessStream = await openTask.WaitAsync(timeout.Token).ConfigureAwait(false);
            using var stream = randomAccessStream.AsStreamForRead();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
            memory.Position = 0;
            bitmap = Bitmap.DecodeToWidth(memory, 64);
            EnsureCurrent(session, context);

            Bitmap? previousThumbnail;
            lock (_stateGate)
            {
                if (!IsCurrent(session, context) || _thumbnailKey != thumbnailKey)
                {
                    bitmap.Dispose();
                    return;
                }

                previousThumbnail = _thumbnail;
                _thumbnail = bitmap;
                _thumbnailLoaded = true;
                _thumbnailLoadState.Succeed();
            }

            Publish(previousThumbnail);
        }
        catch (Exception ex)
        {
            bitmap?.Dispose();
            CancelOperation(operation);
            if (openTask != null)
            {
                DisposeWhenCompleted(openTask);
            }

            lock (_stateGate)
            {
                if (!cancellation.IsCancellationRequested &&
                    IsCurrent(session, context) &&
                    _thumbnailKey == thumbnailKey)
                {
                    _thumbnailLoadState.Fail(DateTimeOffset.UtcNow);
                }
            }
            if (ex is not OperationCanceledException)
            {
                logger.LogDebug(ex, "读取媒体封面失败或超时。");
            }
        }
        finally
        {
            lock (_stateGate)
            {
                if (ReferenceEquals(_thumbnailLoadCancellation, cancellation))
                {
                    _thumbnailLoadCancellation = null;
                }
            }
            cancellation.Dispose();
        }
    }

    private static void CancelOperation(IAsyncInfo? operation)
    {
        try
        {
            operation?.Cancel();
        }
        catch (Exception)
        {
        }
    }

    private static void DisposeWhenCompleted(Task<IRandomAccessStreamWithContentType> task)
    {
        _ = task.ContinueWith(completed =>
        {
            if (!completed.IsCompletedSuccessfully)
            {
                return;
            }

            try
            {
                using var stream = completed.Result.AsStreamForRead();
            }
            catch (Exception)
            {
            }
        }, TaskScheduler.Default);
    }

    private static void QueueThumbnailDispose(Bitmap? thumbnail)
    {
        if (thumbnail == null)
        {
            return;
        }

        try
        {
            Dispatcher.UIThread.Post(thumbnail.Dispose);
        }
        catch (ObjectDisposedException)
        {
            thumbnail.Dispose();
        }
    }

    private async Task RunTimerAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var interval = Math.Clamp(_settings.ProgressRefreshIntervalMilliseconds, 100, 2000);
                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
                Publish();
                _ = SweepRefreshAsync();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task SweepRefreshAsync()
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_stateGate)
        {
            session = _session;
            if (session == null ||
                DateTimeOffset.UtcNow - _lastPropertiesRefreshUtc < SafetyRefreshInterval)
            {
                return;
            }

            // 提前刷新时间戳，避免兜底扫描被连续 tick 重复触发。
            _lastPropertiesRefreshUtc = DateTimeOffset.UtcNow;
        }

        await RefreshSafelyAsync(session).ConfigureAwait(false);
    }

    private void Publish(Bitmap? disposingThumbnail = null)
    {
        lock (_publishGate)
        {
            try
            {
                MediaSnapshot snapshot;
                lock (_stateGate)
                {
                    var position = _position;
                    if (_hasTimeline && _isPlaying)
                    {
                        var elapsed = DateTimeOffset.UtcNow - _lastUpdatedTime;
                        if (elapsed > TimeSpan.Zero && elapsed < TimeSpan.FromMinutes(5))
                        {
                            position += elapsed * _playbackRate;
                        }
                    }

                    if (_duration > TimeSpan.Zero)
                    {
                        position = TimeSpan.FromMilliseconds(Math.Clamp(position.TotalMilliseconds, 0, _duration.TotalMilliseconds));
                    }
                    else if (position < TimeSpan.Zero)
                    {
                        position = TimeSpan.Zero;
                    }

                    snapshot = new MediaSnapshot(
                        _sessionId,
                        _title,
                        _artist,
                        _albumArtist,
                        _albumTitle,
                        position,
                        _duration,
                        _isPlaying,
                        _thumbnail,
                        DateTimeOffset.UtcNow,
                        _errorMessage);
                    Current = snapshot;
                }

                StateChanged?.Invoke(this, snapshot);
            }
            finally
            {
                QueueThumbnailDispose(disposingThumbnail);
            }
        }
    }

    private void DetachSession()
    {
        lock (_stateGate)
        {
            DetachSessionLocked();
        }
    }

    private void DetachSessionLocked()
    {
        if (_session == null)
        {
            return;
        }

        _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
        _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        _session.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        _session = null;
    }

    private static MediaSnapshot CreateEmptySnapshot() =>
        new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
            TimeSpan.Zero, TimeSpan.Zero, false, null, DateTimeOffset.UtcNow);

    public void Dispose()
    {
        CancellationTokenSource? lifetime;
        lock (_lifecycleGate)
        {
            if (_disposed != 0)
            {
                return;
            }

            _disposed = 1;
            _switchCoordinator.BeginSwitch();
            if (_manager != null)
            {
                _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
            }

            DetachSession();
            lifetime = _lifetime;
            _lifetime = null;
            var context = _refreshContext;
            _refreshContext = null;
            lifetime?.Cancel();
            context?.Cancel();

            Bitmap? thumbnail;
            lock (_stateGate)
            {
                thumbnail = _thumbnail;
                _thumbnail = null;
                _thumbnailLoadCancellation?.Cancel();
                _thumbnailLoadCancellation = null;
                _thumbnailLoadState.Reset();
            }
            Publish(thumbnail);
        }

        lifetime?.Dispose();
    }
}
