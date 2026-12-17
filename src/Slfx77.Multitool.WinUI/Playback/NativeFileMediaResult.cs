using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owned output from one completed native-file probe or poster operation.</summary>
/// <param name="Metadata">Resolved source metadata containing no native object references.</param>
/// <param name="Poster">Optional independently owned RGBA pixels.</param>
internal sealed record NativeFileMediaResult(MediaFileMetadata Metadata, DecodedImage? Poster);
