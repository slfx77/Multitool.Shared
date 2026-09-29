using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Executes the actual prepared-input release ordering without requiring native player construction.</summary>
public sealed class NativeMediaInputRetirementTests
{
    /// <summary>Pending native shutdown drains independent scans but retains their source until the player actually closes.</summary>
    [Fact]
    public async Task PreparedInputWaitsForAsynchronousNativeRetirement()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waveform = new NativeMediaRetirementTestResource();
        var timeline = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, null, timeline, release.Task);
        try
        {
            Assert.False(cleanup.IsCompleted);
            Assert.Equal(1, waveform.DisposeCalls);
            Assert.Equal(1, timeline.DisposeCalls);
            Assert.Equal(0, input.DisposeCalls);
        }
        finally
        {
            release.TrySetResult();
        }

        await cleanup.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, input.DisposeCalls);
    }

    /// <summary>A failed asynchronous native close remains primary after independent scans drain, with input still owned.</summary>
    [Fact]
    public async Task AsynchronousNativeFailurePreservesPreparedInput()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Native close failed after detachment.");
        var waveform = new NativeMediaRetirementTestResource();
        var timeline = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, null, timeline, release.Task);
        release.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => cleanup));
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(1, timeline.DisposeCalls);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>A failed decoder retirement cannot release the file or source lease on which it may still depend.</summary>
    [Fact]
    public async Task DecoderRetirementFailurePreservesPreparedInput()
    {
        var failure = new IOException("Decoder release failed.");
        var waveform = new NativeMediaRetirementTestResource(() => ValueTask.FromException(failure));
        var input = new NativeMediaRetirementTestResource();
        Assert.Same(failure,
            await Assert.ThrowsAsync<IOException>(() =>
                NativeMediaInputRetirement.ReleaseAsync(input, waveform, null)));
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>
    ///     A failed native player still permits independent decoder retirement while preserving its shared input
    ///     prerequisites.
    /// </summary>
    [Fact]
    public async Task NativeRetirementFailurePreservesInputAndDrainsWaveform()
    {
        var failure = new IOException("Native player release failed.");
        var waveform = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        Assert.Same(failure,
            await Assert.ThrowsAsync<IOException>(() =>
                NativeMediaInputRetirement.ReleaseAsync(input, waveform, failure)));
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>Successful input release occurs only after the dependent decoder has actually completed retirement.</summary>
    [Fact]
    public async Task PreparedInputWaitsForDecoderRetirement()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waveform = new NativeMediaRetirementTestResource(() => new ValueTask(release.Task));
        var input = new NativeMediaRetirementTestResource();
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, null);
        Assert.False(cleanup.IsCompleted);
        Assert.Equal(0, input.DisposeCalls);
        release.SetResult();
        await cleanup.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(1, input.DisposeCalls);
    }

    /// <summary>Both failed dependent retirements are reported while the input remains owned.</summary>
    [Fact]
    public async Task IndependentRetirementFailuresAreAggregated()
    {
        var native = new IOException("Native player release failed.");
        var decoder = new IOException("Decoder release failed.");
        var waveform = new NativeMediaRetirementTestResource(() => ValueTask.FromException(decoder));
        var input = new NativeMediaRetirementTestResource();
        var failure =
            await Assert.ThrowsAsync<AggregateException>(() =>
                NativeMediaInputRetirement.ReleaseAsync(input, waveform, native));
        Assert.Equal(new Exception[] { native, decoder }, failure.InnerExceptions);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>Native and waveform failures still drain an independent timeline worker that has not answered cancellation.</summary>
    [Fact]
    public async Task OtherFailuresStillWaitForNoncooperativeTimelineRetirement()
    {
        var nativeFailure = new IOException("Native player release failed.");
        var waveformFailure = new IOException("Waveform decoder release failed.");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var timeline = new NativeMediaAnalysisJob(async _ =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
        }, () => null, TestContext.Current.CancellationToken);
        var waveform = new NativeMediaRetirementTestResource(() => ValueTask.FromException(waveformFailure));
        var input = new NativeMediaRetirementTestResource();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var cleanup = NativeMediaInputRetirement.ReleaseAsync(input, waveform, nativeFailure, timeline);
        try
        {
            Assert.False(cleanup.IsCompleted);
            Assert.Equal(1, waveform.DisposeCalls);
            Assert.Equal(0, input.DisposeCalls);
        }
        finally
        {
            release.TrySetResult();
        }

        var failure =
            await Assert.ThrowsAsync<AggregateException>(() =>
                cleanup.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new Exception[] { nativeFailure, waveformFailure }, failure.Flatten().InnerExceptions);
        Assert.True(timeline.Completion.IsCompletedSuccessfully);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>An unsafe timeline decoder release blocks input retirement even after waveform cleanup has succeeded.</summary>
    [Fact]
    public async Task TimelineDisposalFailurePreservesPreparedInputAfterWaveformRetirement()
    {
        var failure = new IOException("Timeline decoder release failed.");
        var timeline = new NativeMediaAnalysisJob(_ => Task.FromException(failure), () => failure,
            TestContext.Current.CancellationToken);
        var waveform = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        await timeline.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            NativeMediaInputRetirement.ReleaseAsync(input, waveform, null, timeline)));
        Assert.Same(failure, timeline.Failure);
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>A failed waveform factory still prevents prepared-input release when it retains an unfinished native decoder.</summary>
    [Fact]
    public async Task FailedWaveformOpeningPreservesItsInputPrerequisites()
    {
        var failure = new IOException("Native PCM opening could not retire its reader.");
        var decoder = new NativeMediaRetirementTestResource();
        failure.Data["NativeFilePcmSource.Retirement"] = decoder;
        var publications = 0;
        var waveform = new NativeWaveformPreparation(_ => throw failure,
            (_, _) =>
            {
                publications++;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken);
        await waveform.Completion.WaitAsync(TestContext.Current.CancellationToken);
        var input = new NativeMediaRetirementTestResource();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            NativeMediaInputRetirement.ReleaseAsync(input, waveform, null)));
        Assert.Equal(0, input.DisposeCalls);
        Assert.Equal(0, decoder.DisposeCalls);
        Assert.Equal(0, publications);
        Assert.Same(decoder, waveform.Failure!.Data["NativeFilePcmSource.Retirement"]);
    }
}
