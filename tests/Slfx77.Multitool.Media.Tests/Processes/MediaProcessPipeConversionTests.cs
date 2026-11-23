using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks real conversion pipes and ordered input retirement without locating an external codec.</summary>
public sealed class MediaProcessPipeConversionTests
{
    /// <summary>The exact stdin bytes include NUL, high bytes and newline characters.</summary>
    private static readonly byte[] _inputBytes = [0, 255, 128, 13, 10, 65];

    /// <summary>The child receives every original byte and observes EOF before the runner returns and retires input.</summary>
    [Fact]
    public async Task ProducerBytesAndStdinEofReachChildBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var producerCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new MediaProcessOwnedRunnerTestLease(() => Assert.True(producerCompleted.Task.IsCompleted));
        var command = PipeInput(fixture.Command(
            "$inputPipe = [Console]::OpenStandardInput(); $received = New-Object IO.MemoryStream; " +
            "$inputPipe.CopyTo($received); [Console]::Out.Write(([BitConverter]::ToString($received.ToArray())).Replace('-', '').ToLowerInvariant()); " +
            "[Console]::Error.Write('stdin-eof'); $received.Dispose();",
            "od -An -tx1 -v | tr -d ' \\n'; printf stdin-eof >&2"));

        var result = await MediaProcessRunner.RunOwnedWithInputAsync(command, async (input, token) =>
        {
            try
            {
                await input.WriteAsync(_inputBytes.AsMemory(0, 2), token);
                await input.WriteAsync(_inputBytes.AsMemory(2), token);
            }
            finally
            {
                producerCompleted.TrySetResult();
            }
        }, lease, cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("00ff800d0a41", result.StandardOutputText);
        Assert.Equal("stdin-eof", result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
        Assert.Equal(1, lease.Attempts);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>
    ///     A nonzero conversion returns both independent diagnostic streams without treating stdout as captured media
    ///     bytes.
    /// </summary>
    [Fact]
    public async Task NonzeroExitRetainsBothDiagnosticsAndOriginalStatus()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var command = PipeInput(fixture.Command(
            "$received = [Console]::In.ReadToEnd(); [Console]::Out.Write('out:' + $received); " +
            "[Console]::Error.Write('err:' + $received); exit 17;",
            "received=$(cat); printf 'out:%s' \"$received\"; printf 'err:%s' \"$received\" >&2; exit 17"));

        var result = await MediaProcessRunner.RunOwnedWithInputAsync(command,
            static (input, token) => input.WriteAsync("input"u8.ToArray().AsMemory(), token).AsTask(),
            lease, cancellationToken: cancellation.Token);

        Assert.Equal(17, result.ExitCode);
        Assert.Equal("out:input", result.StandardOutputText);
        Assert.Equal("err:input", result.StandardError);
        Assert.True(result.StandardOutput.IsEmpty);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>
    ///     Both diagnostic drains continue beyond their one-MiB retained budgets while preserving independent heads and
    ///     tails.
    /// </summary>
    [Fact]
    public async Task LargeDiagnosticsRemainBoundedAndDrainBothPipes()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var command = PipeInput(fixture.Command(
            "$null = [Console]::In.ReadToEnd(); [Console]::Out.Write('out-head|'); [Console]::Error.Write('err-head|'); " +
            "$block = 'x' * 65536; for ($index = 0; $index -lt 32; $index++) " +
            "{ [Console]::Out.Write($block); [Console]::Error.Write($block) }; " +
            "[Console]::Out.Write('|out-tail'); [Console]::Error.Write('|err-tail');",
            "cat >/dev/null; printf 'out-head|'; printf 'err-head|' >&2; index=0; " +
            "while [ \"$index\" -lt 32 ]; do head -c 65536 /dev/zero | tr '\\000' x; " +
            "head -c 65536 /dev/zero | tr '\\000' x >&2; index=$((index + 1)); done; " +
            "printf '|out-tail'; printf '|err-tail' >&2"));

        var result = await MediaProcessRunner.RunOwnedWithInputAsync(command, static (_, _) => Task.CompletedTask,
            cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("out-head|", result.StandardOutputText, StringComparison.Ordinal);
        Assert.EndsWith("|out-tail", result.StandardOutputText, StringComparison.Ordinal);
        Assert.Contains("[stdout truncated;", result.StandardOutputText, StringComparison.Ordinal);
        Assert.StartsWith("err-head|", result.StandardError, StringComparison.Ordinal);
        Assert.EndsWith("|err-tail", result.StandardError, StringComparison.Ordinal);
        Assert.Contains("[stderr truncated;", result.StandardError, StringComparison.Ordinal);
        Assert.InRange(result.StandardOutputText.Length, MediaProcessRunner.MaximumRetainedErrorCharacters,
            MediaProcessRunner.MaximumRetainedErrorCharacters + 128);
        Assert.InRange(result.StandardError.Length, MediaProcessRunner.MaximumRetainedErrorCharacters,
            MediaProcessRunner.MaximumRetainedErrorCharacters + 128);
        Assert.True(result.StandardOutput.IsEmpty);
    }

    /// <summary>A producer's exact source failure aborts the live fixture and drains the producer before releasing input.</summary>
    [Fact]
    public async Task ProducerFailurePreservesIdentityAndDrainsBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new IOException("Original encoded input read failed.");
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(retired.Task.IsCompleted);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedWithInputAsync(PipeInput(fixture.Tree()), async (_, token) =>
        {
            try
            {
                await release.Task.WaitAsync(token);
                throw expected;
            }
            finally
            {
                retired.TrySetResult();
            }
        }, lease, cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            release.TrySetResult();
            var failure = await Assert.ThrowsAsync<IOException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));

            Assert.Same(expected, failure);
            Assert.Equal(1, lease.CompletedReleases);
            fixture.AssertExitedWithoutWaiting();
        }
        finally
        {
            release.TrySetResult();
            await CancelAndRetireAsync(conversion, cancellation);
        }
    }

    /// <summary>
    ///     Caller cancellation preserves its original token and completes producer and child retirement before input
    ///     release.
    /// </summary>
    [Fact]
    public async Task CallerCancellationDrainsProducerBeforeInputRelease()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(retired.Task.IsCompleted);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedWithInputAsync(PipeInput(fixture.Tree()), async (_, token) =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            finally
            {
                retired.TrySetResult();
            }
        }, lease, cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));

            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(1, lease.CompletedReleases);
            fixture.AssertExitedWithoutWaiting();
        }
        finally
        {
            await CancelAndRetireAsync(conversion, cancellation);
        }
    }

    /// <summary>Finishing stdin does not start completion grace while a quiet conversion still owns both output pipes.</summary>
    [Fact]
    public async Task QuietWorkAfterStdinEofHasNoWholeRunDeadline()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new MediaProcessOwnedRunnerTestLease();
        var command = PipeInput(fixture.Command(
            "$null = [Console]::In.ReadToEnd(); [Threading.Thread]::Sleep(600); " +
            "[Console]::Out.Write('done'); [Console]::Error.Write('complete');",
            "cat >/dev/null; sleep 0.6; printf done; printf complete >&2"));

        var result = await MediaProcessRunner.RunOwnedWithInputAsync(command, static (_, _) => Task.CompletedTask,
            lease, TimeSpan.FromMilliseconds(200), cancellationToken: cancellation.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("done", result.StandardOutputText);
        Assert.Equal("complete", result.StandardError);
        Assert.Equal(1, lease.CompletedReleases);
    }

    /// <summary>
    ///     A producer that ignores cancellation leaves input retained until the same process owner can finish an explicit
    ///     retry.
    /// </summary>
    [Fact]
    public async Task UnfinishedProducerRetainsInputAndAllowsExplicitRetry()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new MediaProcessOwnedRunnerTestLease(() =>
        {
            Assert.True(retired.Task.IsCompleted);
            fixture.AssertExitedWithoutWaiting();
        });
        var conversion = MediaProcessRunner.RunOwnedWithInputAsync(PipeInput(fixture.Tree()), async (_, _) =>
        {
            try
            {
                await release.Task;
            }
            finally
            {
                retired.TrySetResult();
            }
        }, lease, cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                conversion.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));
            var retirement =
                Assert.IsType<StreamingMediaProcess>(failure.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.NotNull(failure.Data["StreamingMediaProcess.CleanupFailure"]);
            Assert.Equal(0, lease.Attempts);
            Assert.False(retired.Task.IsCompleted);
            fixture.AssertExitedWithoutWaiting();

            release.TrySetResult();
            await retired.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await retirement.DisposeAsync();
            Assert.Equal(1, lease.CompletedReleases);
            await retirement.DisposeAsync();
            Assert.Equal(1, lease.Attempts);
        }
        finally
        {
            release.TrySetResult();
            await CancelAndRetireAsync(conversion, cancellation);
        }
    }

    /// <summary>Enables stdin on the existing fixture's hidden stdout/stderr configuration.</summary>
    /// <param name="command">The caller-owned fixture launch whose literal arguments remain unchanged.</param>
    /// <returns>The same configuration with all three standard pipes redirected.</returns>
    private static ProcessStartInfo PipeInput(ProcessStartInfo command)
    {
        command.RedirectStandardInput = true;
        return command;
    }

    /// <summary>Bounds fixture execution independently of the runner's EOF-triggered completion grace.</summary>
    /// <returns>A caller-owned lifetime cancellation source linked to the test runner.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }

    /// <summary>Drains the exact conversion and retries any retained owner after releasing this test's controlled producer.</summary>
    /// <param name="conversion">The admitted fixture task, including its original failure and retained owner.</param>
    /// <param name="cancellation">The existing lifetime owner canceled before cleanup observation.</param>
    /// <returns>Completion after the task and any marked retirement finish, without replaying an ordinary conversion failure.</returns>
    private static async Task CancelAndRetireAsync(Task<MediaProcessResult> conversion,
        CancellationTokenSource cancellation)
    {
        await cancellation.CancelAsync();
        try
        {
            await conversion.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken.None);
        }
        catch (Exception failure) when (conversion.IsCompleted)
        {
            if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable retirement)
            {
                await retirement.DisposeAsync();
            }
        }
    }
}
