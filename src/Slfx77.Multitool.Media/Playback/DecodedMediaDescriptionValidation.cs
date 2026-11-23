using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Validates and snapshots adapter metadata before a session takes decoder ownership.</summary>
internal static class DecodedMediaDescriptionValidation
{
    /// <summary>Copies mutable metadata collections and rejects invalid normalized formats or ambiguous identities.</summary>
    internal static DecodedMediaDescription Copy(DecodedMediaDescription description, DecodedMediaSessionLimits limits)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(description.Tracks);
        if (description.Duration < TimeSpan.Zero)
        {
            throw new ArgumentException("Media duration cannot be negative.", nameof(description));
        }

        if (!Enum.IsDefined(description.SeekKind))
        {
            throw new ArgumentException("Unknown seek capability.", nameof(description));
        }

        var identities = new HashSet<string>(StringComparer.Ordinal);
        var tracks = new List<DecodedMediaTrack>(description.Tracks.Count);
        foreach (var track in description.Tracks)
        {
            ArgumentNullException.ThrowIfNull(track);
            ArgumentException.ThrowIfNullOrWhiteSpace(track.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(track.Codec);
            if (!identities.Add(track.Id))
            {
                throw new ArgumentException("Track occurrence identities must be unique.", nameof(description));
            }

            if (!Enum.IsDefined(track.Kind))
            {
                throw new ArgumentException("Unknown track kind.", nameof(description));
            }

            if (!track.IsSupported && string.IsNullOrWhiteSpace(track.UnsupportedReason))
            {
                throw new ArgumentException("An unsupported track requires a reason.", nameof(description));
            }

            if (track.IsSupported && track.Kind == DecodedMediaKind.Audio)
            {
                var audio = track.Audio ??
                            throw new ArgumentException("Supported audio requires PCM metadata.", nameof(description));
                if (audio.SampleRate <= 0 || audio.Channels <= 0 ||
                    (long)audio.Channels * sizeof(float) > limits.MaximumAudioSampleBytes)
                {
                    throw new ArgumentException("Audio format exceeds the session's sample limits.",
                        nameof(description));
                }

                if (audio.ChannelLabels is { } labels && labels.Count != audio.Channels)
                {
                    throw new ArgumentException("Channel labels must match the PCM channel count.",
                        nameof(description));
                }
            }

            if (track.IsSupported && track.Kind == DecodedMediaKind.Video)
            {
                var video = track.Video ??
                            throw new ArgumentException("Supported video requires geometry.", nameof(description));
                if (video.StoredWidth <= 0 || video.StoredHeight <= 0 || video.DisplayWidth <= 0 ||
                    video.DisplayHeight <= 0 ||
                    (long)video.StoredWidth * video.StoredHeight > limits.MaximumVideoSampleBytes / 4)
                {
                    throw new ArgumentException("Video geometry exceeds the session's sample limits.",
                        nameof(description));
                }

                if (video.PixelAspect is { } aspect && (aspect.Numerator <= 0 || aspect.Denominator <= 0))
                {
                    throw new ArgumentException("Known pixel aspect must be positive.", nameof(description));
                }

                if (video.PixelAspect is { } declared &&
                    (Int128)declared.Numerator * video.DisplayHeight * video.StoredWidth !=
                    (Int128)declared.Denominator * video.DisplayWidth * video.StoredHeight)
                {
                    throw new ArgumentException("Pixel aspect contradicts the declared display geometry.",
                        nameof(description));
                }

                if (video.NominalFrameRate is { } rate && (rate.Numerator <= 0 || rate.Denominator <= 0))
                {
                    throw new ArgumentException("Known nominal frame rate must be positive.", nameof(description));
                }
            }

            tracks.Add(track with
            {
                VerifiedCoverage = track.VerifiedCoverage is null
                    ? null
                    : Array.AsReadOnly(track.VerifiedCoverage.ToArray()),
                Audio = track.Audio is null
                    ? null
                    : track.Audio with
                    {
                        ChannelLabels = track.Audio.ChannelLabels is null
                            ? null
                            : Array.AsReadOnly(track.Audio.ChannelLabels.ToArray())
                    }
            });
        }

        return description with { Tracks = tracks.AsReadOnly() };
    }

    /// <summary>Requires selected occurrences to exist, match their kinds and have implemented decoding.</summary>
    internal static void Selection(DecodedMediaDescription description, DecodedMediaTrackSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.VideoTrackId is null && selection.AudioTrackId is null)
        {
            throw new ArgumentException("At least one supported track must be selected.", nameof(selection));
        }

        ValidateTrack(description, selection.VideoTrackId, DecodedMediaKind.Video);
        ValidateTrack(description, selection.AudioTrackId, DecodedMediaKind.Audio);
    }

    /// <summary>Rejects selecting an absent, unsupported or incorrectly typed track occurrence.</summary>
    private static void ValidateTrack(DecodedMediaDescription description, string? id, DecodedMediaKind kind)
    {
        if (id is null)
        {
            return;
        }

        var track = description.Tracks.FirstOrDefault(track => string.Equals(track.Id, id, StringComparison.Ordinal));
        if (track is null || track.Kind != kind || !track.IsSupported)
        {
            throw new ArgumentException("A selected track is absent, unsupported or has the wrong media kind.",
                nameof(id));
        }
    }
}
