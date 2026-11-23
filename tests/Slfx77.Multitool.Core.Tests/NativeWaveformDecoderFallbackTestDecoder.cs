// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Supplies independently authored track samples and observable alignment/retirement to the actual decoded
///     session.
/// </summary>
internal sealed class NativeWaveformDecoderFallbackTestDecoder : IDecodedMediaDecoder
{
    private readonly Action? _dispose;
    private readonly IReadOnlyDictionary<string, float[]> _samples;
    private int _position;

    /// <summary>Retains fixed source metadata, initial occurrence and literal samples without source/player ownership.</summary>
    /// <param name="description">The complete independently authored source catalog/timeline.</param>
    /// <param name="initialAudio">The initially selected occurrence, which may differ from the requested native soundtrack.</param>
    /// <param name="samples">Literal mono1000Hz sample values keyed by actual decoder occurrence.</param>
    /// <param name="dispose">Optional exact retirement observation.</param>
    internal NativeWaveformDecoderFallbackTestDecoder(DecodedMediaDescription description, string initialAudio,
        IReadOnlyDictionary<string, float[]> samples, Action? dispose = null)
    {
        Description = description;
        Selection = new DecodedMediaTrackSelection(null, initialAudio);
        _samples = samples;
        _dispose = dispose;
    }

    /// <summary>Gets or sets a deliberate late alignment used to prove complete-origin refusal.</summary>
    internal TimeSpan SeekOffset { get; init; }

    /// <summary>Gets the exact request used by the existing shared origin/selection alignment.</summary>
    internal DecodedMediaSeekRequest? LastSeek { get; private set; }

    /// <summary>Gets the number of real decoder retirements.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Gets the complete source metadata without inferring identifiers from native indexes.</summary>
    public DecodedMediaDescription Description { get; }

    /// <summary>Gets the current actual decoder occurrence after successful alignment.</summary>
    public DecodedMediaTrackSelection Selection { get; private set; }

    /// <summary>Reports the absence of video without changing audio.</summary>
    /// <param name="cancellationToken">Cancels before reporting no frame.</param>
    /// <returns>No video frame.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<VideoFrame?>(null);
    }

    /// <summary>Returns bounded literal mono frames at a known two-frame gap after source origin.</summary>
    /// <param name="samples">Borrowed storage supplied by the actual decoded session.</param>
    /// <param name="cancellationToken">Cancels before any sample advances.</param>
    /// <returns>The actual count and independently fixed timestamp, including EOF.</returns>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var values = _samples[Selection.AudioTrackId!];
        var start = _position;
        var count = Math.Min(samples.Length, values.Length - start);
        values.AsMemory(start, count).CopyTo(samples);
        _position += count;
        return ValueTask.FromResult(new DecodedAudioReadResult(start, count,
            Description.TimelineOrigin + TimeSpan.FromMilliseconds(2 + start)));
    }

    /// <summary>Records the exact corresponding occurrence and returns an actual origin or deliberately late result.</summary>
    /// <param name="request">The complete requested selection and absolute source time.</param>
    /// <param name="cancellationToken">Cancels before changing the fixture.</param>
    /// <returns>The controlled actual alignment with the requested selection.</returns>
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastSeek = request;
        Selection = request.Selection;
        _position = 0;
        return ValueTask.FromResult(new DecodedMediaPosition(request.Position + SeekOffset, Selection));
    }

    /// <summary>Observes actual ordered retirement without adding an input owner or task scheduler.</summary>
    /// <returns>Completed disposal after the supplied observation.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        _dispose?.Invoke();
        return ValueTask.CompletedTask;
    }
}
