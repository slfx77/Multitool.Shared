// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Bounds explicit image-frame discovery and the decoded prefix retained for one selection.</summary>
/// <remarks>
///     The byte budget reserves every retained full-canvas RGBA frame, one canvas-sized pixel scratch
///     buffer and the independent returned RGBA array. It is not a bound on compressed data, codec working
///     storage, metadata or total process memory. Native codec workspace is additional to this managed RGBA budget.
/// </remarks>
public sealed class ImageFramePolicy
{
    /// <summary>Creates a positive, explicit frame-selection policy without changing first-frame defaults.</summary>
    /// <param name="maximumPixels">Maximum pixels in one canvas or uniform TIFF page.</param>
    /// <param name="maximumEdge">Maximum width or height.</param>
    /// <param name="maximumFrames">Maximum selectable prefix length.</param>
    /// <param name="maximumDecodedBytes">Maximum prefix, scratch and result RGBA storage in bytes.</param>
    public ImageFramePolicy(int maximumPixels, int maximumEdge, int maximumFrames, long maximumDecodedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEdge);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        MaximumPixels = maximumPixels;
        MaximumEdge = maximumEdge;
        MaximumFrames = maximumFrames;
        MaximumDecodedBytes = maximumDecodedBytes;
    }

    /// <summary>Gets the inclusive per-canvas pixel limit.</summary>
    public int MaximumPixels { get; }

    /// <summary>Gets the inclusive per-canvas edge limit.</summary>
    public int MaximumEdge { get; }

    /// <summary>Gets the inclusive selectable frame-count limit.</summary>
    public int MaximumFrames { get; }

    /// <summary>Gets the aggregate RGBA pixel-storage limit, including scratch and returned pixels.</summary>
    public long MaximumDecodedBytes { get; }
}
