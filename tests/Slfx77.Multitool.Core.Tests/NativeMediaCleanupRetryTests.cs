// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises actual native input-retirement retry without constructing a player or a substitute cleanup owner.</summary>
public sealed class NativeMediaCleanupRetryTests
{
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Only an input-stage failure admits retry, preserving completed dependents and releasing source prerequisites
    ///     last.
    /// </summary>
    [Fact]
    public async Task EligibleInputRetryPreservesSuccessfulStagesAndSourceLastOrder()
    {
        var order = new List<string>();
        var firstFailure = new IOException("The prepared file is still open.");
        var stageAttempts = 0;
        var waveform = new NativeMediaRetirementTestResource(() =>
        {
            order.Add("waveform");
            return ValueTask.CompletedTask;
        });
        var timeline = new NativeMediaRetirementTestResource(() =>
        {
            order.Add("timeline");
            return ValueTask.CompletedTask;
        });
        var bridge = new NativeMediaRetirementTestResource(() =>
        {
            order.Add("bridge");
            return ValueTask.CompletedTask;
        });
        var stage = new NativeMediaRetirementTestResource(() =>
        {
            order.Add("stage");
            stageAttempts++;
            if (stageAttempts == 1)
            {
                return ValueTask.FromException(firstFailure);
            }

            return ValueTask.CompletedTask;
        });
        var source = new NativeMediaRetirementTestResource(() =>
        {
            order.Add("source");
            return ValueTask.CompletedTask;
        });
        var input = new MediaInputOwner(bridge, stage, source);
        var eligible = false;
        var initial = NativeMediaInputRetirement.ReleaseAsync(input, waveform, null, timeline,
            Task.CompletedTask, () => eligible = true);
        Assert.Same(firstFailure,
            await Record.ExceptionAsync(() => initial.WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        Assert.True(eligible);
        Assert.Equal(0, source.DisposeCalls);
        var pending = new NativeMediaRetirements();
        pending.Add(initial, input, async () => await input.DisposeAsync());
        await pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(1, timeline.DisposeCalls);
        Assert.Equal(1, bridge.DisposeCalls);
        Assert.Equal(2, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
        Assert.Collection(order,
            value => Assert.Equal("waveform", value),
            value => Assert.Equal("timeline", value),
            value => Assert.Equal("bridge", value),
            value => Assert.Equal("stage", value),
            value => Assert.Equal("stage", value),
            value => Assert.Equal("source", value));
        await pending.DrainAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        await pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        Assert.Equal(2, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>A failed analysis cursor or canceled native shutdown cannot authorize release of prepared source bytes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedDependentNeverSignalsInputRetryEligibility(bool cancelNative)
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var failure = new IOException("Waveform decoder cleanup failed.");
        var waveform = new NativeMediaRetirementTestResource(() =>
        {
            if (!cancelNative)
            {
                return ValueTask.FromException(failure);
            }

            return ValueTask.CompletedTask;
        });
        var timeline = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        var eligibleNotifications = 0;
        var native = cancelNative ? Task.FromCanceled(cancellation.Token) : Task.CompletedTask;
        var initial = NativeMediaInputRetirement.ReleaseAsync(input, waveform, null, timeline, native,
            () => eligibleNotifications++);
        var reported =
            await Record.ExceptionAsync(() => initial.WaitAsync(Watchdog, TestContext.Current.CancellationToken));
        if (cancelNative)
        {
            Assert.Equal(cancellation.Token,
                Assert.IsAssignableFrom<OperationCanceledException>(reported).CancellationToken);
        }
        else
        {
            Assert.Same(failure, reported);
        }

        Assert.Equal(0, eligibleNotifications);
        Assert.Equal(0, input.DisposeCalls);
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(1, timeline.DisposeCalls);
        var pending = new NativeMediaRetirements();
        pending.Add(initial, (input, waveform, timeline));
        var retried = await Record.ExceptionAsync(() =>
            pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken));
        if (cancelNative)
        {
            Assert.Equal(cancellation.Token,
                Assert.IsAssignableFrom<OperationCanceledException>(retried).CancellationToken);
        }
        else
        {
            Assert.Same(failure, retried);
        }

        Assert.Equal(0, input.DisposeCalls);
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(1, timeline.DisposeCalls);
    }

    /// <summary>
    ///     Concurrent and callback-reentrant callers join the same published retry while its real input release is
    ///     pending.
    /// </summary>
    [Fact]
    public async Task ConcurrentAndReentrantRetryShareTheActivePass()
    {
        var failure = new IOException("The first input release failed.");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        var stage = new NativeMediaRetirementTestResource(() =>
        {
            attempts++;
            if (attempts == 1)
            {
                return ValueTask.FromException(failure);
            }

            return new ValueTask(release.Task);
        });
        var source = new NativeMediaRetirementTestResource();
        var input = new MediaInputOwner(stage, source);
        var initial = NativeMediaInputRetirement.ReleaseAsync(input, null, null);
        Assert.Same(failure,
            await Record.ExceptionAsync(() => initial.WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        var pending = new NativeMediaRetirements();
        Task? reentered = null;
        pending.Add(initial, input, async () =>
        {
            reentered = pending.RetryInputCleanupAsync();
            entered.TrySetResult();
            await input.DisposeAsync();
        });
        var retry = pending.RetryInputCleanupAsync();
        try
        {
            await entered.Task.WaitAsync(Watchdog, TestContext.Current.CancellationToken);
            Assert.Same(retry, reentered);
            Assert.Same(retry, pending.RetryInputCleanupAsync());
            Assert.False(retry.IsCompleted);
            Assert.Equal(0, source.DisposeCalls);
        }
        finally
        {
            release.TrySetResult();
        }

        await retry.WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        Assert.Equal(2, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>
    ///     A failed explicit retry reports that attempt's original error and retains the same source until a later pass
    ///     succeeds.
    /// </summary>
    [Fact]
    public async Task FailedRetryRetainsTheSourceForTheNextExplicitAttempt()
    {
        var firstFailure = new IOException("Initial file cleanup failed.");
        var retryFailure = new IOException("The first explicit retry still cannot release the file.");
        var attempts = 0;
        var stage = new NativeMediaRetirementTestResource(() =>
        {
            attempts++;
            if (attempts == 1)
            {
                return ValueTask.FromException(firstFailure);
            }

            if (attempts == 2)
            {
                return ValueTask.FromException(retryFailure);
            }

            return ValueTask.CompletedTask;
        });
        var source = new NativeMediaRetirementTestResource();
        var input = new MediaInputOwner(stage, source);
        var initial = NativeMediaInputRetirement.ReleaseAsync(input, null, null);
        Assert.Same(firstFailure,
            await Record.ExceptionAsync(() => initial.WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        var pending = new NativeMediaRetirements();
        pending.Add(initial, input, async () => await input.DisposeAsync());
        Assert.Same(retryFailure,
            await Record.ExceptionAsync(() =>
                pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        Assert.Equal(0, source.DisposeCalls);
        await pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        Assert.Equal(3, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
        await pending.DrainAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken);
        Assert.Equal(3, stage.DisposeCalls);
    }

    /// <summary>
    ///     Repairing one input cannot erase another unretryable failure, and later passes do not replay the successful
    ///     sibling.
    /// </summary>
    [Fact]
    public async Task UnretryableSiblingRemainsReportedAfterEligibleInputCompletes()
    {
        var blocked = new IOException("An independent native decoder still owns its input.");
        var firstFailure = new IOException("The independently prepared file initially failed release.");
        var attempts = 0;
        var stage = new NativeMediaRetirementTestResource(() =>
        {
            attempts++;
            if (attempts == 1)
            {
                return ValueTask.FromException(firstFailure);
            }

            return ValueTask.CompletedTask;
        });
        var source = new NativeMediaRetirementTestResource();
        var input = new MediaInputOwner(stage, source);
        var initial = NativeMediaInputRetirement.ReleaseAsync(input, null, null);
        Assert.Same(firstFailure,
            await Record.ExceptionAsync(() => initial.WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        var pending = new NativeMediaRetirements();
        pending.Add(Task.FromException(blocked), new object());
        pending.Add(initial, input, async () => await input.DisposeAsync());
        Assert.Same(blocked,
            await Record.ExceptionAsync(() =>
                pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        Assert.Equal(2, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
        Assert.Same(blocked,
            await Record.ExceptionAsync(() =>
                pending.RetryInputCleanupAsync().WaitAsync(Watchdog, TestContext.Current.CancellationToken)));
        Assert.Equal(2, stage.DisposeCalls);
        Assert.Equal(1, source.DisposeCalls);
    }
}
