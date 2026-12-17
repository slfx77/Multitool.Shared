using System.Diagnostics;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks binary process input, demand-driven backpressure and producer-owned input retirement.</summary>
public sealed class StreamingMediaProcessInputTests
{
    /// <summary>Binary input reaches stdout unchanged, and producer completion closes stdin for the child.</summary>
    [Fact]
    public async Task BinaryRoundTripSignalsInputEofAndRetainsOwnerUntilDisposal()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var expected = new byte[65539];
        for (var index = 0; index < expected.Length; index++)
        {
            expected[index] = (byte)(index * 37);
        }

        var lease = new StreamingMediaProcessTestLease();
        var calls = 0;
        await using var owner = await StreamingMediaProcess.StartAsync(Echo(fixture), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: async (input, token) =>
            {
                Interlocked.Increment(ref calls);
                await input.WriteAsync(expected.AsMemory(0, 19), token);
                await input.WriteAsync(expected.AsMemory(19), token);
            });
        var actual = new byte[expected.Length];
        await owner.StandardOutput.ReadExactlyAsync(actual, cancellation.Token);
        Assert.Equal(expected, actual);
        Assert.Equal(0, await owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token));
        await owner.StandardInputCompletion.WaitAsync(cancellation.Token);
        Assert.Equal(0, (await owner.CompleteAsync(cancellation.Token)).ExitCode);
        Assert.Equal(1, calls);
        Assert.Equal(0, lease.Disposals);
        await owner.DisposeAsync();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A paused consumer backpressures the producer through the child without starting an idle deadline.</summary>
    [Fact]
    public async Task PausedOutputBackpressuresInputWithoutAnIdleTimeout()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var writes = 0;
        await using var owner = await StreamingMediaProcess.StartAsync(Echo(fixture),
            options: new StreamingMediaProcessOptions(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(2)),
            cancellationToken: cancellation.Token, produceStandardInput: async (input, token) =>
            {
                var block = new byte[65536];
                for (var index = 0; index < 256; index++)
                {
                    await input.WriteAsync(block, token);
                    Interlocked.Increment(ref writes);
                }
            });
        await fixture.WaitReadyAsync(1);
        await Task.Delay(750, cancellation.Token);
        Assert.InRange(Volatile.Read(ref writes), 0, 255);
        Assert.False(owner.StandardInputCompletion.IsCompleted);
        Assert.Equal(16L * 1024 * 1024, await DrainAsync(owner.StandardOutput, cancellation.Token));
        await owner.StandardInputCompletion.WaitAsync(cancellation.Token);
        Assert.Equal(256, Volatile.Read(ref writes));
        Assert.Equal(0, (await owner.CompleteAsync(cancellation.Token)).ExitCode);
    }

    /// <summary>Both explicit disposal and lifetime cancellation drain the producer before releasing its input.</summary>
    /// <param name="cancelLifetime">Whether the original caller token initiates retirement.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetirementCancelsProducerBeforeReleasingInput(bool cancelLifetime)
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new StreamingMediaProcessTestLease(() =>
        {
            Assert.True(retired.Task.IsCompleted);
            fixture.AssertExited();
        });
        await using var owner = await StreamingMediaProcess.StartAsync(Input(fixture.Tree()), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: async (_, token) =>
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
            });
        await entered.Task.WaitAsync(cancellation.Token);
        await fixture.WaitReadyAsync();
        if (cancelLifetime)
        {
            await cancellation.CancelAsync();
            await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                owner.StandardOutput.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask());
            Assert.Equal(cancellation.Token, failure.CancellationToken);
        }
        else
        {
            var firstRelease = owner.DisposeAsync();
            var secondRelease = owner.DisposeAsync();
            var first = firstRelease.AsTask();
            var second = secondRelease.AsTask();
            Assert.Same(first, second);
            await first.WaitAsync(TimeSpan.FromSeconds(8), cancellation.Token);
        }

        Assert.True(retired.Task.IsCompleted);
        Assert.True(owner.StandardInputCompletion.IsCompleted);
        Assert.Equal(1, lease.Disposals);
        fixture.AssertExited();
    }

    /// <summary>A producer failure aborts a paused child and preserves the original exception at both observation points.</summary>
    [Fact]
    public async Task ProducerFailureAbortsPausedChildWithoutReplacingTheException()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new IOException("Synthetic source read failure.");
        var lease = new StreamingMediaProcessTestLease(fixture.AssertExited);
        await using var owner = await StreamingMediaProcess.StartAsync(Input(fixture.Tree()), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: async (_, token) =>
            {
                await release.Task.WaitAsync(token);
                throw expected;
            });
        await fixture.WaitReadyAsync();
        release.TrySetResult();
        var producerFailure = await Assert.ThrowsAsync<IOException>(() => owner.StandardInputCompletion);
        Assert.Same(expected, producerFailure);
        await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), cancellation.Token);
        var readFailure = await Assert.ThrowsAsync<IOException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        Assert.Same(expected, readFailure);
        Assert.Equal(1, lease.Disposals);
        fixture.AssertExited();
    }

    /// <summary>A producer that ignores cancellation retains its input until a later retry can actually drain it.</summary>
    [Fact]
    public async Task UnfinishedProducerRetainsInputAndAllowsRetirementRetry()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new StreamingMediaProcessTestLease(() =>
        {
            Assert.True(retired.Task.IsCompleted);
            fixture.AssertExited();
        });
        var owner = await StreamingMediaProcess.StartAsync(Input(fixture.Tree()), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: async (_, _) =>
            {
                entered.TrySetResult();
                await release.Task;
                retired.TrySetResult();
            });
        try
        {
            await entered.Task.WaitAsync(cancellation.Token);
            await fixture.WaitReadyAsync();
            var failure = await Assert.ThrowsAsync<IOException>(async () => await owner.DisposeAsync());
            Assert.IsType<TimeoutException>(failure.InnerException);
            Assert.Equal(0, lease.Disposals);
            Assert.False(retired.Task.IsCompleted);
            fixture.AssertExited();
            release.TrySetResult();
            await owner.StandardInputCompletion.WaitAsync(cancellation.Token);
            await owner.DisposeAsync();
            Assert.Equal(1, lease.Disposals);
            await owner.DisposeAsync();
            Assert.Equal(1, lease.Disposals);
        }
        finally
        {
            release.TrySetResult();
            await owner.DisposeAsync();
        }
    }

    /// <summary>Input EOF starts a completion grace only when a consumer asks a stalled child for output.</summary>
    [Fact]
    public async Task InputEofBoundsAnActiveReadButDoesNotEndPausedPlayback()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease(fixture.AssertExited);
        await using var owner = await StreamingMediaProcess.StartAsync(Input(fixture.Tree()),
            options: new StreamingMediaProcessOptions(TimeSpan.FromMilliseconds(200)), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            });
        await fixture.WaitReadyAsync();
        await owner.StandardInputCompletion.WaitAsync(cancellation.Token);
        await Task.Delay(500, cancellation.Token);
        fixture.AssertAlive();
        Assert.Equal(0, lease.Disposals);
        await Assert.ThrowsAsync<TimeoutException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        Assert.Equal(1, lease.Disposals);
        fixture.AssertExited();
    }

    /// <summary>Redirected stdin and its producer must agree before process launch or input ownership transfer.</summary>
    /// <param name="redirectInput">Whether stdin is redirected without a producer, rather than the inverse mismatch.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InputConfigurationMismatchDoesNotTransferOwnership(bool redirectInput)
    {
        using var fixture = new MediaProcessFixture();
        var command = fixture.Command("exit 0;", "exit 0");
        command.RedirectStandardInput = redirectInput;
        var lease = new StreamingMediaProcessTestLease();
        var calls = 0;
        Func<Stream, CancellationToken, Task>? producer = redirectInput
            ? null
            : (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                Interlocked.Increment(ref calls);
                return Task.CompletedTask;
            };
        await Assert.ThrowsAsync<ArgumentException>(() => StreamingMediaProcess.StartAsync(command,
            inputOwner: lease, cancellationToken: TestContext.Current.CancellationToken,
            produceStandardInput: producer));
        Assert.False(fixture.IsReady);
        Assert.Equal(0, calls);
        Assert.Equal(0, lease.Disposals);
        await lease.DisposeAsync();
    }

    /// <summary>Producer and retirement continuations do not depend on a caller context that cannot pump messages.</summary>
    [Fact]
    public async Task ProducerAndDisposalDoNotCaptureANonPumpingCallerContext()
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var context = new NonPumpingMediaProcessTestContext();
        var lease = new StreamingMediaProcessTestLease();
        var previous = SynchronizationContext.Current;
        Task<StreamingMediaProcess> starting;
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            starting = StreamingMediaProcess.StartAsync(Echo(fixture), inputOwner: lease,
                cancellationToken: cancellation.Token, produceStandardInput: async (input, token) =>
                    await input.WriteAsync(new byte[] { 0, 127, 255 }, token));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        var owner = await starting.WaitAsync(cancellation.Token);
        try
        {
            Assert.Equal(0, context.Posts);
            Assert.Equal(3, await DrainAsync(owner.StandardOutput, cancellation.Token));
            ValueTask retirement;
            previous = SynchronizationContext.Current;
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                retirement = owner.DisposeAsync();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            Assert.Equal(0, context.Posts);
            await retirement;
            Assert.Equal(1, lease.Disposals);
        }
        finally
        {
            context.RunPostedCallbacks();
            await owner.DisposeAsync();
        }
    }

    /// <summary>A blocked cancellation registration cannot prevent process retirement or release the still-used input.</summary>
    /// <param name="cancelLifetime">Whether the original lifetime token starts cancellation before explicit disposal joins it.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BlockedCancellationCallbackRetainsInputAndCanRetryAfterRelease(bool cancelLifetime)
    {
        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        using var releaseCallback = new ManualResetEventSlim();
        var registered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackExited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseProducer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenRegistration registration = default;
        var lifetimeCancellation = Task.CompletedTask;
        var lease = new StreamingMediaProcessTestLease(() =>
        {
            Assert.True(callbackExited.Task.IsCompleted);
            fixture.AssertExited();
        });
        var owner = await StreamingMediaProcess.StartAsync(Input(fixture.Tree()), inputOwner: lease,
            cancellationToken: cancellation.Token, produceStandardInput: async (_, token) =>
            {
                registration = token.Register(() =>
                {
                    callbackEntered.TrySetResult();
                    try
                    {
                        Assert.True(releaseCallback.Wait(TimeSpan.FromSeconds(30)));
                    }
                    finally
                    {
                        callbackExited.TrySetResult();
                    }
                });
                registered.TrySetResult();
                await releaseProducer.Task;
            });
        try
        {
            await registered.Task.WaitAsync(cancellation.Token);
            await fixture.WaitReadyAsync();
            if (cancelLifetime)
            {
                lifetimeCancellation = cancellation.CancelAsync();
            }

            var releaseAttempt = owner.DisposeAsync();
            var retirement = releaseAttempt.AsTask();
            await callbackEntered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            releaseProducer.TrySetResult();
            await owner.StandardInputCompletion.WaitAsync(TimeSpan.FromSeconds(8),
                TestContext.Current.CancellationToken);
            var failure = await Assert.ThrowsAsync<IOException>(() =>
                retirement.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken));
            Assert.IsType<TimeoutException>(failure.InnerException);
            fixture.AssertExited();
            Assert.False(callbackExited.Task.IsCompleted);
            Assert.Equal(0, lease.Disposals);
            releaseCallback.Set();
            await callbackExited.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            await owner.DisposeAsync();
            Assert.Equal(1, lease.Disposals);
        }
        finally
        {
            releaseCallback.Set();
            releaseProducer.TrySetResult();
            await owner.DisposeAsync();
            await registration.DisposeAsync();
            await lifetimeCancellation;
        }
    }

    /// <summary>Builds a real binary echo child whose process exits only after observing stdin EOF.</summary>
    /// <param name="fixture">The owner of the child and its readiness signals.</param>
    /// <returns>A launch configuration with all three standard pipes redirected.</returns>
    private static ProcessStartInfo Echo(MediaProcessFixture fixture)
    {
        return Input(fixture.Command(
            "$inputPipe = [Console]::OpenStandardInput(); $outputPipe = [Console]::OpenStandardOutput(); " +
            "$bytes = New-Object byte[] 4096; " +
            "while (($count = $inputPipe.Read($bytes, 0, $bytes.Length)) -ne 0) " +
            "{ $outputPipe.Write($bytes, 0, $count); $outputPipe.Flush() };",
            "cat"));
    }

    /// <summary>Enables input only for a fixture command that will receive a producer.</summary>
    /// <param name="command">The caller-owned launch configuration.</param>
    /// <returns>The same configuration with stdin redirected.</returns>
    private static ProcessStartInfo Input(ProcessStartInfo command)
    {
        command.RedirectStandardInput = true;
        return command;
    }

    /// <summary>Consumes output in fixed storage so backpressure tests do not accumulate decoded payloads.</summary>
    /// <param name="output">The borrowed stdout stream.</param>
    /// <param name="token">The test watchdog token.</param>
    /// <returns>The number of bytes received through verified EOF.</returns>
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

    /// <summary>Creates a bounded watchdog independently of the process's demand-driven completion policies.</summary>
    /// <returns>A caller-owned cancellation source linked to the test runner.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
