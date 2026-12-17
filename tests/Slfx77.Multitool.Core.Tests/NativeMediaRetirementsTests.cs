using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the exact native session retirement collection without a substitute player or dispatcher.</summary>
public sealed class NativeMediaRetirementsTests
{
    /// <summary>
    ///     Returning after retained activation failure transfers ownership, preventing preparation from releasing native
    ///     prerequisites.
    /// </summary>
    [Fact]
    public async Task PartialActivationFailureTransfersInputWithoutPrematureDisposal()
    {
        var activation = new InvalidOperationException("Native activation failed.");
        var retirement = new IOException("Native cleanup failed.");
        var failure = new AggregateException(activation, retirement);
        var input = new NativeMediaRetirementTestResource();
        var pending = new NativeMediaRetirements();
        await using var preparation = new OwnedPreparation<NativeMediaRetirementTestResource>();
        var adopted = await preparation.RunAsync(_ => Task.FromResult(input), result =>
            pending.AddFailed(failure, result), TestContext.Current.CancellationToken);
        Assert.True(adopted);
        await preparation.DisposeAsync();
        Assert.Equal(0, input.DisposeCalls);
        var reported = await Assert.ThrowsAsync<AggregateException>(() => pending.DrainAsync());
        Assert.Same(failure, reported);
        Assert.Equal(new Exception[] { activation, retirement }, reported.InnerExceptions);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>A failed Clear cannot be forgotten before a later session shutdown observes it.</summary>
    [Fact]
    public async Task FailedClearRemainsVisibleToSubsequentShutdown()
    {
        var failure = new IOException("Synthetic decoder retirement failure.");
        var retirement = Task.FromException(failure);
        var pending = new NativeMediaRetirements();
        pending.Add(retirement, new object());
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending.DrainAsync()));
        // Replace's terminal cleanup uses this same method; failure must still remain owned.
        pending.RemoveSuccessful(retirement);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending.DrainAsync()));
    }

    /// <summary>Every captured cleanup finishes before a failure is returned, and successful siblings need no retry.</summary>
    [Fact]
    public async Task FailureDoesNotSkipAnotherPendingCleanup()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Synthetic failure.");
        var pending = new NativeMediaRetirements();
        pending.Add(Task.FromException(failure), new object());
        pending.Add(release.Task, new object());
        var drain = pending.DrainAsync();
        Assert.False(drain.IsCompleted);
        release.SetResult();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => drain));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending.DrainAsync()));
    }

    /// <summary>A failed cleanup added by pending recovery faults the current drain and remains retained for later reporting.</summary>
    [Fact]
    public async Task LaterRetirementIsNotRemovedByAnEarlierSnapshot()
    {
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Later retirement failure.");
        var pending = new NativeMediaRetirements();
        pending.Add(first.Task, new object());
        var earlierDrain = pending.DrainAsync();
        pending.AddFailed(failure, new object());
        first.SetResult();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => earlierDrain));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending.DrainAsync()));
    }

    /// <summary>A successful cleanup added during a pending drain must finish before that same drain returns.</summary>
    [Fact]
    public async Task SuccessfulWorkAddedDuringDrainIsAlsoAwaited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Default scheduler plus inline completion makes the first await continue before the pending-state assertion.
        await Task.Run(async () =>
        {
            var pending = new NativeMediaRetirements();
            var first = new TaskCompletionSource();
            var later = new TaskCompletionSource();
            pending.Add(first.Task, new object());
            var drain = pending.DrainAsync();
            pending.Add(later.Task, new object());
            first.SetResult();
            Assert.False(drain.IsCompleted);
            later.SetResult();
            await drain.WaitAsync(cancellationToken);
            Assert.True(pending.DrainAsync().IsCompletedSuccessfully);
        }, cancellationToken);
    }
}
