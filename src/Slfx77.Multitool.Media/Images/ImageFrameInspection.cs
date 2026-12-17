// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Describes an admitted image-frame prefix without retaining input or decoded pixels.</summary>
/// <param name="Width">Canvas width, or zero when no supported dimensions were read.</param>
/// <param name="Height">Canvas height, or zero when no supported dimensions were read.</param>
/// <param name="FrameCount">Selectable prefix length, not an assumed total when discovery is incomplete.</param>
/// <param name="Status">The completed or limited discovery outcome.</param>
/// <param name="Diagnostic">An invariant explanation of a limit or unsupported layout, otherwise null.</param>
/// <remarks>
///     Discovery validates container structure and dimensions, not compressed pixel correctness.
///     Selecting a frame can still report its decoder failure. A malformed later frame does not change
///     the separate tolerant first-frame decoding API.
/// </remarks>
public sealed record ImageFrameInspection(
    int Width,
    int Height,
    int FrameCount,
    ImageFrameInspectionStatus Status,
    string? Diagnostic)
{
    /// <summary>Gets whether FrameCount is the complete structurally discovered frame count.</summary>
    public bool IsComplete => Status == ImageFrameInspectionStatus.Complete;
}
