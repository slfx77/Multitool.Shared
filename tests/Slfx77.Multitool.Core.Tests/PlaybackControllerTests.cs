using System.Globalization;
using Slfx77.Multitool.Core.Playback;
using Xunit;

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
        Assert.True(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PlaybackState.Playing, controller.Snapshot.State);
        Assert.True(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PlaybackState.Paused, controller.Snapshot.State);
        Assert.True(await controller.StopAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PlaybackState.Stopped, controller.Snapshot.State);
        Assert.Collection(source.Commands,
            command => Assert.Equal("play", command),
            command => Assert.Equal("pause", command),
            command => Assert.Equal("stop", command));
    }

    /// <summary>Clamps absolute seeks to the known source duration and preserves an exact accepted volume.</summary>
    [Fact]
    public async Task SeekAndVolumeRespectSourceBounds()
    {
        var source = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.True(await controller.SeekAsync(TimeSpan.FromSeconds(-3), TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.Zero, source.Snapshot.Position);
        Assert.True(await controller.SeekAsync(TimeSpan.FromMinutes(20), TestContext.Current.CancellationToken));
        Assert.Equal(source.Snapshot.Duration, source.Snapshot.Position);
        Assert.True(await controller.SetVolumeAsync(0.35, TestContext.Current.CancellationToken));
        Assert.Equal(0.35, source.Snapshot.Volume);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await controller.SetVolumeAsync(double.NaN, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await controller.SetVolumeAsync(1.1, TestContext.Current.CancellationToken));
        Assert.Equal(3, source.Commands.Count);
    }

    /// <summary>Does not advertise successful operations for a backend that lacks the required capability.</summary>
    [Fact]
    public async Task UnsupportedCommandsNeverReachTheBackend()
    {
        var source = new PlaybackTestSession();
        source.Publish(source.Snapshot with { Capabilities = PlaybackCapabilities.Play, Duration = null });
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.False(await controller.StopAsync(TestContext.Current.CancellationToken));
        Assert.False(await controller.SeekAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
        Assert.False(await controller.SetVolumeAsync(0.5, TestContext.Current.CancellationToken));
        Assert.Empty(source.Commands);
        Assert.True(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        Assert.False(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        Assert.Single(source.Commands);
    }

    /// <summary>Preserves the absolute position and paused state when a seekable source has no aggregate duration.</summary>
    [Fact]
    public async Task UnknownDurationSeekPreservesAbsoluteTimeAndPlaybackState()
    {
        var source = new PlaybackTestSession();
        source.Publish(source.Snapshot with { Duration = null, State = PlaybackState.Paused });
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.True(await controller.SeekAsync(TimeSpan.FromSeconds(125.5), TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.FromSeconds(125.5), controller.Snapshot.Position);
        Assert.True(await controller.SeekAsync(TimeSpan.MaxValue, TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.MaxValue, controller.Snapshot.Position);
        Assert.True(await controller.SeekAsync(TimeSpan.MinValue, TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.Zero, controller.Snapshot.Position);
        Assert.Equal(PlaybackState.Paused, controller.Snapshot.State);
        Assert.Null(controller.Snapshot.Duration);
    }

    /// <summary>A known empty or invalid duration retains the existing unsupported-seek behavior.</summary>
    /// <param name="ticks">A nonpositive explicitly known duration.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task KnownNonpositiveDurationCannotSeek(long ticks)
    {
        var source = new PlaybackTestSession();
        source.Publish(source.Snapshot with { Duration = TimeSpan.FromTicks(ticks) });
        using var controller = new PlaybackController();
        controller.SetSession(source);
        Assert.False(await controller.SeekAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
        Assert.Empty(source.Commands);
    }

    /// <summary>
    ///     Retires active and queued absolute seeks without allowing an obsolete failure to affect the replacement
    ///     source.
    /// </summary>
    [Fact]
    public async Task UnknownDurationSeekRejectsSourceReplacementCompletions()
    {
        var first = new PlaybackTestSession
            { HoldSeek = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        first.Publish(first.Snapshot with { Duration = null });
        var second = new PlaybackTestSession();
        second.Publish(second.Snapshot with { Duration = null });
        using var controller = new PlaybackController();
        controller.SetSession(first);
        var active = controller.SeekAsync(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken).AsTask();
        await first.SeekStarted.Task;
        var queued = controller.SeekAsync(TimeSpan.FromSeconds(100), TestContext.Current.CancellationToken).AsTask();
        try
        {
            controller.SetSession(second);
            Assert.True(first.CommandToken.IsCancellationRequested);
            Assert.False(await queued);
            Assert.True(await controller.SeekAsync(TimeSpan.FromSeconds(5.5), TestContext.Current.CancellationToken));
            first.HoldSeek.SetException(new InvalidDataException("obsolete seek"));
            Assert.False(await active);
            Assert.Equal(second.Snapshot, controller.Snapshot);
            Assert.Equal(TimeSpan.FromSeconds(5.5), controller.Snapshot.Position);
            Assert.Single(first.Commands);
            Assert.Equal(0, first.SubscriberCount);
            Assert.False(first.Disposed);
        }
        finally
        {
            first.HoldSeek.TrySetResult();
        }
    }

    /// <summary>Cancels a queued unknown-duration seek before decoder dispatch while preserving the active generation.</summary>
    [Fact]
    public async Task CallerCancellationRejectsQueuedUnknownDurationSeek()
    {
        var source = new PlaybackTestSession
            { HoldPlay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        source.Publish(source.Snapshot with { Duration = null });
        using var controller = new PlaybackController();
        controller.SetSession(source);
        var active = controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken).AsTask();
        await source.PlayStarted.Task;
        using var cancellation = new CancellationTokenSource();
        var queued = controller.SeekAsync(TimeSpan.FromSeconds(123), cancellation.Token).AsTask();
        try
        {
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
            Assert.Equal("play", Assert.Single(source.Commands));
            Assert.False(source.CommandToken.IsCancellationRequested);
        }
        finally
        {
            source.HoldPlay.TrySetResult();
            Assert.True(await active);
        }
    }

    /// <summary>
    ///     Retires queued and active commands while allowing a new source to play before an uncooperative old command
    ///     finishes.
    /// </summary>
    [Fact]
    public async Task SourceReplacementCancelsOldWorkAndRejectsLateFailure()
    {
        var first = new PlaybackTestSession
            { HoldPlay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var second = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(first);
        var active = controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken).AsTask();
        await first.PlayStarted.Task;
        var queued = controller.StopAsync(TestContext.Current.CancellationToken).AsTask();
        controller.SetSession(second);
        Assert.True(first.CommandToken.IsCancellationRequested);
        Assert.False(await queued);
        Assert.True(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PlaybackState.Playing, controller.Snapshot.State);
        first.Publish(first.Snapshot with { State = PlaybackState.Failed, ErrorMessage = "obsolete" });
        first.HoldPlay.SetException(new InvalidDataException("late failure"));
        Assert.False(await active);
        Assert.Equal(second.Snapshot, controller.Snapshot);
        Assert.Equal(0, first.SubscriberCount);
        Assert.False(first.Disposed);
    }

    /// <summary>
    ///     A failing backend cancellation callback cannot suppress the replacement notification or retain the retired
    ///     subscription.
    /// </summary>
    [Fact]
    public async Task SourceReplacementIsPublishedWhenCancellationCallbackThrows()
    {
        var first = new PlaybackTestSession
            { HoldPlay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var second = new PlaybackTestSession();
        using var controller = new PlaybackController();
        controller.SetSession(first);
        var active = controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken).AsTask();
        await first.PlayStarted.Task;
        using var registration =
            first.CommandToken.Register(() => throw new InvalidOperationException("backend cancellation failed"));
        var notifications = 0;
        controller.Changed += (_, _) => notifications++;
        try
        {
            var error = Assert.Throws<AggregateException>(() => controller.SetSession(second));
            Assert.IsType<InvalidOperationException>(Assert.Single(error.Flatten().InnerExceptions));
            Assert.Equal(1, notifications);
            Assert.Equal(second.Snapshot, controller.Snapshot);
            Assert.Equal(0, first.SubscriberCount);
            Assert.False(first.Disposed);
            Assert.True(await controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            first.HoldPlay.TrySetResult();
            Assert.False(await active);
        }
    }

    /// <summary>Disposal remains complete and repeatable even when an active backend rejects cancellation.</summary>
    [Fact]
    public async Task DisposalReleasesSubscriptionsWhenCancellationCallbackThrows()
    {
        var source = new PlaybackTestSession
            { HoldPlay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var controller = new PlaybackController();
        controller.SetSession(source);
        var active = controller.TogglePlayPauseAsync(TestContext.Current.CancellationToken).AsTask();
        await source.PlayStarted.Task;
        using var registration =
            source.CommandToken.Register(() => throw new InvalidOperationException("backend cancellation failed"));
        try
        {
            Assert.Throws<AggregateException>(controller.Dispose);
            controller.Dispose();
            Assert.Equal(0, source.SubscriberCount);
            Assert.Equal(PlaybackSnapshot.Empty, controller.Snapshot);
            Assert.False(source.Disposed);
            Assert.Throws<ObjectDisposedException>(() => controller.SetSession(source));
        }
        finally
        {
            source.HoldPlay.TrySetResult();
            Assert.False(await active);
        }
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
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.TogglePlayPauseAsync(cancel.Token).AsTask());
        Assert.Empty(source.Commands);
    }

    /// <summary>
    ///     Controller disposal releases subscriptions and cancels commands while leaving backend ownership with the
    ///     caller.
    /// </summary>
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

    /// <summary>
    ///     Formats shared playback strings in English and pseudo language without changing the selected state or process
    ///     culture.
    /// </summary>
    [Fact]
    public void PlaybackCatalogExpandsDisplayTextOnly()
    {
        var culture = CultureInfo.CurrentCulture;
        var plain = PlaybackStrings.Create(CultureInfo.GetCultureInfo("de-DE"));
        var pseudo = PlaybackStrings.Create(CultureInfo.GetCultureInfo("de-DE"), true);
        Assert.Equal("Pause", plain.GetString("Playback.Pause"));
        Assert.StartsWith("[Pause", pseudo.GetString("Playback.Pause"));
        Assert.StartsWith("[Playback error: source#17/lang/1033",
            pseudo.Format("Playback.Error", "source#17/lang/1033"));
        Assert.Same(culture, CultureInfo.CurrentCulture);
    }
}
