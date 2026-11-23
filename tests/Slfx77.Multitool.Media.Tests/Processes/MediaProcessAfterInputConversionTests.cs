// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks producer-or-exit completion grace without changing the existing quiet conversion profile.</summary>
public sealed class MediaProcessAfterInputConversionTests
{
    /// <summary>Actual stderr EOF does not start grace while the producer and both fixture processes remain live.</summary>
    [Fact]
    public async Task StderrEofDoesNotStartGraceBeforeInputCompletion()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var producerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var producerRetired = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerRetired);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAfterInputAsync(
            Conversion(fixture.Tree(overflowAfterStderr: true)), async (_, token) =>
            {
                producerEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    producerRetired = true;
                }
            }, completeStandardError: token =>
            {
                token.ThrowIfCancellationRequested();
                stderrEnded.TrySetResult();
                return ValueTask.CompletedTask;
            }, inputOwner: lease, completionGrace: TimeSpan.FromMilliseconds(300),
            cancellationToken: cancellation.Token);
        try
        {
            await producerEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            await fixture.WaitReadyAsync();
            fixture.Release();
            await fixture.WaitSignalAsync("stderr-closed");
            await stderrEnded.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);

            // Timing begins after actual EOF/readiness, never during cold shell startup.
            await Task.Delay(TimeSpan.FromMilliseconds(900), TestContext.Current.CancellationToken);
            Assert.False(conversion.IsCompleted);
            Assert.Equal(0, lease.Attempts);
            fixture.AssertAlive();
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>Finishing the producer starts grace even when the live encoder keeps stderr open and emits nothing.</summary>
    [Fact]
    public async Task InputCompletionStartsGraceForAQuietLiveTree()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var finishInput = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var producerRetired = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerRetired);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAfterInputAsync(Conversion(fixture.Tree()),
            async (_, token) =>
            {
                try
                {
                    await finishInput.Task.WaitAsync(token);
                }
                finally
                {
                    producerRetired = true;
                }
            }, inputOwner: lease, completionGrace: TimeSpan.FromMilliseconds(300),
            cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            Assert.False(conversion.IsCompleted);
            finishInput.TrySetResult();

            await Assert.ThrowsAsync<TimeoutException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            fixture.AssertExited();
            Assert.True(producerRetired);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            finishInput.TrySetResult();
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>Parent exit starts grace while both the cooperative producer and actual-EOF callback are still pending.</summary>
    /// <remarks>
    ///     Windows jobs retain exited-parent descendants; that orphan guarantee is explicitly unsupported on other
    ///     platforms.
    /// </remarks>
    [Fact]
    public async Task ParentExitStartsGraceBeforeProducerOrEofCallbackCompletes()
    {
        Assert.SkipWhen(!OperatingSystem.IsWindows(),
            "Exited-parent descendant ownership requires the Windows job profile.");
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var producerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var eofEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var producerRetired = false;
        var eofRetired = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerRetired);
            Assert.True(eofRetired);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAfterInputAsync(
            Conversion(fixture.Tree(exitParent: true)),
            async (_, token) =>
            {
                producerEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    producerRetired = true;
                }
            }, completeStandardError: async token =>
            {
                eofEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    eofRetired = true;
                }
            }, inputOwner: lease, completionGrace: TimeSpan.FromSeconds(2),
            cancellationToken: cancellation.Token);
        try
        {
            await producerEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            fixture.Release();
            await eofEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);

            await Assert.ThrowsAsync<TimeoutException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.True(producerRetired);
            Assert.True(eofRetired);
            fixture.AssertExited();
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>
    ///     An original producer failure aborts the live tree and keeps failed source release behind an explicit owner
    ///     retry.
    /// </summary>
    [Fact]
    public async Task ProducerFailurePreservesCauseAndRetainsFailedInputForRetry()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var failProducer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new InvalidDataException("The original frame producer failed.");
        var cleanup = new IOException("The source remains retained.");
        var rejectRelease = true;
        var producerRetired = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerRetired);
            fixture.AssertExitedWithoutWaiting();
            if (rejectRelease)
            {
                throw cleanup;
            }
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAfterInputAsync(Conversion(fixture.Tree()),
            async (_, token) =>
            {
                try
                {
                    await failProducer.Task.WaitAsync(token);
                    throw expected;
                }
                finally
                {
                    producerRetired = true;
                }
            }, inputOwner: lease, cancellationToken: cancellation.Token);
        StreamingMediaProcess? retirement = null;
        try
        {
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            failProducer.TrySetResult();
            var actual = await Assert.ThrowsAsync<InvalidDataException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.Same(expected, actual);
            Assert.Same(cleanup, actual.Data["StreamingMediaProcess.CleanupFailure"]);
            retirement = Assert.IsType<StreamingMediaProcess>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.Equal(0, lease.CompletedReleases);
            var attempts = lease.Attempts;
            Assert.True(attempts >= 1);
            rejectRelease = false;
            await retirement.DisposeAsync();
            Assert.Equal(attempts + 1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
            await retirement.DisposeAsync();
            Assert.Equal(attempts + 1, lease.Attempts);
        }
        finally
        {
            rejectRelease = false;
            failProducer.TrySetResult();
            await cancellation.CancelAsync();
            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }

            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>
    ///     Cancellation keeps its original token and drains producer and EOF work before releasing the exited tree's
    ///     input.
    /// </summary>
    [Fact]
    public async Task CancellationDrainsProducerAndEofCallbackBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var producerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var eofEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var producerRetired = false;
        var eofRetired = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerRetired);
            Assert.True(eofRetired);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAfterInputAsync(
            Conversion(fixture.Tree(overflowAfterStderr: true)), async (_, token) =>
            {
                producerEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    producerRetired = true;
                }
            }, completeStandardError: async token =>
            {
                eofEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    eofRetired = true;
                }
            }, inputOwner: lease, cancellationToken: cancellation.Token);
        try
        {
            await producerEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            await fixture.WaitReadyAsync();
            fixture.Release();
            await fixture.WaitSignalAsync("stderr-closed");
            await eofEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            fixture.AssertAlive();
            Assert.Equal(0, lease.Attempts);
            await cancellation.CancelAsync();

            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.True(producerRetired);
            Assert.True(eofRetired);
            fixture.AssertExited();
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>Applies the new profile's existing pipe contract to an unchanged trusted fixture command.</summary>
    /// <param name="command">The existing fixture invocation, with stderr already redirected.</param>
    /// <returns>The same command with binary stdin and unredirected stdout.</returns>
    private static ProcessStartInfo Conversion(ProcessStartInfo command)
    {
        command.RedirectStandardOutput = false;
        command.RedirectStandardInput = true;
        return command;
    }

    /// <summary>Observes the original conversion and retries a reachable failed process owner during test teardown.</summary>
    /// <param name="conversion">The original published task; no new process is started.</param>
    /// <returns>Completion after bounded observation and any reachable retirement retry.</returns>
    private static async Task ObserveCleanupAsync(Task<MediaProcessResult> conversion)
    {
        try
        {
            await conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        }
        catch (Exception failure)
        {
            if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable retirement)
            {
                await retirement.DisposeAsync();
            }
        }
    }

    /// <summary>Bounds fixture tests independently of the production profile's producer/exit completion trigger.</summary>
    /// <returns>A caller-owned watchdog linked to test-runner cancellation.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
