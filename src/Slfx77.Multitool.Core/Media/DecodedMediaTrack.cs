namespace Slfx77.Multitool.Core.Media;

/// <summary>Identifies an actual track and the adapter's decoding support for that occurrence.</summary>
/// <param name="Id">Stable occurrence identity within the retained input, independent of the display label.</param>
/// <param name="Kind">Audio or video content.</param>
/// <param name="Codec">Invariant codec identifier.</param>
/// <param name="IsSupported">Whether this adapter can decode this specific track.</param>
/// <param name="UnsupportedReason">Explanation for a present but unsupported track.</param>
/// <param name="NativeIndex">Original track slot when known.</param>
/// <param name="NativeId">Original track identifier when known.</param>
/// <param name="Label">Optional user-facing source label.</param>
/// <param name="Language">Optional original language identity.</param>
/// <param name="Revision">Detected codec revision, if known.</param>
/// <param name="Platform">Detected source platform, if known.</param>
/// <param name="VerifiedCoverage">Adapter-provided verified revision/platform coverage descriptions.</param>
/// <param name="Video">Decoded video geometry for a supported video track.</param>
/// <param name="Audio">Decoded PCM format for a supported audio track.</param>
/// <remarks>An absent soundtrack has no audio track entry. An unsupported soundtrack retains its entry.</remarks>
public sealed record DecodedMediaTrack(
    string Id,
    DecodedMediaKind Kind,
    string Codec,
    bool IsSupported,
    string? UnsupportedReason = null,
    int? NativeIndex = null,
    string? NativeId = null,
    string? Label = null,
    string? Language = null,
    string? Revision = null,
    string? Platform = null,
    IReadOnlyList<string>? VerifiedCoverage = null,
    DecodedVideoFormat? Video = null,
    DecodedAudioFormat? Audio = null);
