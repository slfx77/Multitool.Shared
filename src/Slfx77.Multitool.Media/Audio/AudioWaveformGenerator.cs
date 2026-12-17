using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Reads an independently owned PCM source into bounded, backpressured waveform snapshots.</summary>
public static class AudioWaveformGenerator
{
    /// <summary>Publishes the first decoded block, then adaptive progress and a final envelope without buffering PCM history.</summary>
    /// <param name="openSource">
    ///     Opens an independent owned decoder and its retained source lease; never borrow a player-owned
    ///     stream.
    /// </param>
    /// <param name="options">Explicit bin/read memory limits, or defaults.</param>
    /// <param name="cancellationToken">Cancels opening, reading, reduction and publication.</param>
    /// <returns>Snapshots produced only as enumerated. Disposing enumeration also disposes the decoder.</returns>
    /// <remarks>
    ///     Schedule enumeration on a background worker. Async enumeration does not itself create a worker.
    ///     The native session remains free to start and play independently; this method does not own a clock or seek.
    /// </remarks>
    /// <exception cref="InvalidDataException">A decoder returns an invalid or incomplete sample count.</exception>
    /// <exception cref="OperationCanceledException">Generation was canceled; no final snapshot is published.</exception>
    public static async IAsyncEnumerable<AudioWaveformEnvelope> GenerateAsync(
        Func<CancellationToken, ValueTask<IAudioSource>> openSource, AudioWaveformOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        options ??= new AudioWaveformOptions();
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = await openSource(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var builder = new AudioWaveformBuilder(source.SampleRate, source.Channels, source.FrameCount, options);
        var samples = new float[options.ReadBufferFrames * builder.Channels];
        var published = false;
        long lastPublication = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await source.ReadAsync(samples, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (count < 0 || count > samples.Length || count % builder.Channels != 0)
            {
                throw new InvalidDataException("The decoder returned an invalid PCM sample count.");
            }

            if (count == 0)
            {
                var final = builder.Complete();
                cancellationToken.ThrowIfCancellationRequested();
                yield return final;
                yield break;
            }

            builder.Append(samples.AsSpan(0, count), cancellationToken);
            // Increasing bin widths reduce publication work for long/unknown sources without a timed UI queue.
            var publicationBins = Math.Min(64, Math.Max(1, options.MaximumBins / 8));
            var stride = builder.FramesPerBin > long.MaxValue / publicationBins
                ? long.MaxValue
                : builder.FramesPerBin * publicationBins;
            var interval = Math.Max(options.ReadBufferFrames, stride);
            if (!published || builder.ProcessedFrames - lastPublication >= interval)
            {
                cancellationToken.ThrowIfCancellationRequested();
                published = true;
                lastPublication = builder.ProcessedFrames;
                var snapshot = builder.Snapshot();
                cancellationToken.ThrowIfCancellationRequested();
                yield return snapshot;
            }
        }
    }
}
