namespace Slfx77.Multitool.Media.Images;

/// <summary>Neutral admission facts, distinct from a truthful animation-frame census or decoded-image metadata.</summary>
/// <param name="Width">Original canvas width.</param>
/// <param name="Height">Original canvas height.</param>
/// <param name="Format">Original identifier's format name.</param>
/// <param name="LegacyFrameMetadataCount">
///     Zero for ordinary headers; embedded PNG image count is capped at two for
///     animation refusal.
/// </param>
/// <param name="StaticJpegColorSupported">Whether the existing static-pixel route admits this JPEG color organization.</param>
internal readonly record struct ImageHeaderFacts(
    int Width,
    int Height,
    string? Format,
    int LegacyFrameMetadataCount,
    bool StaticJpegColorSupported);
