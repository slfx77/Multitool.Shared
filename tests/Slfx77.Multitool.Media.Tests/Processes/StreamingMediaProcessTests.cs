using System.ComponentModel;
using System.Text;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Exercises actual streaming pipes, demand-driven deadlines, decoder failures and retained-input cleanup.</summary>
public sealed class StreamingMediaProcessTests
{
    /// <summary>Borrowed pipe disposal does not terminate its owner, and binary bytes stay exact without capture.</summary>
    [Fact]
    public async Task BorrowedOutputPreservesBinaryBytesAndValidatesEof()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "$bytes = [byte[]](0, 255, 128, 13, 10, 65); $out = [Console]::OpenStandardOutput(); $out.Write($bytes, 0, $bytes.Length); $out.Flush(); [Console]::Error.Write('diagnostic');",
                "printf '\\000\\377\\200\\015\\012A'; printf diagnostic >&2"), inputOwner: lease,
            cancellationToken: cancellation.Token);
        await owner.StandardOutput.DisposeAsync();
        Assert.False(owner.StandardOutput.CanSeek);
        Assert.Throws<NotSupportedException>(() => owner.StandardOutput.Read(new byte[1], 0, 1));
        var bytes = new byte[6];
        await owner.StandardOutput.ReadExactlyAsync(bytes, cancellation.Token);
        Assert.Equal(new byte[] { 0, 255, 128, 13, 10, 65 }, bytes);
        Assert.Equal(0, await owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token));
        var result = await owner.CompleteAsync(cancellation.Token);
        Assert.Equal(0, result.ExitCode);
        Assert.True(result.StandardOutput.IsEmpty);
        Assert.Equal("diagnostic", result.StandardError);
        Assert.Equal(0, lease.Disposals);
        await Task.WhenAll(owner.DisposeAsync().AsTask(), owner.DisposeAsync().AsTask());
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>Output from a failing decoder is never accepted as successful EOF, and diagnostics preserve the failure code.</summary>
    [Fact]
    public async Task NonzeroExitFailsAtEofAndReleasesInputOnce()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
            "$out = [Console]::OpenStandardOutput(); $out.WriteByte(65); $out.Flush(); [Console]::Error.Write('bad packet'); exit 17;",
            "printf A; printf 'bad packet' >&2; exit 17"), inputOwner: lease, cancellationToken: cancellation.Token);
        Assert.Equal(1, await owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token));
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        Assert.Contains("17", failure.Message, StringComparison.Ordinal);
        Assert.Contains("bad packet", failure.Message, StringComparison.Ordinal);
        Assert.Equal(1, lease.Disposals);
        await owner.DisposeAsync();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A failed input release can be retried after the process and pipes have already retired.</summary>
    [Fact]
    public async Task FailedInputReleaseRetriesWithoutReusingTheDisposedProcess()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var attempts = 0;
        var lease = new StreamingMediaProcessTestLease(() =>
        {
            if (Interlocked.Increment(ref attempts) == 1)
            {
                throw new IOException("input release failed");
            }
        });
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command("exit 0;", "exit 0"),
            inputOwner: lease, cancellationToken: cancellation.Token);
        Assert.Equal(0, await DrainAsync(owner.StandardOutput, cancellation.Token));
        await Assert.ThrowsAsync<IOException>(() => owner.DisposeAsync().AsTask());
        Assert.Equal(0, lease.Disposals);
        await owner.DisposeAsync();
        Assert.Equal(2, attempts);
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A producer cannot write sixteen MiB ahead while consumption is paused, and no pause timer kills it.</summary>
    [Fact]
    public async Task OperatingSystemBackpressureDoesNotBecomeAnIdleTimeout()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var producerReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var readTimeout = TimeSpan.FromSeconds(3);
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "$bytes = [byte[]]::new(65536); $out = [Console]::OpenStandardOutput(); [Console]::Error.Write('!'); [Console]::Error.Flush(); for ($i = 0; $i -lt 256; $i++) { $out.Write($bytes, 0, $bytes.Length); $out.Flush() }; [Console]::Error.Write('finished');",
                "printf '!' >&2; head -c 16777216 /dev/zero; printf finished >&2"),
            new StreamingMediaProcessOptions(readTimeout: readTimeout),
            cancellationToken: cancellation.Token,
            consumeStandardError: (chunk, _) =>
            {
                if (chunk.Span.Contains('!'))
                {
                    producerReady.TrySetResult();
                }

                return ValueTask.CompletedTask;
            });
        await producerReady.Task.WaitAsync(cancellation.Token);
        await Task.Delay(readTimeout + TimeSpan.FromMilliseconds(250), cancellation.Token);
        Assert.DoesNotContain("finished", owner.StandardError, StringComparison.Ordinal);
        Assert.Equal(16 * 1024 * 1024, await DrainAsync(owner.StandardOutput, cancellation.Token));
        Assert.Contains("finished", (await owner.CompleteAsync(cancellation.Token)).StandardError,
            StringComparison.Ordinal);
    }

    /// <summary>Large alternating stdout/stderr writes cannot deadlock and diagnostic retention stays bounded.</summary>
    [Fact]
    public async Task LargeDiagnosticsDrainAlongsideIncrementalStdout()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "$bytes = New-Object byte[] 65536; $out = [Console]::OpenStandardOutput(); for ($i = 0; $i -lt 8; $i++) { [Console]::Error.Write('x' * 262144); [Console]::Error.Flush(); $out.Write($bytes, 0, $bytes.Length); $out.Flush() }; [Console]::Error.Write('tail');",
                "for i in 1 2 3 4 5 6 7 8; do head -c 262144 /dev/zero | tr '\\000' x >&2; head -c 65536 /dev/zero; done; printf tail >&2"),
            cancellationToken: cancellation.Token);
        Assert.Equal(8 * 65536, await DrainAsync(owner.StandardOutput, cancellation.Token));
        var result = await owner.CompleteAsync(cancellation.Token);
        Assert.Contains("stderr truncated", result.StandardError, StringComparison.Ordinal);
        Assert.EndsWith("tail", result.StandardError, StringComparison.Ordinal);
        Assert.InRange(result.StandardError.Length, 1024 * 1024, 1024 * 1024 + 100);
    }

    /// <summary>Lifetime cancellation while paused reaps both live processes before releasing the input.</summary>
    [Fact]
    public async Task LifetimeCancellationReapsPausedTreeBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease(fixture.AssertRootSignaledWithoutWaiting);
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(),
            new StreamingMediaProcessOptions(TimeSpan.FromMilliseconds(100)), lease,
            cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        await Task.Delay(300, cancellation.Token);
        fixture.AssertAlive();
        await cancellation.CancelAsync();
        await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        fixture.AssertExited();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>
    ///     Canceling a pending read retains that read token and drains the process before returning its destination
    ///     buffer.
    /// </summary>
    [Fact]
    public async Task ReadCancellationRetainsOriginalTokenAndDrainsOwnedTree()
    {
        using var fixture = new MediaProcessFixture();
        using var lifetime = Watchdog();
        using var readCancellation = new CancellationTokenSource();
        var lease = new StreamingMediaProcessTestLease(fixture.AssertRootSignaledWithoutWaiting);
        await using var owner =
            await StreamingMediaProcess.StartAsync(fixture.Tree(), inputOwner: lease,
                cancellationToken: lifetime.Token);
        await fixture.WaitReadyAsync();
        var read = owner.StandardOutput.ReadAsync(new byte[4096], readCancellation.Token).AsTask();
        await readCancellation.CancelAsync();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            read.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
        Assert.Equal(readCancellation.Token, failure.CancellationToken);
        fixture.AssertExited();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>Only an outstanding read uses its configured timeout, and a stalled decoder is reaped on expiry.</summary>
    [Fact]
    public async Task ActiveReadTimeoutAbortsTheDecoder()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(),
            new StreamingMediaProcessOptions(readTimeout: TimeSpan.FromMilliseconds(100)),
            cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        await Assert.ThrowsAsync<TimeoutException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        fixture.AssertExited();
    }

    /// <summary>Actual stdout EOF starts bounded completion even when the owned parent and child remain alive.</summary>
    [Fact]
    public async Task EofCompletionTimeoutReapsTheOwnedTree()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(true),
            new StreamingMediaProcessOptions(TimeSpan.FromMilliseconds(300)), cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        fixture.Release();
        await Assert.ThrowsAsync<TimeoutException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        fixture.AssertExited();
    }

    /// <summary>Concurrent reads are rejected without disturbing the existing caller's buffer or process.</summary>
    [Fact]
    public async Task OverlappingReadAndPrematureCompletionDoNotStealOutput()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        await using var owner =
            await StreamingMediaProcess.StartAsync(fixture.Tree(), cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        var first = owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() => owner.CompleteAsync(cancellation.Token));
        fixture.AssertAlive();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        fixture.AssertExited();
    }

    /// <summary>Stderr chunks are bounded and exact, and the EOF callback runs once before successful process completion.</summary>
    [Fact]
    public async Task IncrementalDiagnosticConsumerReceivesBoundedChunksAndEof()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var received = new StringBuilder();
        var eof = 0;
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "[Console]::Error.Write('x' * 10000); [Console]::Error.Write('end');",
                "head -c 10000 /dev/zero | tr '\\000' x >&2; printf end >&2"),
            consumeStandardError: (chunk, token) =>
            {
                token.ThrowIfCancellationRequested();
                Assert.InRange(chunk.Length, 1, 4096);
                received.Append(chunk.Span);
                return ValueTask.CompletedTask;
            }, completeStandardError: token =>
            {
                token.ThrowIfCancellationRequested();
                Interlocked.Increment(ref eof);
                return ValueTask.CompletedTask;
            }, cancellationToken: cancellation.Token);
        Assert.Equal(0, await DrainAsync(owner.StandardOutput, cancellation.Token));
        Assert.Equal(new string('x', 10000) + "end", received.ToString());
        Assert.Equal(1, eof);
        Assert.Equal(received.ToString(), (await owner.CompleteAsync(cancellation.Token)).StandardError);
    }

    /// <summary>Disposal cancels an incremental consumer blocked on metadata backpressure before releasing input.</summary>
    [Fact]
    public async Task DisposeUnblocksBackpressuredDiagnosticConsumer()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new StreamingMediaProcessTestLease(() => Assert.True(retired.Task.IsCompleted));
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "[Console]::Error.Write('metadata'); [Console]::Error.Flush(); [Threading.Thread]::Sleep(60000);",
                "printf metadata >&2; sleep 60"), inputOwner: lease,
            consumeStandardError: async (_, token) =>
            {
                entered.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                finally
                {
                    retired.TrySetResult();
                }
            }, cancellationToken: cancellation.Token);
        await entered.Task.WaitAsync(cancellation.Token);
        await fixture.WaitReadyAsync(1);
        await owner.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        Assert.True(retired.Task.IsCompleted);
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A parser fault while stdout is paused still aborts the decoder and remains the original public failure.</summary>
    [Fact]
    public async Task ParserFailureAbortsPausedDecoderAndPreservesFailure()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new InvalidDataException("Invalid frame timestamp.");
        var lease = new StreamingMediaProcessTestLease();
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Command(
                "[Console]::Error.Write('metadata'); [Console]::Error.Flush(); [Threading.Thread]::Sleep(60000);",
                "printf metadata >&2; sleep 60"), inputOwner: lease,
            consumeStandardError: async (_, token) =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                throw expected;
            }, cancellationToken: cancellation.Token);
        await entered.Task.WaitAsync(cancellation.Token);
        await fixture.WaitReadyAsync(1);
        release.TrySetResult();
        await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask());
        Assert.Same(expected, failure);
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>Startup cancellation and invalid redirection do not transfer input; a failed executable launch does.</summary>
    [Fact]
    public async Task LaunchFailureAndPreLaunchAdmissionPreserveOwnershipBoundary()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var lease = new StreamingMediaProcessTestLease();
        var cancellationFailure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            StreamingMediaProcess.StartAsync(null!, inputOwner: lease, cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, cancellationFailure.CancellationToken);
        Assert.Equal(0, lease.Disposals);
        var invalid = fixture.Command("exit 0;", "exit 0");
        invalid.RedirectStandardOutput = false;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            StreamingMediaProcess.StartAsync(invalid, inputOwner: lease,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, lease.Disposals);
        var missing = fixture.Command("exit 0;", "exit 0");
        missing.FileName = Path.Combine(Path.GetTempPath(), "missing-media-decoder-" + Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<Win32Exception>(() =>
            StreamingMediaProcess.StartAsync(missing, inputOwner: lease, cancellationToken: cancellation.Token));
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>Counts bytes through fixed caller storage without capturing the stream.</summary>
    /// <param name="output">The borrowed process output.</param>
    /// <param name="token">The test watchdog.</param>
    /// <returns>The total streamed byte count after verified EOF.</returns>
    private static async Task<long> DrainAsync(Stream output, CancellationToken token)
    {
        var buffer = new byte[8192];
        long total = 0;
        int count;
        while ((count = await output.ReadAsync(buffer, token)) != 0)
        {
            total += count;
        }

        return total;
    }

    /// <summary>Creates a watchdog that is independent of the streaming process's explicit deadlines.</summary>
    /// <returns>A caller-owned linked cancellation source.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
