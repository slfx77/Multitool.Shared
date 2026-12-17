using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies independent synthetic track cursors and records their bounded read and seek behavior.</summary>
internal sealed class DecodedMediaTimelineTestSession(
    DecodedMediaDescription description,
    DecodedMediaTrackSelection selection) : IDecodedMediaSession
{
    private readonly Dictionary<string, Queue<Func<DecodedAudioSample>>> _audio = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Queue<Func<DecodedVideoSample>>> _video = new(StringComparer.Ordinal);

    /// <summary>Decoder reads including the single EOF read for a completed occurrence.</summary>
    internal Dictionary<string, int> Reads { get; } = new(StringComparer.Ordinal);

    /// <summary>Track-isolating seeks in their requested order.</summary>
    internal List<DecodedMediaSeekRequest> Seeks { get; } = [];

    /// <summary>Largest audio request accepted by the fixture.</summary>
    internal int MaximumAudioFrames { get; private set; }

    /// <summary>Currently retained sample owners.</summary>
    internal int LiveSamples { get; private set; }

    /// <summary>Peak simultaneous samples, proving readers do not retain payload history.</summary>
    internal int MaximumLiveSamples { get; private set; }

    /// <summary>Borrowed scanner sessions must remain undisposed until their caller retires them.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Optional action after producing a sample, used to cancel before the scanner receives ownership.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Optional actual seek position, allowing a decoder that cannot reach the source origin.</summary>
    internal TimeSpan? ActualSeekPosition { get; set; }

    /// <summary>The fixture's immutable source description.</summary>
    public DecodedMediaDescription Description { get; } = description;

    /// <summary>The actual pair selected by the most recent coordinated seek.</summary>
    public DecodedMediaTrackSelection Selection { get; private set; } = selection;

    /// <summary>The generation advanced by each coordinated seek.</summary>
    public long Generation { get; private set; }

    /// <summary>Returns one selected audio sample, or true EOF when that occurrence has no packets left.</summary>
    public ValueTask<DecodedAudioSample?> ReadAudioAsync(int maximumFrames,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MaximumAudioFrames = Math.Max(MaximumAudioFrames, maximumFrames);
        var id = Selection.AudioTrackId ?? throw new InvalidOperationException("No audio occurrence selected.");
        Reads[id] = Reads.GetValueOrDefault(id) + 1;
        var sample = _audio.TryGetValue(id, out var packets) && packets.TryDequeue(out var next) ? next() : null;
        AfterRead?.Invoke();
        return ValueTask.FromResult(sample);
    }

    /// <summary>Returns one selected video sample without consuming the other selected stream.</summary>
    public ValueTask<DecodedVideoSample?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = Selection.VideoTrackId ?? throw new InvalidOperationException("No video occurrence selected.");
        Reads[id] = Reads.GetValueOrDefault(id) + 1;
        var sample = _video.TryGetValue(id, out var packets) && packets.TryDequeue(out var next) ? next() : null;
        AfterRead?.Invoke();
        return ValueTask.FromResult(sample);
    }

    /// <summary>Records exact source-origin seeks; every test occurrence is scanned only once.</summary>
    public ValueTask<DecodedMediaSeekResult> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Description.SeekKind == DecodedMediaSeekKind.None)
        {
            throw new NotSupportedException("Nonseekable fixture.");
        }

        Seeks.Add(request);
        Selection = request.Selection;
        return ValueTask.FromResult(new DecodedMediaSeekResult(ActualSeekPosition ?? request.Position, Selection,
            ++Generation));
    }

    /// <summary>Records caller disposal without concealing a retained sample.</summary>
    public ValueTask DisposeAsync()
    {
        if (LiveSamples != 0)
        {
            throw new InvalidOperationException("A scanner sample remains retained.");
        }

        DisposeCalls++;
        return ValueTask.CompletedTask;
    }

    /// <summary>Queues an owned PCM sample that is allocated only when its occurrence is read.</summary>
    internal void AddAudio(string id, TimeSpan timestamp, int frames, long? generation = null, int? sampleRate = null)
    {
        if (!_audio.TryGetValue(id, out var packets))
        {
            _audio.Add(id, packets = new Queue<Func<DecodedAudioSample>>());
        }

        packets.Enqueue(() =>
        {
            var format = Description.Tracks.Single(track => track.Id == id).Audio!;
            var owner = NewBuffer<float>(checked(frames * format.Channels));
            try
            {
                return new DecodedAudioSample(owner, 0, frames, sampleRate ?? format.SampleRate, format.Channels,
                    timestamp, generation ?? Generation);
            }
            catch
            {
                owner.Dispose();
                throw;
            }
        });
    }

    /// <summary>Queues one normalized video sample with exact presentation duration.</summary>
    internal void AddVideo(string id, TimeSpan timestamp, TimeSpan duration)
    {
        if (!_video.TryGetValue(id, out var packets))
        {
            _video.Add(id, packets = new Queue<Func<DecodedVideoSample>>());
        }

        packets.Enqueue(() =>
        {
            var format = Description.Tracks.Single(track => track.Id == id).Video!;
            var owner = NewBuffer<byte>(checked(format.StoredWidth * format.StoredHeight * 4));
            try
            {
                return new DecodedVideoSample(owner, format.StoredWidth, format.StoredHeight, timestamp, duration,
                    Generation);
            }
            catch
            {
                owner.Dispose();
                throw;
            }
        });
    }

    /// <summary>Allocates only one requested synthetic sample and tracks its eventual disposal.</summary>
    private DecodedMediaTimelineTestBuffer<T> NewBuffer<T>(int length)
    {
        LiveSamples++;
        MaximumLiveSamples = Math.Max(MaximumLiveSamples, LiveSamples);
        return new DecodedMediaTimelineTestBuffer<T>(length, () => LiveSamples--);
    }
}
