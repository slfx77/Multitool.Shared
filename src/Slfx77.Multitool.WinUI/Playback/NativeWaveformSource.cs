using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Distinguishes decoder cleanup failure from optional waveform decoding failure during input retirement.</summary>
internal sealed class NativeWaveformSource : IAudioSource
{
    private readonly IAudioSource _source;

    /// <summary>Takes the independently opened source owned by the waveform iterator.</summary>
    internal NativeWaveformSource(IAudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
    }

    /// <summary>The source's existing sample rate.</summary>
    public int SampleRate => _source.SampleRate;
    /// <summary>The source's independent channel count.</summary>
    public int Channels => _source.Channels;
    /// <summary>The source's declaration, without inferred or clamped duration.</summary>
    public long? FrameCount => _source.FrameCount;
    /// <summary>The terminal release failure, observed after generator completion even when the source was canceled.</summary>
    internal Exception? DisposalFailure { get; private set; }

    /// <summary>Forwards the same bounded caller memory and exact scan cancellation to the owned decoder.</summary>
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default) =>
        _source.ReadAsync(samples, cancellationToken);

    /// <summary>Records cleanup failure before propagating it to the generator; no source bytes are retained separately.</summary>
    public async ValueTask DisposeAsync()
    {
        try { await _source.DisposeAsync().ConfigureAwait(false); }
        catch (Exception error) { DisposalFailure = error; throw; }
    }
}
