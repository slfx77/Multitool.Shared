// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Text;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks live borrowed progress callbacks and input ownership through the existing conversion process owner.</summary>
public sealed class MediaProcessOwnedProgressTests
{
    /// <summary>A blocked progress callback remains sequential while optional input and oversized diagnostics drain completely.</summary>
    [Fact]
    public async Task LiveProgressBackpressurePreservesAllChunksAndFinalEof()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        const int inputBlocks = 128;
        const int blockSize = 65536;
        const int diagnosticLength = 2 * MediaProcessRunner.MaximumRetainedErrorCharacters;
        var expected = "started|" + new string('x', diagnosticLength) + "|bytes=8388608|final";
        var received = new StringBuilder();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var activeCallbacks = 0;
        var chunkCount = 0;
        var eofCount = 0;
        var producerFinished = false;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(producerFinished);
            Assert.Equal(1, eofCount);
        });
        var command = Conversion(fixture.Command(
            "[Console]::Error.Write('started|'); [Console]::Error.Write('x' * 2097152); [Console]::Error.Flush(); " +
            "$inputPipe = [Console]::OpenStandardInput(); $bytes = New-Object byte[] 65536; $total = 0; " +
            "while (($count = $inputPipe.Read($bytes, 0, $bytes.Length)) -ne 0) { $total += $count }; " +
            "[Console]::Error.Write('|bytes=' + $total + '|final');",
            "printf 'started|' >&2; head -c 2097152 /dev/zero | tr '\\000' x >&2; " +
            "count=$(wc -c | tr -d '[:space:]'); printf '|bytes=%s|final' \"$count\" >&2"), withInput: true);
        var conversion = MediaProcessRunner.RunOwnedConversionAsync(command,
            produceStandardInput: async (input, token) =>
            {
                var block = new byte[blockSize];
                for (var index = 0; index < inputBlocks; index++)
                {
                    await input.WriteAsync(block, token);
                }
                producerFinished = true;
            },
            consumeStandardError: async (chunk, token) =>
            {
                Assert.InRange(chunk.Length, 1, 4096);
                Assert.Equal(0, Interlocked.Exchange(ref activeCallbacks, 1));
                try
                {
                    if (Interlocked.Increment(ref chunkCount) == 1)
                    {
                        entered.TrySetResult();
                        await release.Task.WaitAsync(token);
                    }
                    received.Append(chunk.Span);
                }
                finally
                {
                    Volatile.Write(ref activeCallbacks, 0);
                }
            },
            completeStandardError: token =>
            {
                token.ThrowIfCancellationRequested();
                Assert.Equal(0, Volatile.Read(ref activeCallbacks));
                Assert.Equal(expected, received.ToString());
                Interlocked.Increment(ref eofCount);
                return ValueTask.CompletedTask;
            }, inputOwner: lease, cancellationToken: cancellation.Token);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(25), TestContext.Current.CancellationToken);
            Assert.False(conversion.IsCompleted);
            Assert.Equal(1, Volatile.Read(ref chunkCount));
            Assert.Equal(0, eofCount);
            Assert.Equal(0, lease.Attempts);
            release.TrySetResult();

            var result = await conversion;

            Assert.Equal(0, result.ExitCode);
            Assert.True(result.StandardOutput.IsEmpty);
            Assert.Empty(result.StandardOutputText);
            Assert.Equal(expected, received.ToString());
            Assert.True(chunkCount > 1);
            Assert.Equal(1, eofCount);
            Assert.Contains("stderr truncated", result.StandardError, StringComparison.Ordinal);
            Assert.EndsWith("|bytes=8388608|final", result.StandardError, StringComparison.Ordinal);
            Assert.Equal(1, lease.Attempts);
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            release.TrySetResult();
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>Completed stdin does not start completion grace while a quiet conversion still owns its live stderr.</summary>
    [Fact]
    public async Task InputEofDoesNotCreateAQuietConversionDeadline()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var command = Conversion(fixture.Command(
            "[Console]::OpenStandardInput().CopyTo([IO.Stream]::Null); " +
            "[Console]::Error.Write('input-ended'); [Console]::Error.Flush(); " +
            "[Threading.Thread]::Sleep(600); [Console]::Error.Write('quiet-ended');",
            "cat >/dev/null; printf input-ended >&2; sleep 0.6; printf quiet-ended >&2"), withInput: true);

        var result = await MediaProcessRunner.RunOwnedConversionAsync(command,
            produceStandardInput: (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }, inputOwner: lease, completionGrace: TimeSpan.FromMilliseconds(200),
            cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("input-endedquiet-ended", result.StandardError);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Nonzero conversion retains its exit code and final unterminated stderr before the single EOF callback and release.</summary>
    [Fact]
    public async Task NonzeroExitRetainsFinalProgressAndCompletesEofBeforeRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        const string expected = "phase=1\npartial-final";
        var received = new StringBuilder();
        var eofCount = 0;
        var lease = new MediaProcessOwnedRunnerTestLease(() => Assert.Equal(1, eofCount));
        var command = Conversion(fixture.Command(
            "[Console]::Error.Write(\"phase=1`npartial-final\"); exit 17;",
            "printf 'phase=1\\npartial-final' >&2; exit 17"));

        var result = await MediaProcessRunner.RunOwnedConversionAsync(command,
            consumeStandardError: (chunk, token) =>
            {
                token.ThrowIfCancellationRequested();
                received.Append(chunk.Span);
                return ValueTask.CompletedTask;
            }, completeStandardError: token =>
            {
                token.ThrowIfCancellationRequested();
                Assert.Equal(expected, received.ToString());
                Interlocked.Increment(ref eofCount);
                return ValueTask.CompletedTask;
            }, inputOwner: lease, cancellationToken: cancellation.Token);

        Assert.Equal(17, result.ExitCode);
        Assert.Equal(expected, received.ToString());
        Assert.Equal(expected, result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
        Assert.Equal(1, eofCount);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>A progress failure ends both live fixture processes and keeps failed input cleanup behind the original callback error.</summary>
    [Fact]
    public async Task CallbackFailureRetainsOriginalCauseAndFailedInputOwnerForRetry()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new InvalidDataException("The progress record is invalid.");
        var cleanup = new IOException("The progress input is still held.");
        var rejectRelease = true;
        var eofCount = 0;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            fixture.AssertExited();
            if (rejectRelease)
            {
                throw cleanup;
            }
        });
        var conversion = MediaProcessRunner.RunOwnedConversionAsync(ProgressTree(fixture),
            consumeStandardError: async (_, token) =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                throw expected;
            }, completeStandardError: _ =>
            {
                Interlocked.Increment(ref eofCount);
                return ValueTask.CompletedTask;
            }, inputOwner: lease, cancellationToken: cancellation.Token);
        StreamingMediaProcess? retirement = null;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(25), TestContext.Current.CancellationToken);
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            release.TrySetResult();

            var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));

            Assert.Same(expected, failure);
            Assert.Same(cleanup, failure.Data["StreamingMediaProcess.CleanupFailure"]);
            retirement = Assert.IsType<StreamingMediaProcess>(failure.Data[StreamingMediaProcess.RetirementDataKey]);
            fixture.AssertExited();
            Assert.Equal(0, eofCount);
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
            release.TrySetResult();
            await cancellation.CancelAsync();
            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>A failing actual-EOF callback remains the exact primary failure after the final chunk and input retirement.</summary>
    [Fact]
    public async Task EofCallbackFailurePreservesTheOriginalException()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var expected = new FormatException("The final progress record is incomplete.");
        var received = new StringBuilder();
        var eofCount = 0;
        var lease = new MediaProcessOwnedRunnerTestLease(() => Assert.Equal(1, eofCount));
        var command = Conversion(fixture.Command("[Console]::Error.Write('last');", "printf last >&2"));

        var failure = await Assert.ThrowsAsync<FormatException>(() =>
            MediaProcessRunner.RunOwnedConversionAsync(command,
                consumeStandardError: (chunk, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    received.Append(chunk.Span);
                    return ValueTask.CompletedTask;
                }, completeStandardError: token =>
                {
                    token.ThrowIfCancellationRequested();
                    Assert.Equal("last", received.ToString());
                    Interlocked.Increment(ref eofCount);
                    return ValueTask.FromException(expected);
                }, inputOwner: lease, cancellationToken: cancellation.Token));

        Assert.Same(expected, failure);
        Assert.Equal(1, eofCount);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>Cancellation drains blocked progress and input callbacks before releasing the exited tree and preserves the caller token.</summary>
    [Fact]
    public async Task CancellationDrainsBorrowedCallbacksBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var progressEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var producerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var progressRetired = false;
        var producerRetired = false;
        var eofCount = 0;
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(progressRetired);
            Assert.True(producerRetired);
            fixture.AssertExited();
        });
        var command = ProgressTree(fixture);
        command.RedirectStandardInput = true;
        var conversion = MediaProcessRunner.RunOwnedConversionAsync(command,
            produceStandardInput: async (_, token) =>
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
            }, consumeStandardError: async (_, token) =>
            {
                progressEntered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    progressRetired = true;
                }
            }, completeStandardError: _ =>
            {
                Interlocked.Increment(ref eofCount);
                return ValueTask.CompletedTask;
            }, inputOwner: lease, cancellationToken: cancellation.Token);
        try
        {
            await progressEntered.Task.WaitAsync(TimeSpan.FromSeconds(25), TestContext.Current.CancellationToken);
            await producerEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            await fixture.WaitReadyAsync();
            fixture.AssertAlive();
            await cancellation.CancelAsync();

            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));

            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.True(progressRetired);
            Assert.True(producerRetired);
            Assert.Equal(0, eofCount);
            fixture.AssertExited();
            Assert.Equal(1, lease.CompletedReleases);
        }
        finally
        {
            await cancellation.CancelAsync();
            await ObserveCleanupAsync(conversion);
        }
    }

    /// <summary>Adapts an existing fixture command to stderr-only conversion with an optional paired stdin producer.</summary>
    /// <param name="command">The caller-owned trusted fixture invocation.</param>
    /// <param name="withInput">Whether a producer will borrow redirected stdin.</param>
    /// <returns>The same command with explicit owning-conversion redirection.</returns>
    private static ProcessStartInfo Conversion(ProcessStartInfo command, bool withInput = false)
    {
        command.RedirectStandardOutput = false;
        command.RedirectStandardInput = withInput;
        return command;
    }

    /// <summary>Prepends one trusted progress record to the existing exact-PID tree fixture without replacing its lifetime protocol.</summary>
    /// <param name="fixture">The existing owner of both test process handles and readiness signals.</param>
    /// <returns>The same bounded fixture invocation with progress before its original tree setup and wait.</returns>
    private static ProcessStartInfo ProgressTree(MediaProcessFixture fixture)
    {
        var command = Conversion(fixture.Tree());
        var index = command.ArgumentList.Count - 1;
        if (OperatingSystem.IsWindows())
        {
            var original = Encoding.Unicode.GetString(Convert.FromBase64String(command.ArgumentList[index]));
            command.ArgumentList[index] = Convert.ToBase64String(Encoding.Unicode.GetBytes(
                "[Console]::Error.Write('progress'); [Console]::Error.Flush(); " + original));
        }
        else
        {
            command.ArgumentList[index] = "printf progress >&2; " + command.ArgumentList[index];
        }
        return command;
    }

    /// <summary>Observes a canceled test's published conversion and explicitly retries any still-retained process input.</summary>
    /// <param name="conversion">The same already-observed conversion task, never another process launch.</param>
    /// <returns>Completion after bounded observation and any reachable resource-retirement retry.</returns>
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

    /// <summary>Bounds actual-process tests independently of the conversion profile's quiet-execution policy.</summary>
    /// <returns>A caller-owned watchdog linked to test-runner cancellation.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
