using System.Globalization;
using Xunit;
using Slfx77.Multitool.Core.Playback;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies actual transport routing, source retirement and unsupported-command behavior without native playback.</summary>
public sealed class PlaybackControllerTests
{
    /// <summary>Uses the backend state to distinguish resume from pause and never infers state from button captions.</summary>
    [Fact]
    public async Task ToggleUsesPublishedStateAndStopResetsTheSource()
    {
        var source = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.True(await controller.TogglePlayPauseAsync());
        Assert.Equal(PlaybackState.Playing, controller.Snapshot.State);
        Assert.True(await controller.TogglePlayPauseAsync());
        Assert.Equal(PlaybackState.Paused, controller.Snapshot.State);
        Assert.True(await controller.StopAsync());
        Assert.Equal(PlaybackState.Stopped, controller.Snapshot.State);
        Assert.Equal(new[] { "play", "pause", "stop" }, source.Commands);
    }

    /// <summary>Clamps absolute seeks to the known source duration and preserves an exact accepted volume.</summary>
    [Fact]
    public async Task SeekAndVolumeRespectSourceBounds()
    {
        var source = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.True(await controller.SeekAsync(TimeSpan.FromSeconds(-3)));
        Assert.Equal(TimeSpan.Zero, source.Snapshot.Position);
        Assert.True(await controller.SeekAsync(TimeSpan.FromMinutes(20)));
        Assert.Equal(source.Snapshot.Duration, source.Snapshot.Position);
        Assert.True(await controller.SetVolumeAsync(0.35));
        Assert.Equal(0.35, source.Snapshot.Volume);
        Assert.Throws<ArgumentOutOfRangeException>(() => controller.SetVolumeAsync(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => controller.SetVolumeAsync(1.1));
        Assert.Equal(3, source.Commands.Count);
    }

    /// <summary>Does not advertise successful operations for an unsupported backend or an unknown timeline.</summary>
    [Fact]
    public async Task UnsupportedCommandsNeverReachTheBackend()
    {
        var source = new PlaybackTestSession();
        source.Publish(source.Snapshot with { Capabilities = PlaybackCapabilities.Play, Duration = null });
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.False(await controller.StopAsync());
        Assert.False(await controller.SeekAsync(TimeSpan.FromSeconds(1)));
        Assert.False(await controller.SetVolumeAsync(0.5));
        Assert.Empty(source.Commands);
        Assert.True(await controller.TogglePlayPauseAsync());
        Assert.False(await controller.TogglePlayPauseAsync());
        Assert.Single(source.Commands);
    }

    /// <summary>Retires queued and active commands while allowing a new source to play before an uncooperative old command finishes.</summary>
    [Fact]
    public async Task SourceReplacementCancelsOldWorkAndRejectsLateFailure()
    {
        var first = new PlaybackTestSession { HoldPlay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var second = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(first);
        var active = controller.TogglePlayPauseAsync().AsTask();
        await first.PlayStarted.Task;
        var queued = controller.StopAsync().AsTask();
        controller.SetSession(second);
        Assert.True(first.CommandToken.IsCancellationRequested);
        Assert.False(await queued);
        Assert.True(await controller.TogglePlayPauseAsync());
        Assert.Equal(PlaybackState.Playing, controller.Snapshot.State);
        first.Publish(first.Snapshot with { State = PlaybackState.Failed, ErrorMessage = "obsolete" });
        first.HoldPlay.SetException(new InvalidDataException("late failure"));
        Assert.False(await active);
        Assert.Equal(second.Snapshot, controller.Snapshot);
        Assert.Equal(0, first.SubscriberCount);
        Assert.False(first.Disposed);
    }

    /// <summary>Caller cancellation remains observable for the current source and stops a queued command before dispatch.</summary>
    [Fact]
    public async Task CallerCancellationDoesNotBecomeASuccessfulCommand()
    {
        var source = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(source);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.TogglePlayPauseAsync(cancel.Token).AsTask());
        Assert.Empty(source.Commands);
    }

    /// <summary>Controller disposal releases subscriptions and cancels commands while leaving backend ownership with the caller.</summary>
    [Fact]
    public void DisposalDoesNotStopOrDisposeTheSource()
    {
        var source = new PlaybackTestSession();
        var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.Equal(1, source.SubscriberCount);
        controller.Dispose();
        controller.Dispose();
        Assert.Equal(0, source.SubscriberCount);
        Assert.False(source.Disposed);
        Assert.Empty(source.Commands);
        Assert.Throws<ObjectDisposedException>(() => controller.SetSession(source));
    }

    /// <summary>Formats shared playback strings in English and pseudo language without changing the selected state or process culture.</summary>
    [Fact]
    public void PlaybackCatalogExpandsDisplayTextOnly()
    {
        var culture = CultureInfo.CurrentCulture;
        var plain = PlaybackStrings.Create(CultureInfo.GetCultureInfo("de-DE"));
        var pseudo = PlaybackStrings.Create(CultureInfo.GetCultureInfo("de-DE"), true);
        Assert.Equal("Pause", plain.GetString("Playback.Pause"));
        Assert.StartsWith("[Pause", pseudo.GetString("Playback.Pause"));
        Assert.StartsWith("[Playback error: source#17/lang/1033", pseudo.Format("Playback.Error", "source#17/lang/1033"));
        Assert.Same(culture, CultureInfo.CurrentCulture);
    }
}
