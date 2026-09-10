using System.Diagnostics;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Runs an explicitly synthetic finite timeline for exercising the actual transport without audio or video decoding.</summary>
internal sealed class SyntheticPlaybackSession : IPlaybackSession, IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly Stopwatch _clock = new();
    private TimeSpan _anchor;
    private bool _disposed;

    /// <summary>Creates a stopped 90-second source with all basic transport commands available.</summary>
    public SyntheticPlaybackSession()
    {
        _timer.Tick += OnTick;
    }

    /// <inheritdoc />
    public PlaybackSnapshot Snapshot { get; private set; } = new(PlaybackState.Stopped,
        PlaybackCapabilities.Play | PlaybackCapabilities.Pause | PlaybackCapabilities.Stop | PlaybackCapabilities.Seek | PlaybackCapabilities.Volume,
        TimeSpan.Zero, TimeSpan.FromSeconds(90), 0.8);

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>Changes advertised optional commands without altering the current source clock.</summary>
    public void SetOptionalCapabilities(bool enabled)
    {
        var capabilities = PlaybackCapabilities.Play | PlaybackCapabilities.Pause | PlaybackCapabilities.Stop;
        if (enabled) capabilities |= PlaybackCapabilities.Seek | PlaybackCapabilities.Volume;
        Publish(Snapshot with { Capabilities = capabilities });
    }

    /// <summary>Starts or resumes the finite clock, restarting only after its end.</summary>
    public ValueTask PlayAsync(CancellationToken cancellationToken = default)
    {
        Verify(cancellationToken);
        _anchor = Snapshot.State == PlaybackState.Ended ? TimeSpan.Zero : Snapshot.Position;
        _clock.Restart();
        _timer.Start();
        Publish(Snapshot with { State = PlaybackState.Playing, Position = _anchor });
        return ValueTask.CompletedTask;
    }

    /// <summary>Captures the current synthetic position before pausing its clock.</summary>
    public ValueTask PauseAsync(CancellationToken cancellationToken = default)
    {
        Verify(cancellationToken);
        UpdatePosition();
        _clock.Stop();
        _timer.Stop();
        Publish(Snapshot with { State = PlaybackState.Paused });
        return ValueTask.CompletedTask;
    }

    /// <summary>Stops and resets the finite timeline.</summary>
    public ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        Verify(cancellationToken);
        _clock.Reset();
        _timer.Stop();
        _anchor = TimeSpan.Zero;
        Publish(Snapshot with { State = PlaybackState.Stopped, Position = TimeSpan.Zero });
        return ValueTask.CompletedTask;
    }

    /// <summary>Moves the source anchor while retaining whether its clock is playing.</summary>
    public ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        Verify(cancellationToken);
        if (!Snapshot.Capabilities.HasFlag(PlaybackCapabilities.Seek)) throw new NotSupportedException("Seeking is disabled for this synthetic source.");
        _anchor = TimeSpan.FromTicks(Math.Clamp(position.Ticks, 0, Snapshot.Duration!.Value.Ticks));
        if (_clock.IsRunning) _clock.Restart();
        Publish(Snapshot with { Position = _anchor });
        return ValueTask.CompletedTask;
    }

    /// <summary>Changes only the synthetic volume value; the gallery deliberately emits no audio.</summary>
    public ValueTask SetVolumeAsync(double volume, CancellationToken cancellationToken = default)
    {
        Verify(cancellationToken);
        if (!Snapshot.Capabilities.HasFlag(PlaybackCapabilities.Volume)) throw new NotSupportedException("Volume is disabled for this synthetic source.");
        if (!double.IsFinite(volume) || volume is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(volume));
        Publish(Snapshot with { Volume = volume });
        return ValueTask.CompletedTask;
    }

    /// <summary>Stops and detaches the gallery-owned observation timer.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
        _clock.Stop();
    }

    /// <summary>Rejects retired or canceled source commands before changing the synthetic state.</summary>
    private void Verify(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Updates source time independently of the transport's layout or refresh operations.</summary>
    private void OnTick(object? sender, object args) => UpdatePosition();

    /// <summary>Publishes the finite clock position and transitions to Ended at its known duration.</summary>
    private void UpdatePosition()
    {
        if (_disposed || !_clock.IsRunning) return;
        var position = _anchor + _clock.Elapsed;
        var duration = Snapshot.Duration!.Value;
        if (position >= duration)
        {
            _clock.Stop();
            _timer.Stop();
            Publish(Snapshot with { State = PlaybackState.Ended, Position = duration });
        }
        else Publish(Snapshot with { Position = position });
    }

    /// <summary>Publishes a new immutable observation to the shared transport.</summary>
    private void Publish(PlaybackSnapshot snapshot)
    {
        Snapshot = snapshot;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
