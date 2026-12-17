namespace Slfx77.Multitool.Core.Playback;

/// <summary>Routes supported commands to a borrowed session and cancels obsolete work when its source changes.</summary>
/// <remarks>
///     Session ownership and backend disposal remain with the application. This controller owns only its
///     subscriptions and command generations.
/// </remarks>
public sealed class PlaybackController : IDisposable
{
    private readonly object _gate = new();
#pragma warning disable CA2213 // Canceled commands can still release retired semaphores. No AvailableWaitHandle is created; managed state is reclaimed after the commands finish.
    private SemaphoreSlim _commands = new(1, 1);
#pragma warning restore CA2213
    private bool _disposed;
    private CancellationTokenSource _generation = new();
    private IPlaybackSession? _session;
    private PlaybackSnapshot _snapshot = PlaybackSnapshot.Empty;
    private long _version;

    /// <summary>The latest snapshot; fetching it never reads a native player.</summary>
    public PlaybackSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>Unsubscribes and cancels commands without stopping or disposing the application's session.</summary>
    /// <exception cref="AggregateException">
    ///     A command's cancellation callback failed; subscriptions and generation resources
    ///     are still released.
    /// </exception>
    public void Dispose()
    {
        CancellationTokenSource generation;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _version++;
            if (_session is not null)
            {
                _session.Changed -= OnSessionChanged;
            }

            _session = null;
            _snapshot = PlaybackSnapshot.Empty;
            generation = _generation;
        }

        try
        {
            generation.Cancel();
        }
        finally
        {
            generation.Dispose();
        }
        // Pending commands can still release this managed semaphore after cooperative cancellation.
    }

    /// <summary>Raised when the current source or its snapshot changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Changes the borrowed source, retaining neither subscriptions nor queued commands from the old source.</summary>
    /// <param name="session">A source owned by the caller, or null to clear playback.</param>
    /// <exception cref="AggregateException">
    ///     An obsolete command's cancellation callback failed; the replacement and its
    ///     notification still take effect.
    /// </exception>
    public void SetSession(IPlaybackSession? session)
    {
        CancellationTokenSource previous;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_session, session))
            {
                return;
            }

            if (_session is not null)
            {
                _session.Changed -= OnSessionChanged;
            }

            previous = _generation;
            _generation = new CancellationTokenSource();
            _commands = new SemaphoreSlim(1, 1);
            _version++;
            _session = session;
            if (session is not null)
            {
                session.Changed += OnSessionChanged;
            }

            _snapshot = session?.Snapshot ?? PlaybackSnapshot.Empty;
        }

        try
        {
            previous.Cancel();
        }
        finally
        {
            previous.Dispose();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Pauses a playing source or starts any other playable state; unsupported actions return false.</summary>
    public ValueTask<bool> TogglePlayPauseAsync(CancellationToken cancellationToken = default)
    {
        return ExecuteAsync((session, state, token) => state.State == PlaybackState.Playing
            ? InvokeSupported(state, PlaybackCapabilities.Pause, () => session.PauseAsync(token))
            : InvokeSupported(state, PlaybackCapabilities.Play, () => session.PlayAsync(token)), cancellationToken);
    }

    /// <summary>Stops the current source when that command is implemented.</summary>
    public ValueTask<bool> StopAsync(CancellationToken cancellationToken = default)
    {
        return ExecuteAsync((session, state, token) => InvokeSupported(state, PlaybackCapabilities.Stop,
            () => session.StopAsync(token)), cancellationToken);
    }

    /// <summary>Seeks to a nonnegative absolute position, clamping to the end only when a positive duration is known.</summary>
    /// <param name="position">Requested absolute source time.</param>
    /// <param name="cancellationToken">Cancels this command independently of source replacement.</param>
    /// <returns>True if the current source completed a supported seek; false if unavailable or superseded.</returns>
    public ValueTask<bool> SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync((session, state, token) => state.Duration is null || state.Duration is { Ticks: > 0 }
            ? InvokeSupported(state, PlaybackCapabilities.Seek,
                () => session.SeekAsync(
                    TimeSpan.FromTicks(Math.Clamp(position.Ticks, 0, state.Duration?.Ticks ?? long.MaxValue)), token))
            : ValueTask.FromResult(false), cancellationToken);
    }

    /// <summary>Changes volume when implemented; invalid values are rejected before dispatch.</summary>
    /// <param name="volume">A finite linear volume from zero through one.</param>
    /// <param name="cancellationToken">Cancels this command independently of source replacement.</param>
    /// <returns>True if the current source completed the command; false if unavailable or superseded.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Volume is nonfinite or outside the supported range.</exception>
    public ValueTask<bool> SetVolumeAsync(double volume, CancellationToken cancellationToken = default)
    {
        if (!double.IsFinite(volume) || volume is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(volume));
        }

        return ExecuteAsync((session, state, token) => InvokeSupported(state, PlaybackCapabilities.Volume,
            () => session.SetVolumeAsync(volume, token)), cancellationToken);
    }

    /// <summary>Copies only the current sender's state, excluding late notifications from retired sources.</summary>
    private void OnSessionChanged(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            if (_disposed || !ReferenceEquals(sender, _session))
            {
                return;
            }

            _snapshot = _session!.Snapshot;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Serializes commands, captures their source generation, and rejects stale completion or failure.</summary>
    private async ValueTask<bool> ExecuteAsync(
        Func<IPlaybackSession, PlaybackSnapshot, CancellationToken, ValueTask<bool>> command,
        CancellationToken cancellationToken)
    {
        IPlaybackSession session;
        long version;
        CancellationTokenSource linked;
        SemaphoreSlim commands;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_session is null)
            {
                return false;
            }

            session = _session;
            version = _version;
#pragma warning disable CA2000 // The using below owns linked on every path; only a field read follows its creation inside this lock.
            linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _generation.Token);
#pragma warning restore CA2000
            commands = _commands;
        }

        using (linked)
        {
            var entered = false;
            try
            {
                await commands.WaitAsync(linked.Token);
                entered = true;
                PlaybackSnapshot state;
                lock (_gate)
                {
                    if (_disposed || version != _version)
                    {
                        return false;
                    }

                    state = _snapshot;
                }

                var executed = await command(session, state, linked.Token);
                lock (_gate)
                {
                    return executed && !_disposed && version == _version;
                }
            }
            catch (Exception) when (IsSuperseded(version))
            {
                return false;
            }
            finally
            {
                if (entered)
                {
                    commands.Release();
                }
            }
        }
    }

    /// <summary>Checks generation identity without observing any native state.</summary>
    private bool IsSuperseded(long version)
    {
        lock (_gate)
        {
            return _disposed || version != _version;
        }
    }

    /// <summary>Invokes a command only when the snapshot explicitly advertises support.</summary>
    private static async ValueTask<bool> InvokeSupported(PlaybackSnapshot state, PlaybackCapabilities capability,
        Func<ValueTask> command)
    {
        if (!state.Capabilities.HasFlag(capability))
        {
            return false;
        }

        await command();
        return true;
    }
}
