using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Generates mathematical PCM on demand without allocating its complete source duration.</summary>
internal sealed class SyntheticWaveformSource : IAudioSource
{
    private readonly long _actualFrames;
    private readonly Func<long, int, float> _sample;

    /// <summary>Retains only a signal function and counters, allowing long and unknown-length fixtures.</summary>
    /// <param name="actualFrames">Frames generated before end of stream.</param>
    /// <param name="sample">Amplitude as a function of frame and channel.</param>
    /// <param name="sampleRate">Declared frame rate; invalid values can test admission.</param>
    /// <param name="channels">Declared channels; invalid values can test admission.</param>
    /// <param name="declaredFrames">Independent declared length, including deliberate mismatches.</param>
    public SyntheticWaveformSource(long actualFrames, Func<long, int, float> sample,
        int sampleRate = 1000, int channels = 1, long? declaredFrames = null)
    {
        _actualFrames = actualFrames;
        _sample = sample;
        SampleRate = sampleRate;
        Channels = channels;
        FrameCount = declaredFrames;
    }

    /// <summary>The actual complete frames generated.</summary>
    public long FramesProduced { get; private set; }

    /// <summary>The observed read requests, including end of stream.</summary>
    public int ReadCalls { get; private set; }

    /// <summary>The largest requested sample buffer, verifying bounded decoder admission.</summary>
    public int MaximumBufferSamples { get; private set; }

    /// <summary>The number of owner disposal calls.</summary>
    public int DisposeCalls { get; private set; }

    /// <summary>An optional invalid return count replacing ordinary reading.</summary>
    public int? MalformedReadResult { get; init; }

    /// <summary>An optional read number held until its cancellation token is canceled.</summary>
    public int? BlockOnRead { get; init; }

    /// <summary>Signals that a deliberately blocked read has begun.</summary>
    public TaskCompletionSource ReadBlocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>An optional action invoked during a read, such as retiring its source.</summary>
    public Action? OnRead { get; init; }

    /// <summary>Allows a deliberately noncooperative decoder to test cancellation at the caller boundary.</summary>
    public bool IgnoreReadCancellation { get; init; }

    /// <summary>Restricts individual read sizes independently of the caller's buffer.</summary>
    public int MaximumFramesPerRead { get; init; } = int.MaxValue;

    /// <summary>The declared PCM rate.</summary>
    public int SampleRate { get; }

    /// <summary>The declared interleaved channels.</summary>
    public int Channels { get; }

    /// <summary>The independent declared duration.</summary>
    public long? FrameCount { get; }

    /// <summary>Fills a bounded destination directly from the signal, with optional malformed/blocking behavior.</summary>
    /// <param name="samples">Caller-owned complete-frame storage.</param>
    /// <param name="cancellationToken">Cancels ordinary or deliberately blocked reads.</param>
    /// <returns>The generated sample count, or the configured malformed count.</returns>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        ReadCalls++;
        MaximumBufferSamples = Math.Max(MaximumBufferSamples, samples.Length);
        OnRead?.Invoke();
        if (!IgnoreReadCancellation)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (ReadCalls == BlockOnRead)
        {
            ReadBlocked.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (MalformedReadResult is { } invalid)
        {
            return invalid;
        }

        var frames = (int)Math.Min(_actualFrames - FramesProduced,
            Math.Min(MaximumFramesPerRead, samples.Length / Channels));
        for (var frame = 0; frame < frames; frame++)
        for (var channel = 0; channel < Channels; channel++)
        {
            samples.Span[frame * Channels + channel] = _sample(FramesProduced + frame, channel);
        }

        FramesProduced += frames;
        return frames * Channels;
    }

    /// <summary>Records source ownership release without retaining a playback or UI resource.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        return ValueTask.CompletedTask;
    }
}
