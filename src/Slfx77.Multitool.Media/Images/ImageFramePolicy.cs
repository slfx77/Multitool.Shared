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

    /// <summary>Admits declared dimensions against inclusive caller limits and the managed RGBA array ceiling.</summary>
    /// <param name="width">The declared frame width.</param>
    /// <param name="height">The declared frame height.</param>
    /// <param name="maximumPixels">Positive inclusive pixel-count limit.</param>
    /// <param name="maximumEdge">Positive inclusive limit for either dimension.</param>
    /// <returns>False for invalid, oversized or unrepresentable dimensions; otherwise true.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    /// <remarks>Runs in O(1) time without allocating, reading pixels or acquiring ownership.</remarks>
    internal static bool FitsDimensions(int width, int height, int maximumPixels, int maximumEdge)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEdge);
        return width > 0 && height > 0 && width <= maximumEdge && height <= maximumEdge &&
               (long)width * height <= Math.Min(maximumPixels, Array.MaxLength / 4);
    }

    /// <summary>Chooses the existing first-frame allocator-group allowance from admitted RGBA dimensions.</summary>
    /// <param name="width">The admitted positive first-frame width.</param>
    /// <param name="height">The admitted positive first-frame height.</param>
    /// <returns>Whole MiB sufficient for the RGBA frame, at least 128 and at most the rounded managed-array ceiling.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension is not positive.</exception>
    /// <exception cref="NotSupportedException">The RGBA frame cannot fit in a managed array.</exception>
    /// <remarks>
    ///     Runs in O(1) time without allocating or acquiring ownership. This allocator-group allowance is separate
    ///     from <see cref="MaximumDecodedBytes" />, which bounds retained prefix, scratch and result RGBA storage;
    ///     neither value bounds total native codec or process memory.
    /// </remarks>
    internal static int AllocationLimitMegabytes(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / 4)
        {
            throw new NotSupportedException("Decoded image pixels exceed the managed array limit.");
        }

        const int bytesPerMebibyte = 1024 * 1024;
        return Math.Max(128, (int)((pixelCount * 4 + bytesPerMebibyte - 1) / bytesPerMebibyte));
    }
}
