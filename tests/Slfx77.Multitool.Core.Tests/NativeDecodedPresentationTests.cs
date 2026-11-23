using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises the production decoded-session owner through successful and unsafe native bridge retirements.</summary>
public sealed class NativeDecodedPresentationTests
{
    /// <summary>Fixed prepared-input limits and scale survive a video-track change without copying a stale adaptive plan.</summary>
    [Fact]
    public async Task FixedInputRetainsBudgetAndRefreshesSelectedGeometry()
    {
        var first = new DecodedVideoFormat(2, 2, 2, 2);
        var second = new DecodedVideoFormat(4, 2, 8, 2);
        var session = new NativeDecodedPresentationTestSession
        {
            Description = new DecodedMediaDescription([
                new DecodedMediaTrack("video:0", DecodedMediaKind.Video, "rgba", true, Video: first),
                new DecodedMediaTrack("video:1", DecodedMediaKind.Video, "rgba", true, Video: second)
            ], TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(10), DecodedMediaSeekKind.Indexed),
            Selection = new DecodedMediaTrackSelection("video:0", null)
        };
        var presentation = new NativeDecodedPresentation(session, new VideoPresentationOptions(), first,
            (5, 8192), 3, CancellationToken.None)
        {
            Plan = new VideoPresentationPlan(7, true, 10, 10, 2048)
        };

        session.Selection = new DecodedMediaTrackSelection("video:1", null);
        presentation.UpdateSelectedVideoFormat();

        Assert.Same(session, presentation.Session);
        Assert.Same(second, presentation.Format);
        Assert.Equal((5, 8192L), presentation.FixedBridgeBudget!.Value);
        Assert.Equal(3, presentation.Scale);
        Assert.Null(presentation.Plan);
        Assert.Equal(TimeSpan.FromSeconds(-1), presentation.Session.Description.TimelineOrigin);
        session.Selection = new DecodedMediaTrackSelection(null, null);
        presentation.UpdateSelectedVideoFormat();
        Assert.Null(presentation.Format);
        Assert.Equal(3, presentation.Scale);
        await presentation.DisposeAsync();
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Invalid selected track metadata leaves the last validated geometry available for failure handling.</summary>
    [Fact]
    public async Task UnsupportedSelectedVideoDoesNotReplaceKnownGeometry()
    {
        var first = new DecodedVideoFormat(2, 2, 2, 2);
        var session = new NativeDecodedPresentationTestSession
        {
            Description = new DecodedMediaDescription([
                new DecodedMediaTrack("video:0", DecodedMediaKind.Video, "rgba", true, Video: first),
                new DecodedMediaTrack("video:1", DecodedMediaKind.Video, "unknown", false)
            ], TimeSpan.Zero, null, DecodedMediaSeekKind.Indexed),
            Selection = new DecodedMediaTrackSelection("video:1", null)
        };
        var presentation = new NativeDecodedPresentation(session, new VideoPresentationOptions(), first,
            (2, 1024), 1, CancellationToken.None);

        Assert.Throws<InvalidDataException>(presentation.UpdateSelectedVideoFormat);
        Assert.Same(first, presentation.Format);
        await presentation.DisposeAsync();
    }

    /// <summary>Input adoption binds the exact source token once without allowing cancellation to bypass a draining bridge.</summary>
    [Fact]
    public async Task BoundSourceCancellationPreservesDecoderUntilBridgeRetirement()
    {
        using var source = new CancellationTokenSource();
        var session = new NativeDecodedPresentationTestSession();
        var presentation = new NativeDecodedPresentation(session, new VideoPresentationOptions(), null,
            (2, 1024), 1, CancellationToken.None);
        presentation.BindSourceLifetime(source.Token);
        Assert.Equal(source.Token, presentation.SourceLifetime);
        Assert.Throws<InvalidOperationException>(() => presentation.BindSourceLifetime(CancellationToken.None));
        var bridge = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        presentation.TrackRetirement(() => bridge.Task);

        source.Cancel();
        Assert.True(presentation.SourceLifetime.IsCancellationRequested);
        var retirement = presentation.DisposeAsync().AsTask();
        Assert.False(retirement.IsCompleted);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Throws<ObjectDisposedException>(() => presentation.BindSourceLifetime(CancellationToken.None));
        Assert.Throws<ObjectDisposedException>(presentation.UpdateSelectedVideoFormat);
        bridge.SetResult();
        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Replacement admission requires the actual input retirement to begin and finish before decoder reuse.</summary>
    [Fact]
    public async Task ReaderAdmissionRequiresCompletedInputRetirement()
    {
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        Task? inputRetirement = null;
        presentation.TrackRetirement(() => inputRetirement);
        Assert.Throws<InvalidOperationException>(presentation.RequireRetiredReaders);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        inputRetirement = pending.Task;
        Assert.Throws<InvalidOperationException>(presentation.RequireRetiredReaders);
        pending.SetResult();
        presentation.RequireRetiredReaders();
        Assert.Equal(0, session.DisposeCalls);
        await presentation.DisposeAsync();
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>The decoder remains alive until every registered bridge has finished successfully.</summary>
    [Fact]
    public async Task SuccessfulDisposalWaitsForEveryBridge()
    {
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(first.Task);
        presentation.TrackRetirement(second.Task);

        var disposal = presentation.DisposeAsync().AsTask();
        second.SetResult();
        Assert.False(disposal.IsCompleted);
        Assert.Equal(0, session.DisposeCalls);
        first.SetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>A failed bridge does not skip another pending bridge or release their retained decoder.</summary>
    [Fact]
    public async Task FailedRetirementStillDrainsPendingBridgeWithoutDisposingSession()
    {
        var failure = new IOException("Native player did not detach.");
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(Task.FromException(failure));
        presentation.TrackRetirement(pending.Task);
        Assert.Throws<InvalidOperationException>(presentation.RequireRetiredReaders);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        Assert.Equal(0, session.DisposeCalls);
        pending.SetResult();
        Assert.Same(failure,
            await Assert.ThrowsAsync<IOException>(() => disposal.WaitAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, session.DisposeCalls);
        Assert.Same(disposal, presentation.DisposeAsync().AsTask());
    }

    /// <summary>Independent bridge failures are preserved together after every retirement has settled.</summary>
    [Fact]
    public async Task MultipleRetirementFailuresAreReportedWithoutDisposingSession()
    {
        var first = new IOException("Player detachment failed.");
        var second = new InvalidOperationException("Source detachment failed.");
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(Task.FromException(first));
        presentation.TrackRetirement(pending.Task);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        pending.SetException(second);
        var failure =
            await Assert.ThrowsAsync<AggregateException>(() =>
                disposal.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new Exception[] { first, second }, failure.InnerExceptions);
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>Canceled bridge retirement is not evidence that its decoder prerequisites can be released.</summary>
    [Fact]
    public async Task CanceledRetirementPreservesSession()
    {
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(Task.FromCanceled(new CancellationToken(true)));
        Assert.Throws<InvalidOperationException>(presentation.RequireRetiredReaders);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => presentation.DisposeAsync().AsTask());
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>Repeated disposal shares one operation while the decoder's own asynchronous cleanup is pending.</summary>
    [Fact]
    public async Task SessionDisposalIsRequestedOnce()
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession(() => new ValueTask(released.Task));
        var presentation = Create(session);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.Same(disposal, presentation.DisposeAsync().AsTask());
        Assert.False(disposal.IsCompleted);
        Assert.Equal(1, session.DisposeCalls);
        released.SetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(disposal, presentation.DisposeAsync().AsTask());
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Starting disposal closes registration immediately, including while existing bridges are still draining.</summary>
    [Fact]
    public async Task RetirementRegistrationAfterDisposalBeginsIsRejected()
    {
        var bridge = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(bridge.Task);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.Throws<ObjectDisposedException>(() => presentation.TrackRetirement(Task.CompletedTask));
        bridge.SetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Throws<ObjectDisposedException>(() => presentation.TrackRetirement(Task.CompletedTask));
    }

    /// <summary>A synchronously reentrant decoder cannot register another reader or begin a second disposal.</summary>
    [Fact]
    public async Task ReentrantDisposalObservesClosedRegistrationAndSharedTask()
    {
        NativeDecodedPresentation? presentation = null;
        Task? reentrant = null;
        var session = new NativeDecodedPresentationTestSession(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => presentation!.TrackRetirement(Task.CompletedTask));
            reentrant = presentation!.DisposeAsync().AsTask();
            return ValueTask.CompletedTask;
        });
        presentation = Create(session);

        var disposal = presentation.DisposeAsync().AsTask();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(disposal, reentrant);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>An input registered before adoption can begin cleanup later, and its decoder waits for that cleanup.</summary>
    [Fact]
    public async Task DeferredInputRetirementWaitsForDisposalStartedAfterRegistration()
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        Task? inputRetirement = null;
        presentation.TrackRetirement(() => inputRetirement);
        inputRetirement = released.Task;

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        Assert.Equal(0, session.DisposeCalls);
        released.SetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>An input that never starts disposal fails promptly while preserving its decoder.</summary>
    [Fact]
    public async Task UnstartedInputRetirementIsRejectedWithoutHanging()
    {
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(() => null);
        Assert.Throws<InvalidOperationException>(presentation.RequireRetiredReaders);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.True(disposal.IsCompleted);
        await Assert.ThrowsAsync<InvalidOperationException>(() => disposal);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Throws<ObjectDisposedException>(() => presentation.TrackRetirement(() => Task.CompletedTask));
    }

    /// <summary>A missing disposal does not prevent the owner from draining another input that already started cleanup.</summary>
    [Fact]
    public async Task UnstartedInputStillDrainsOtherStartedRetirements()
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(() => null);
        presentation.TrackRetirement(() => released.Task);

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        released.SetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            disposal.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>
    ///     Failed input cleanup before adoption remains visible through the registered disposal observer, and the
    ///     preparation keeps the stale input for its own explicit shutdown retry.
    /// </summary>
    [Fact]
    public async Task FailedStaleInputDisposalPreservesDecodedSession()
    {
        var failure = new IOException("Stale input bridge did not close.");
        Task? inputRetirement = null;
        var input = new NativeMediaRetirementTestResource(() =>
        {
            inputRetirement = Task.FromException(failure);
            return new ValueTask(inputRetirement);
        });
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        presentation.TrackRetirement(() => inputRetirement);
        using var lifetime = new CancellationTokenSource();
        var preparation = new OwnedPreparation<NativeMediaRetirementTestResource>();
        var prepared =
            new TaskCompletionSource<NativeMediaRetirementTestResource>(TaskCreationOptions
                .RunContinuationsAsynchronously);
        var operation = preparation.RunAsync(_ => prepared.Task,
            _ => Assert.Fail("Canceled input must not be adopted."), lifetime.Token);
        lifetime.Cancel();
        prepared.SetResult(input);
        Assert.Same(failure,
            await Assert.ThrowsAsync<IOException>(() => operation.WaitAsync(TestContext.Current.CancellationToken)));

        var disposal = presentation.DisposeAsync().AsTask();
        Assert.Same(failure,
            await Assert.ThrowsAsync<IOException>(() => disposal.WaitAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(1, input.DisposeCalls);
        Assert.Equal(0, session.DisposeCalls);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            preparation.DisposeAsync().AsTask().WaitAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(2, input.DisposeCalls);
        Assert.Equal(0, session.DisposeCalls);
    }

    /// <summary>A later bridge prunes completed input observers so repeated resizing does not retain successful history.</summary>
    [Fact]
    public async Task RegisteringNewInputPrunesSuccessfullyRetiredObservers()
    {
        var session = new NativeDecodedPresentationTestSession();
        var presentation = Create(session);
        var observations = 0;
        presentation.TrackRetirement(() =>
        {
            observations++;
            return Task.CompletedTask;
        });
        presentation.TrackRetirement(() => Task.CompletedTask);
        Assert.Equal(1, observations);

        await presentation.DisposeAsync();
        Assert.Equal(1, observations);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Constructs the actual shared owner with no video or source cancellation needed by retirement tests.</summary>
    /// <param name="session">The decoder whose ownership and cleanup calls are observed.</param>
    /// <returns>The production presentation owner.</returns>
    private static NativeDecodedPresentation Create(IDecodedMediaSession session)
    {
        return new NativeDecodedPresentation(session, new VideoPresentationOptions(), null, CancellationToken.None);
    }
}
