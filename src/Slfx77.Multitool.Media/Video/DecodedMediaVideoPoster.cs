using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Copies a bounded poster from an exclusively borrowed independent decoded-media session.</summary>
public static class DecodedMediaVideoPoster
{
    /// <summary>Identifies source-origin positioning, actual seek alignment and display-aspect nearest sampling.</summary>
    /// <remarks>Cache identities must also include the source, selected occurrence, decoder dependencies and requested size.</remarks>
    public const string RecipeId =
        "decoded-selected-video-origin-duration-tenth-cap-one-second-display-aspect-nearest-no-upscale-v1";

    /// <summary>The maximum frames discarded before the first frame extending beyond the presentation position.</summary>
    public const int MaximumPrerollFrames = 4096;

    /// <summary>Reads the selected video's poster without reading audio or taking ownership of the session.</summary>
    /// <param name="session">An exclusive independent session, unadvanced when duration is unknown or seeking is unavailable.</param>
    /// <param name="maximumWidth">Positive output width bound, at most <see cref="VideoPoster.MaximumDimension" />.</param>
    /// <param name="maximumHeight">Positive output height bound, at most <see cref="VideoPoster.MaximumDimension" />.</param>
    /// <param name="cancellationToken">Cancels seeking, frame reads and copying before publication.</param>
    /// <returns>Owned RGBA pixels, or null when no video is selected or no presentation frame remains.</returns>
    /// <remarks>
    ///     Never pass a session owned by active playback. The caller retains its input leases and disposes the session,
    ///     including after failure. Known positive durations use one tenth of the duration capped at one second, added to the
    ///     original timeline origin. The decoder's actual aligned position governs preroll trimming. Other sources use their
    ///     first frame extending beyond the original origin. The selected video is preserved; a seek deselects audio so
    ///     soundtrack alignment cannot change the poster. Position and generation may change.
    ///     At most one source sample is retained. Source geometry is admitted before reading, but the decoder must enforce
    ///     its own allocation bounds. Display aspect is applied once without enlarging either stored canvas axis.
    /// </remarks>
    /// <exception cref="ArgumentException">The source metadata or requested bounds are invalid.</exception>
    /// <exception cref="InvalidDataException">
    ///     Timing overflows, a sample changes geometry, generation or selection, or preroll
    ///     exceeds its bound.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed; the borrowed session is not disposed.</exception>
    public static async ValueTask<DecodedImage?> ReadAsync(IDecodedMediaSession session, int maximumWidth,
        int maximumHeight, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumWidth, VideoPoster.MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumHeight, VideoPoster.MaximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        var selection = session.Selection;
        var generation = session.Generation;
        if (selection.VideoTrackId is null)
        {
            return null;
        }

        var source = DecodedMediaDescriptionValidation.Copy(session.Description, new DecodedMediaSessionLimits
        {
            MaximumVideoSampleBytes = VideoPoster.MaximumSourcePixels * 4
        });
        DecodedMediaDescriptionValidation.Selection(source, selection);
        var format = source.Tracks.Single(track => track.Id == selection.VideoTrackId).Video!;
        var position = source.TimelineOrigin;
        var canSeek = source.SeekKind != DecodedMediaSeekKind.None;
        var offset = VideoPosterPosition.GetDefaultPosition(source.Duration, canSeek);
        if (canSeek && source.Duration > TimeSpan.Zero)
        {
            RequireCurrent(session, selection, generation, cancellationToken);
            var requested = Add(position, offset);
            var videoOnly = new DecodedMediaTrackSelection(selection.VideoTrackId, null);
            var actual = await session.SeekAsync(new DecodedMediaSeekRequest(requested, videoOnly), cancellationToken)
                .ConfigureAwait(false);
            if (actual.Selection != videoOnly)
            {
                throw new InvalidDataException("The poster seek selected a different occurrence.");
            }

            selection = videoOnly;
            generation = actual.Generation;
            position = actual.Position;
        }

        RequireCurrent(session, selection, generation, cancellationToken);
        for (var skipped = 0;; skipped++)
        {
            await using var sample = await session.ReadVideoAsync(cancellationToken).ConfigureAwait(false);
            RequireCurrent(session, selection, generation, cancellationToken);
            if (sample is null)
            {
                return null;
            }

            if (sample.Generation != generation || sample.Image.Width != format.StoredWidth ||
                sample.Image.Height != format.StoredHeight)
            {
                throw new InvalidDataException("The poster sample changed generation or stored geometry.");
            }

            var end = Add(sample.Timestamp, sample.Duration);
            if (end <= position)
            {
                if (skipped >= MaximumPrerollFrames)
                {
                    throw new InvalidDataException("The video poster exceeded its bounded preroll scan.");
                }

                continue;
            }

            var image = VideoPosterPixels.Fit(sample.Image, format, maximumWidth, maximumHeight, cancellationToken);
            RequireCurrent(session, selection, generation, cancellationToken);
            return image;
        }
    }

    /// <summary>Checks timeline addition without wrapping either a seek target or a sample's exclusive end.</summary>
    private static TimeSpan Add(TimeSpan timestamp, TimeSpan duration)
    {
        var ticks = (Int128)timestamp.Ticks + duration.Ticks;
        if (ticks < long.MinValue || ticks > long.MaxValue)
        {
            throw new InvalidDataException("The video poster timestamp exceeds the representable timeline.");
        }

        return TimeSpan.FromTicks((long)ticks);
    }

    /// <summary>Rejects cancellation or concurrent use before borrowed pixels can be published.</summary>
    private static void RequireCurrent(IDecodedMediaSession session, DecodedMediaTrackSelection selection,
        long generation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (session.Generation != generation || session.Selection != selection)
        {
            throw new InvalidDataException("The independent poster session changed selection or generation.");
        }
    }
}
