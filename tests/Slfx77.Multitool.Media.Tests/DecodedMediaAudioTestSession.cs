using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies timestamped synthetic packets with observable sample and session ownership.</summary>
internal sealed class DecodedMediaAudioTestSession : IDecodedMediaSession
{
    private readonly int _channels;
    private readonly Queue<Func<DecodedAudioSample>> _packets = [];
    private readonly int _sampleRate;
    private int _activeReads;

    /// <summary>Creates one supported audio occurrence on the supplied source timeline.</summary>
    internal DecodedMediaAudioTestSession(int sampleRate = 10, int channels = 1,
        TimeSpan? origin = null, TimeSpan? duration = null)
    {
        _sampleRate = sampleRate;
        _channels = channels;
        Description = new DecodedMediaDescription([
                new DecodedMediaTrack("audio:0", DecodedMediaKind.Audio, "synthetic", true,
                    Audio: new DecodedAudioFormat(sampleRate, channels))
            ], origin ?? TimeSpan.Zero,
            duration, DecodedMediaSeekKind.None);
    }

    /// <summary>Optional controlled decoder operation, including deliberately noncooperative cancellation.</summary>
    internal Func<CancellationToken, ValueTask<DecodedAudioSample?>>? ReadOverride { get; set; }

    /// <summary>Number of actual decoder reads, excluding output served by retained packets.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>Largest requested decoder block.</summary>
    internal int MaximumRequestedFrames { get; private set; }

    /// <summary>Current unreleased sample owners.</summary>
    internal int LiveSamples { get; private set; }

    /// <summary>Peak sample owners retained simultaneously.</summary>
    internal int MaximumLiveSamples { get; private set; }

    /// <summary>Actual session disposal requests.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Whether session disposal violated a live read or sample prerequisite.</summary>
    internal bool DisposedBeforeReaders { get; private set; }

    /// <summary>The fixed source metadata, replaceable only for malformed-construction tests.</summary>
    public DecodedMediaDescription Description { get; set; }

    /// <summary>The selection can be mutated to prove that borrowing an actively used session is rejected.</summary>
    public DecodedMediaTrackSelection Selection { get; set; } = new(null, "audio:0");

    /// <summary>The generation can be changed externally to exercise stale-cursor rejection.</summary>
    public long Generation { get; set; }

    /// <summary>Returns one owned sample or runs the controlled asynchronous decoder action.</summary>
    public async ValueTask<DecodedAudioSample?> ReadAudioAsync(int maximumFrames,
        CancellationToken cancellationToken = default)
    {
        ReadCalls++;
        MaximumRequestedFrames = Math.Max(MaximumRequestedFrames, maximumFrames);
        _activeReads++;
        try
        {
            if (ReadOverride is not null)
            {
                return await ReadOverride(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return _packets.TryDequeue(out var next) ? next() : null;
        }
        finally
        {
            _activeReads--;
        }
    }

    /// <summary>Rejects any video read by the independent audio cursor.</summary>
    public ValueTask<DecodedVideoSample?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The waveform cursor must not read video.");
    }

    /// <summary>Rejects any seek; the caller has already positioned this independent scan.</summary>
    public ValueTask<DecodedMediaSeekResult> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The waveform cursor must not seek.");
    }

    /// <summary>Records whether every decoder and sample prerequisite retired first.</summary>
    public ValueTask DisposeAsync()
    {
        DisposedBeforeReaders |= _activeReads != 0 || LiveSamples != 0;
        DisposeCalls++;
        return ValueTask.CompletedTask;
    }

    /// <summary>Queues immutable fixture values without allocating a sample owner until the cursor reads them.</summary>
    internal void Enqueue(TimeSpan timestamp, float[] samples, long? generation = null, int? sampleRate = null)
    {
        _packets.Enqueue(() => CreateSample(timestamp, samples, generation, sampleRate));
    }

    /// <summary>Creates a packet whose release is observed independently from session disposal.</summary>
    internal DecodedAudioSample CreateSample(TimeSpan timestamp, float[] samples,
        long? generation = null, int? sampleRate = null)
    {
        var owner = new DecodedMediaAudioTestBuffer(samples, () => LiveSamples--);
        LiveSamples++;
        MaximumLiveSamples = Math.Max(MaximumLiveSamples, LiveSamples);
        try
        {
            return new DecodedAudioSample(owner, 0, samples.Length / _channels,
                sampleRate ?? _sampleRate, _channels, timestamp, generation ?? Generation);
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }
}
