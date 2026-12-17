using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Executes the exact native scan owner without constructing a player, dispatcher or substitute clock.</summary>
public sealed class NativeWaveformPreparationTests
{
    /// <summary>Source retirement cancels a held publication immediately without waiting for any native dispatcher callback.</summary>
    [Fact]
    public async Task ExactSourceLifetimeCancelsPublicationBeforeUiRetirement()
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var source = new SyntheticWaveformSource(100000, (_, _) => .5f);
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            async (_, token) =>
            {
                published.TrySetResult();
                await Task.Delay(Timeout.Infinite, token);
            }, lifetime.Token);
        await published.Task.WaitAsync(TestContext.Current.CancellationToken);
        lifetime.Cancel();
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(1, source.DisposeCalls);
        Assert.Null(work.Failure);
    }

    /// <summary>A source retired before background scheduling never opens a waveform decoder.</summary>
    [Fact]
    public async Task PreCanceledSourceNeverOpensDecoder()
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        lifetime.Cancel();
        var opened = false;
        await using var work = new NativeWaveformPreparation(_ =>
        {
            opened = true;
            return ValueTask.FromResult<IAudioSource>(new SyntheticWaveformSource(20, (_, _) => 0));
        }, (_, _) => ValueTask.CompletedTask, lifetime.Token);
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(opened);
        Assert.Null(work.Failure);
    }

    /// <summary>Retirement preserves a decoder-disposal failure even though waveform generation is an optional capability.</summary>
    [Fact]
    public async Task DecoderDisposalFailureReachesInputRetirement()
    {
        var failure = new IOException("Synthetic decoder cleanup failure.");
        var source = new FailingWaveformDisposalSource(failure);
        var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (_, _) => ValueTask.CompletedTask, TestContext.Current.CancellationToken);
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(failure, work.Failure);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => work.DisposeAsync().AsTask()));
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>A held UI publication prevents more reads, and cancellation releases both pending publication and decoder.</summary>
    [Fact]
    public async Task PublicationBackpressureRetainsOnlyOneDecoderRead()
    {
        var source = new SyntheticWaveformSource(100000, (_, _) => .5f);
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            async (_, token) =>
            {
                published.TrySetResult();
                await Task.Delay(Timeout.Infinite, token);
            }, TestContext.Current.CancellationToken);
        await published.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, source.ReadCalls);
        await work.DisposeAsync();
        Assert.Equal(1, source.DisposeCalls);
        Assert.Equal(1, source.ReadCalls);
        Assert.Null(work.Failure);
    }

    /// <summary>Shutdown waits for a factory that returns after cancellation and still releases its unpublishable source.</summary>
    [Fact]
    public async Task RetirementDrainsNoncooperativeFactory()
    {
        var source = new SyntheticWaveformSource(20, (_, _) => .25f);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publications = 0;
        await using var work = new NativeWaveformPreparation(async _ =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            return source;
        }, (_, _) =>
        {
            publications++;
            return ValueTask.CompletedTask;
        }, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var retirement = work.DisposeAsync().AsTask();
        Assert.False(retirement.IsCompleted);
        Assert.Same(retirement, work.DisposeAsync().AsTask());
        release.TrySetResult();
        await retirement;
        Assert.Equal(0, publications);
        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>An optional drawing/publication failure is retained separately after owned decoder cleanup.</summary>
    [Fact]
    public async Task PublicationFailureDisposesDecoderAndReportsFailure()
    {
        var source = new SyntheticWaveformSource(20, (_, _) => .25f);
        var failure = new InvalidOperationException("Synthetic presentation failure.");
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (_, _) => throw failure, TestContext.Current.CancellationToken);
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(failure, work.Failure);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Malformed interleaved PCM never produces a completed envelope and remains an optional waveform error.</summary>
    [Fact]
    public async Task MalformedDecoderCannotPublishFinalEnvelope()
    {
        var source = new SyntheticWaveformSource(20, (_, _) => .25f, channels: 2) { MalformedReadResult = 3 };
        var publications = 0;
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (_, _) =>
            {
                publications++;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken);
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.IsType<InvalidDataException>(work.Failure);
        Assert.Equal(0, publications);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>A blocking decode can be canceled independently without leaving an owned source behind.</summary>
    [Fact]
    public async Task CancellationDuringReadDrainsTheSource()
    {
        var source = new SyntheticWaveformSource(20, (_, _) => .25f) { BlockOnRead = 1 };
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (_, _) => ValueTask.CompletedTask, TestContext.Current.CancellationToken);
        await source.ReadBlocked.Task.WaitAsync(TestContext.Current.CancellationToken);
        await work.DisposeAsync();
        Assert.Equal(1, source.DisposeCalls);
        Assert.Null(work.Failure);
    }

    /// <summary>A cancellation callback failure still drains the decoder and is preserved for the owning session's cleanup.</summary>
    [Fact]
    public async Task CancellationCallbackFailureDoesNotSkipDecoderCleanup()
    {
        var source = new SyntheticWaveformSource(20, (_, _) => .25f) { BlockOnRead = 1 };
        CancellationTokenRegistration registration = default;
        var work = new NativeWaveformPreparation(token =>
        {
            registration = token.Register(() => throw new InvalidOperationException("Synthetic cancellation failure."));
            return ValueTask.FromResult<IAudioSource>(source);
        }, (_, _) => ValueTask.CompletedTask, TestContext.Current.CancellationToken);
        try
        {
            await source.ReadBlocked.Task.WaitAsync(TestContext.Current.CancellationToken);
            var error = await Assert.ThrowsAsync<AggregateException>(() => work.DisposeAsync().AsTask());
            Assert.Contains(error.InnerExceptions, failure => failure.Message == "Synthetic cancellation failure.");
            Assert.Equal(1, source.DisposeCalls);
        }
        finally
        {
            registration.Dispose();
            try
            {
                await work.DisposeAsync();
            }
            catch (AggregateException)
            {
            }
        }
    }
}
