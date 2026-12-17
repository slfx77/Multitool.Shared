using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns browse metadata and optional pixels after all thumbnail decoders and input owners have retired.</summary>
/// <param name="Metadata">Discovered duration, track counts and display geometry.</param>
/// <param name="Poster">Independent bounded RGBA video poster or audio artwork; null when unavailable.</param>
/// <param name="PosterFailure">An optional image failure after metadata admission, separate from absent artwork.</param>
/// <param name="DecodedDescription">
///     Fallback track catalog, including present unsupported tracks; null for Windows
///     admission.
/// </param>
public sealed record MediaThumbnailResult(
    MediaFileMetadata Metadata,
    DecodedImage? Poster,
    Exception? PosterFailure = null,
    DecodedMediaDescription? DecodedDescription = null);
