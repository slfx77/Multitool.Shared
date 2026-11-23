using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Immutable preparation context for one direct, cleanup-safe final decoded-provider decline after native
///     failure.
/// </summary>
/// <remarks>
///     Input and Decline preserve their exact original identities. Collections, nested channel labels, coverage and
///     the native selection are copied; no live native item or playback session is exposed. A null catalog and
///     selection mean that native observations were unavailable, not that audio or video is absent.
///     Native observations may omit unsupported container tracks. A converter must establish the actual source inventory
///     and validate its replacement output rather than treating observed counts as complete container coverage.
/// </remarks>
public sealed class NativeMediaFinalDeclineContext
{
    /// <summary>Copies observations before invoking application recovery without synthesizing missing track identities.</summary>
    /// <param name="input">The exact immutable input registered for the fallback request.</param>
    /// <param name="decline">The exact eligible final chain exception caught by that request.</param>
    /// <param name="nativeTracks">Retained native occurrences, or null when unavailable.</param>
    /// <param name="nativeSelection">The matching observed selection, or null with nativeTracks.</param>
    internal NativeMediaFinalDeclineContext(MediaDecoderInput input, MediaDecoderProvidersDeclinedException decline,
        IReadOnlyList<DecodedMediaTrack>? nativeTracks, DecodedMediaTrackSelection? nativeSelection)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(decline);
        if (nativeTracks is null != nativeSelection is null)
        {
            throw new ArgumentException("Native observations require both a catalog and its matching selection.");
        }

        Input = input;
        Decline = decline;
        NativeTracks = nativeTracks is null ? null : Array.AsReadOnly(nativeTracks.Select(CopyTrack).ToArray());
        NativeSelection = nativeSelection is null
            ? null
            : new DecodedMediaTrackSelection(nativeSelection.VideoTrackId, nativeSelection.AudioTrackId);
    }

    /// <summary>The exact original prepared-file and source occurrence context.</summary>
    public MediaDecoderInput Input { get; }

    /// <summary>The exact directly caught final chain exception, retained when recovery returns null.</summary>
    public MediaDecoderProvidersDeclinedException Decline { get; }

    /// <summary>A read-only copy of observed native occurrences; unsupported container tracks may be absent.</summary>
    public IReadOnlyList<DecodedMediaTrack>? NativeTracks { get; }

    /// <summary>The copied matching selection, preserving explicitly disabled kinds, or null with NativeTracks.</summary>
    public DecodedMediaTrackSelection? NativeSelection { get; }

    /// <summary>Copies collection-valued record members so later mutations cannot change this observation snapshot.</summary>
    private static DecodedMediaTrack CopyTrack(DecodedMediaTrack track)
    {
        var audio = track.Audio;
        if (audio is not null)
        {
            audio = audio with
            {
                ChannelLabels = audio.ChannelLabels is null ? null : Array.AsReadOnly(audio.ChannelLabels.ToArray())
            };
        }

        return track with
        {
            VerifiedCoverage = track.VerifiedCoverage is null
                ? null
                : Array.AsReadOnly(track.VerifiedCoverage.ToArray()),
            Audio = audio
        };
    }
}
