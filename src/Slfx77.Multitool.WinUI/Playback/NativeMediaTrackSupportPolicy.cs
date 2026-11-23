namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Admits selected tracks without rejecting playable degradation or unrelated unsupported alternatives.</summary>
internal static class NativeMediaTrackSupportPolicy
{
    /// <summary>The maximum retained audio/video track subscriptions for one native input.</summary>
    internal const int MaximumTracks = 256;

    /// <summary>Classifies a selected track, or an initially unselected kind for which every detected track is unsupported.</summary>
    /// <param name="tracks">Bounded status snapshots in current native collection order.</param>
    /// <param name="selectedIndex">Current native selection, or minus one when unselected.</param>
    /// <param name="initialAdmission">Whether minus one may indicate that no detected track could be selected during opening.</param>
    /// <param name="kind">The invariant audio/video diagnostic identity.</param>
    /// <returns>A typed unsupported failure or an original operational error; null means no failure was established.</returns>
    /// <exception cref="InvalidDataException">Track count or selection exceeds the admitted collection.</exception>
    internal static Exception? Inspect(ReadOnlySpan<NativeMediaTrackSupportState> tracks, int selectedIndex,
        bool initialAdmission, string kind)
    {
        if (tracks.Length > MaximumTracks || selectedIndex < -1 || selectedIndex >= tracks.Length)
        {
            throw new InvalidDataException("Native media track count or selection is outside the admitted collection.");
        }

        if (selectedIndex >= 0)
        {
            return Failure(tracks[selectedIndex], kind, selectedIndex);
        }

        if (!initialAdmission || tracks.IsEmpty)
        {
            return null;
        }

        foreach (var track in tracks)
        {
            if (track.DecoderStatus is not 1 and not 2 && string.IsNullOrWhiteSpace(track.UnsupportedProfileReason))
            {
                return null;
            }
        }

        // Windows may leave selection at -1 when no decoder can open the sole/default track.
        // No default is invented among mixed supported and unsupported alternatives.
        return Failure(tracks[0], kind, 0);
    }

    /// <summary>Preserves native status and original failures before applying a separately established profile refusal.</summary>
    /// <param name="track">The selected or wholly unsupported initial track.</param>
    /// <param name="kind">Invariant media-kind label.</param>
    /// <param name="index">Native collection index.</param>
    /// <returns>The established failure, or null for playable or still-unknown status.</returns>
    private static Exception? Failure(NativeMediaTrackSupportState track, string kind, int index)
    {
        var message =
            FormattableString.Invariant($"Windows {kind} track {index} reported decoder status {track.DecoderStatus}.");
        if (track.DecoderStatus is 1 or 2)
        {
            return (Exception?)NativeMediaUnsupportedException.FromTrackStatus(track.DecoderStatus, track.OpenError,
                       message)
                   ?? track.OpenError;
        }

        if (track.OpenError is { } error)
        {
            return (Exception?)NativeMediaUnsupportedException.TryCreate(0, error, message) ?? error;
        }

        return string.IsNullOrWhiteSpace(track.UnsupportedProfileReason)
            ? null
            : NativeMediaUnsupportedException.FromProfileConstraint(track.UnsupportedProfileReason,
                message + " " + track.UnsupportedProfileReason);
    }
}
