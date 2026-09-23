using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Executes the actual prepared-input release ordering without requiring native player construction.</summary>
public sealed class NativeMediaInputRetirementTests
{
    /// <summary>A failed decoder retirement cannot release the file or source lease on which it may still depend.</summary>
    [Fact]
    public async Task DecoderRetirementFailurePreservesPreparedInput()
    {
        var failure = new IOException("Decoder release failed.");
        var waveform = new NativeMediaRetirementTestResource(() => ValueTask.FromException(failure));
        var input = new NativeMediaRetirementTestResource();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => NativeMediaInputRetirement.ReleaseAsync(input, waveform, null)));
        Assert.Equal(1, waveform.DisposeCalls);
        Assert.Equal(0, input.DisposeCalls);
    }

    /// <summary>A failed native player still permits independent decoder retirement while preserving its shared input prerequisites.</summary>
    [Fact]
    public async Task NativeRetirementFailurePreservesInputAndDrainsWaveform()
    {
        var failure = new IOException("Native player release failed.");
        var waveform = new NativeMediaRetirementTestResource();
        var input = new NativeMediaRetirementTestResource();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => NativeMediaInputRetirement.ReleaseAsync(input, waveform, failure)));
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
        var failure = await Assert.ThrowsAsync<AggregateException>(() => NativeMediaInputRetirement.ReleaseAsync(input, waveform, native));
        Assert.Equal(new Exception[] { native, decoder }, failure.InnerExceptions);
        Assert.Equal(0, input.DisposeCalls);
    }
}
