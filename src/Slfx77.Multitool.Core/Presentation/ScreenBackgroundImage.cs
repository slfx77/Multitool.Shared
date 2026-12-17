// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>The size and content key of the image a screen background source describes for one frame.</summary>
/// <remarks>
///     A renderer refills the image only when the size or <see cref="ContentKey" /> differs from the image it uploaded
///     last, so a source must change the key whenever the pixels change at the same size. <c>default</c> is not a valid
///     image (zero by zero); renderers refuse it.
/// </remarks>
public readonly record struct ScreenBackgroundImage
{
    /// <summary>The largest image width or height in texels.</summary>
    /// <remarks>
    ///     A larger viewport is drawn from a smaller image through <see cref="ScreenBackgroundSampling.SourceIndex" />.
    /// </remarks>
    public const int MaximumDimension = 4096;

    /// <summary>Validates and retains one image description.</summary>
    /// <param name="width">The image width in texels, 1 to <see cref="MaximumDimension" />.</param>
    /// <param name="height">The image height in texels, 1 to <see cref="MaximumDimension" />.</param>
    /// <param name="contentKey">The source's key for the pixels at this size; any value, compared exactly.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is outside its range.</exception>
    public ScreenBackgroundImage(int width, int height, ulong contentKey)
    {
        if (width is < 1 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is < 1 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Width = width;
        Height = height;
        ContentKey = contentKey;
    }

    /// <summary>Gets the image width in texels.</summary>
    public int Width { get; }

    /// <summary>Gets the image height in texels.</summary>
    public int Height { get; }

    /// <summary>Gets the source's key for the pixels at this size.</summary>
    public ulong ContentKey { get; }

    /// <summary>Gets whether both sizes lie within 1 to <see cref="MaximumDimension" />; false for <c>default</c>.</summary>
    public bool IsValid => Width is >= 1 and <= MaximumDimension && Height is >= 1 and <= MaximumDimension;
}
