using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies independent float samples while recording requested frame boundaries and borrowed ownership.</summary>
/// <param name="values">The finite fixture payload, retained unchanged.</param>
/// <param name="channels">The number of interleaved channels in the payload.</param>
internal sealed class WaveQuantizationTestSource(float[] values, int channels = 1) : IAudioSource
{
    private int _offset;

    /// <summary>Gets each requested frame count, including an EOF probe if one occurs.</summary>
    internal List<int> RequestedFrames { get; } = [];

    /// <summary>Gets or sets a callback after data is supplied, such as cancellation from a renderer.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Gets whether a caller has disposed this fixture.</summary>
    internal bool Disposed { get; private set; }

    /// <summary>Gets the fixture's fixed sample rate.</summary>
    public int SampleRate => 44100;

    /// <summary>Gets the requested fixture channel count.</summary>
    public int Channels { get; } = channels;

    /// <summary>Gets the independent source extent.</summary>
    public long? FrameCount => values.LongLength / Channels;

    /// <summary>Copies complete fixture frames and records the caller's exact request without allocating a payload.</summary>
    /// <param name="samples">The borrowed destination memory.</param>
    /// <param name="cancellationToken">Cancellation observed before reading.</param>
    /// <returns>The supplied interleaved sample count, or zero at EOF.</returns>
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequestedFrames.Add(samples.Length / Channels);
        var count = Math.Min(samples.Length, values.Length - _offset);
        values.AsMemory(_offset, count).CopyTo(samples);
        _offset += count;
        AfterRead?.Invoke();
        return ValueTask.FromResult(count);
    }

    /// <summary>Records disposal without altering the independent fixture payload.</summary>
    /// <returns>An already completed disposal operation.</returns>
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
