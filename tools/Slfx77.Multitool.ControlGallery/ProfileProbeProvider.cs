using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Observes real FFmpeg decoder calls and retirement without replacing decoding or native raw playback.</summary>
/// <param name="inner">The actual configured FFmpeg provider whose formats, duration and seek contract remain unchanged.</param>
internal sealed class ProfileProbeProvider(FfmpegDecoderProvider inner) : IMediaDecoderProvider
{
    private readonly object _gate = new();
    private readonly List<MediaTrackSelectionProbeDecoder> _decoders = [];
    private int _calls;

    /// <inheritdoc />
    /// <summary>Returns the wrapped FFmpeg provider identity.</summary>
    public string Id => inner.Id;

    /// <summary>The actual number of real FFmpeg admission calls, including independent analysis sessions.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>A stable snapshot of the observed real decoder owners.</summary>
    internal MediaTrackSelectionProbeDecoder[] Decoders { get { lock (_gate) return _decoders.ToArray(); } }

    /// <inheritdoc />
    /// <summary>Counts admission attempts and wraps each successfully opened decoder for ownership observations, preserving unsupported results and failures.</summary>
    public async ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        var actual = await inner.TryOpenAsync(input, cancellationToken).ConfigureAwait(false);
        if (actual is null) return null;
        var observed = new MediaTrackSelectionProbeDecoder(actual);
        lock (_gate) _decoders.Add(observed);
        return observed;
    }
}
