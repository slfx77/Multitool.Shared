// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Media;

/// <summary>Retains the required selected tracks independently of any decoder's possibly incomplete inventory.</summary>
/// <remarks>
///     Requirements come from an application's source interpretation. They do not infer codecs or
///     identities from filenames. The current playback selection contains at most one track of each kind.
/// </remarks>
public sealed class MediaDecoderRequirements
{
    /// <summary>Copies at most one immutable requirement per selected kind.</summary>
    /// <param name="requiredTracks">The original track requirements, copied without retaining the mutable collection.</param>
    /// <exception cref="ArgumentNullException">The sequence or a requirement is null.</exception>
    /// <exception cref="ArgumentException">More than one selected track of a kind is required.</exception>
    public MediaDecoderRequirements(IEnumerable<MediaTrackRequirement> requiredTracks)
    {
        ArgumentNullException.ThrowIfNull(requiredTracks);
        var tracks = new List<MediaTrackRequirement>(2);
        foreach (var track in requiredTracks)
        {
            ArgumentNullException.ThrowIfNull(track);
            if (tracks.Any(existing => existing.Kind == track.Kind))
            {
                throw new ArgumentException("Only one selected track of each media kind can be required.",
                    nameof(requiredTracks));
            }

            tracks.Add(track);
        }

        Tracks = Array.AsReadOnly(tracks.ToArray());
    }

    /// <summary>The unchanged admission policy for inputs without adapter-established requirements.</summary>
    public static MediaDecoderRequirements None { get; } = new([]);

    /// <summary>The copied immutable selected-track requirements.</summary>
    public IReadOnlyList<MediaTrackRequirement> Tracks { get; }

    /// <summary>Checks what a count-only platform probe actually establishes.</summary>
    /// <param name="metadata">Actual admitted platform counts, without original stream or codec identities.</param>
    /// <returns>True only when every required kind is present and no unobservable identity or codec is required.</returns>
    /// <exception cref="ArgumentNullException">The metadata is null.</exception>
    /// <remarks>
    ///     A playable video does not prove private audio exists or is supported. Count-only native
    ///     metadata cannot establish an original stream identity or a particular decoding interpretation.
    /// </remarks>
    public bool IsSatisfiedBy(MediaFileMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return Tracks.All(track => track.NativeId is null && track.Codec is null &&
                                   (track.Kind == DecodedMediaKind.Audio
                                       ? metadata.AudioTrackCount
                                       : metadata.VideoTrackCount) > 0);
    }

    /// <summary>Checks the actual supported selected occurrences returned by a decoded provider.</summary>
    /// <param name="description">The provider's detected tracks; ordinary session validation still checks its shape.</param>
    /// <param name="selection">The tracks that provider will actually deliver.</param>
    /// <returns>Whether each requirement matches a supported selected track, including its requested original identity.</returns>
    /// <exception cref="ArgumentNullException">The description or selection is null.</exception>
    public bool IsSatisfiedBy(DecodedMediaDescription description, DecodedMediaTrackSelection selection)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(selection);
        foreach (var required in Tracks)
        {
            var selectedId = required.Kind == DecodedMediaKind.Audio
                ? selection.AudioTrackId
                : selection.VideoTrackId;
            var track = description.Tracks.FirstOrDefault(candidate => candidate.Id == selectedId);
            if (track is null || !track.IsSupported || track.Kind != required.Kind ||
                (required.NativeId is not null && !string.Equals(required.NativeId, track.NativeId,
                    StringComparison.Ordinal)) ||
                (required.Codec is not null && !string.Equals(required.Codec, track.Codec,
                    StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }
}
