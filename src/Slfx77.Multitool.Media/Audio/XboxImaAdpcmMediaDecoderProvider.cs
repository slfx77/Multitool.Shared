// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Offers managed Xbox IMA ADPCM through the existing owning decoded-media provider chain.</summary>
/// <remarks>
///     Callers register fallback order after Windows and optional FFmpeg. No external process is launched.
///     A successful decoder owns only its independent read handle; the chain retains the prepared input and asset.
///     Opening inspects container metadata; individual block headers are validated when their bounded block is read.
/// </remarks>
public sealed class XboxImaAdpcmMediaDecoderProvider(bool allowShortDataChunk = false) : IMediaDecoderProvider
{
    /// <inheritdoc />
    /// <summary>Returns the invariant registration identifier for the shared managed Xbox IMA ADPCM provider.</summary>
    public string Id => "shared-xbox-ima-adpcm";

    /// <summary>Recognizes RIFF/WAVE bytes and tag 0x0069, retaining partial owners on failed cleanup.</summary>
    /// <param name="input">The caller-retained immutable prepared file; its suffix does not establish the codec.</param>
    /// <param name="cancellationToken">Cancels opening, metadata traversal and final ownership transfer.</param>
    /// <returns>An owning PCM decoder, or null for unrecognized bytes or another WAVE codec.</returns>
    public async ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        IAsyncDisposable? owner = null;
        try
        {
            var stream = new FileStream(input.PreparedPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                4096, FileOptions.Asynchronous | FileOptions.RandomAccess);
            owner = stream;
            var header = new byte[12];
            var count = 0;
            while (count < header.Length)
            {
                var read = await stream.ReadAsync(header.AsMemory(count), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                count += read;
            }

            if (count != header.Length || !header.AsSpan(0, 4).SequenceEqual("RIFF"u8) ||
                !header.AsSpan(8, 4).SequenceEqual("WAVE"u8))
            {
                await owner.DisposeAsync().ConfigureAwait(false);
                owner = null;
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            }

            stream.Position = 0;
            WaveContainerInfo container;
            try
            {
                container = await WaveContainerReader.ReadXboxAdpcmAsync(stream, allowShortDataChunk,
                    stream.Length, cancellationToken).ConfigureAwait(false);
            }
            catch (NotSupportedException)
            {
                await owner.DisposeAsync().ConfigureAwait(false);
                owner = null;
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            }

            owner = new XboxImaAdpcmAudioSource(stream, container);
            var decoder = new PcmDecodedMediaDecoder((XboxImaAdpcmAudioSource)owner, "audio:0", "adpcm-ima-xbox");
            owner = decoder;
            cancellationToken.ThrowIfCancellationRequested();
            return decoder;
        }
        catch (Exception failure)
        {
            if (owner is not null)
            {
                try
                {
                    await owner.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    failure.Data[IMediaDecoderProvider.PartialDecoderDataKey] = owner;
                    failure.Data["XboxImaAdpcmMediaDecoderProvider.CleanupFailure"] = cleanup;
                }
            }

            throw;
        }
    }
}
