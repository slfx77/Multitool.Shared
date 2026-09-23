using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Prepares the existing native player from installed Windows codecs before consulting decoded fallback providers.</summary>
public static class WindowsFirstMediaInput
{
    /// <summary>Transfers one retained input through native admission or the ordered FFmpeg/application decoder chain.</summary>
    /// <param name="input">Immutable prepared bytes and their existing source identity.</param>
    /// <param name="inputOwner">Ownership transfers on entry, including after cancellation and failed preparation.</param>
    /// <param name="fallback">Ordered decoded providers, consulted only after a structured native unsupported-codec failure.</param>
    /// <param name="cancellationToken">The current source lifetime.</param>
    /// <returns>A prepared source for NativeMediaSession.ReplaceAsync; its disposal drains playback before releasing input ownership.</returns>
    /// <remarks>Successful Windows admission never searches for or launches FFmpeg. Missing input, access failures,
    /// cancellation, native timeouts and ordinary decode errors do not trigger provider fallthrough. The native probe
    /// includes selected-track support; it does not claim all future packets in a damaged source will decode.</remarks>
    public static async Task<PreparedMediaInput> CreateAsync(MediaDecoderInput input, IAsyncDisposable inputOwner,
        DecodedMediaProviderChain fallback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        var ownsInput = true;
        IDecodedMediaDecoder? decoder = null;
        DecodedMediaSession? session = null;
        try
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(fallback);
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var metadata = await NativeFileMediaProbe.ReadAsync(input.PreparedPath, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                var native = PreparedMediaInput.FromFile(input.PreparedPath, inputOwner);
                native.MediaMetadata = metadata;
                ownsInput = false;
                return native;
            }
            catch (NativeMediaUnsupportedException)
            {
                // The chain owns the same input even if every provider declines or opening is canceled.
                ownsInput = false;
                decoder = await fallback.OpenAsync(input, inputOwner, cancellationToken).ConfigureAwait(false);
                session = new DecodedMediaSession(decoder);
                decoder = null;
                var selection = session.Selection;
                var video = session.Description.Tracks.FirstOrDefault(track => track.Id == selection.VideoTrackId)?.Video;
                var metadata = new MediaFileMetadata(session.Description.Duration, selection.AudioTrackId is null ? 0 : 1,
                    selection.VideoTrackId is null ? 0 : 1, video?.StoredWidth, video?.StoredHeight);
                cancellationToken.ThrowIfCancellationRequested();
                var decoded = PreparedMediaInput.FromDecoded(session);
                decoded.MediaMetadata = metadata;
                session = null;
                return decoded;
            }
        }
        catch (Exception failure)
        {
            var retained = (IAsyncDisposable?)session ?? decoder ?? (ownsInput ? inputOwner : null);
            if (retained is not null)
            {
                try { await retained.DisposeAsync().ConfigureAwait(false); }
                catch (Exception retirement)
                {
                    failure.Data["WindowsFirstMediaInput.CleanupFailure"] = retirement;
                    failure.Data["WindowsFirstMediaInput.Retirement"] = retained;
                }
            }
            throw;
        }
    }
}
