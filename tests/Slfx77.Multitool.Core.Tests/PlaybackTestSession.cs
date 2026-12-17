using Slfx77.Multitool.Core.Playback;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>A deterministic backend exposing command execution and lifetime observations for transport tests.</summary>
internal sealed class PlaybackTestSession : IPlaybackSession, IDisposable
{
    private EventHandler? _changed;

    /// <summary>Recorded commands in backend execution order.</summary>
    public List<string> Commands { get; } = [];

    /// <summary>Optional intentionally uncooperative command used to exercise source replacement.</summary>
    public TaskCompletionSource? HoldPlay { get; init; }

    /// <summary>Optional intentionally uncooperative seek used to exercise cancellation and source replacement.</summary>
    public TaskCompletionSource? HoldSeek { get; init; }

    /// <summary>Signals that the play command reached the backend.</summary>
    public TaskCompletionSource PlayStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Signals that an absolute seek reached the backend.</summary>
    public TaskCompletionSource SeekStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The token delivered to the latest play or seek command.</summary>
    public CancellationToken CommandToken { get; private set; }

    /// <summary>Whether the test owner explicitly disposed this backend.</summary>
    public bool Disposed { get; private set; }

    /// <summary>The current controller subscription count.</summary>
    public int SubscriberCount => _changed?.GetInvocationList().Length ?? 0;

    /// <inheritdoc />
    public PlaybackSnapshot Snapshot { get; private set; } = new(PlaybackState.Stopped,
        PlaybackCapabilities.Play | PlaybackCapabilities.Pause | PlaybackCapabilities.Stop | PlaybackCapabilities.Seek |
        PlaybackCapabilities.Volume,
        TimeSpan.Zero, TimeSpan.FromSeconds(90));

    /// <summary>Records explicit backend ownership cleanup.</summary>
    public void Dispose()
    {
        Disposed = true;
    }

    /// <summary>Tracks event attachment separately from backend disposal.</summary>
    public event EventHandler? Changed
    {
        add => _changed += value;
        remove => _changed -= value;
    }

    /// <summary>Records play and optionally waits for the test to release an obsolete command.</summary>
    public async ValueTask PlayAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CommandToken = cancellationToken;
        Commands.Add("play");
        PlayStarted.TrySetResult();
        if (HoldPlay is not null)
        {
            await HoldPlay.Task;
        }

        Publish(Snapshot with { State = PlaybackState.Playing });
    }

    /// <summary>Records pause while retaining source position.</summary>
    public ValueTask PauseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Commands.Add("pause");
        Publish(Snapshot with { State = PlaybackState.Paused });
        return ValueTask.CompletedTask;
    }

    /// <summary>Records stop and resets source position.</summary>
    public ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Commands.Add("stop");
        Publish(Snapshot with { State = PlaybackState.Stopped, Position = TimeSpan.Zero });
        return ValueTask.CompletedTask;
    }

    /// <summary>Records the exact seek and optionally waits for the test to release an obsolete command.</summary>
    public async ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CommandToken = cancellationToken;
        Commands.Add("seek");
        SeekStarted.TrySetResult();
        if (HoldSeek is not null)
        {
            await HoldSeek.Task;
        }

        Publish(Snapshot with { Position = position });
    }

    /// <summary>Records the exact volume passed by the controller.</summary>
    public ValueTask SetVolumeAsync(double volume, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Commands.Add("volume");
        Publish(Snapshot with { Volume = volume });
        return ValueTask.CompletedTask;
    }

    /// <summary>Publishes a deterministic source observation.</summary>
    public void Publish(PlaybackSnapshot snapshot)
    {
        Snapshot = snapshot;
        _changed?.Invoke(this, EventArgs.Empty);
    }
}
