using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes decoder retirement ordering without adding a clock or buffering source audio.</summary>
internal sealed class HeldWaveformDisposalSource : IAudioSource
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SyntheticWaveformSource _source = new(20, (_, _) => .25f);

    /// <summary>Signals that all samples have been read and terminal cleanup has begun.</summary>
    internal TaskCompletionSource DisposalStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The underlying decoder's successful disposal count.</summary>
    internal int DisposeCalls => _source.DisposeCalls;

    /// <summary>The underlying PCM reads, distinguishing an identity-only cache lookup from decoding.</summary>
    internal int ReadCalls => _source.ReadCalls;

    /// <summary>The independent synthetic decoder's frame rate.</summary>
    public int SampleRate => _source.SampleRate;

    /// <summary>The independent synthetic decoder's channel count.</summary>
    public int Channels => _source.Channels;

    /// <summary>The independent synthetic decoder's declared duration.</summary>
    public long? FrameCount => _source.FrameCount;

    /// <summary>Reads bounded synthetic PCM through the existing waveform test source.</summary>
    /// <param name="samples">Caller-owned complete-frame destination.</param>
    /// <param name="cancellationToken">Cancels the read without retiring the source.</param>
    /// <returns>The decoded interleaved sample count.</returns>
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        return _source.ReadAsync(samples, cancellationToken);
    }

    /// <summary>Holds terminal cleanup until released, making cache publication ordering directly observable.</summary>
    public async ValueTask DisposeAsync()
    {
        DisposalStarted.TrySetResult();
        await _released.Task.ConfigureAwait(false);
        await _source.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Allows terminal decoder disposal to finish after the test has inspected persistent storage.</summary>
    internal void ReleaseDisposal()
    {
        _released.TrySetResult();
    }
}
