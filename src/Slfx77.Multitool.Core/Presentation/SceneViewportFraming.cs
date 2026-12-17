// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A centered, contained pixel rectangle within an unchanged native render surface.</summary>
/// <remarks>
///     Resolve creates a usable value; the default value has no surface and admits no input.
///     The limited axis is rounded down, with a minimum of one pixel. An odd remainder leaves the extra bar pixel
///     on the right or bottom. The camera uses the resulting pixel aspect, not the unrounded preferred ratio.
///     This value defines framing and input coordinates; the renderer owns clearing the surrounding bars.
/// </remarks>
public readonly record struct SceneViewportFraming
{
    /// <summary>Retains a validated surface and its contained integer content rectangle.</summary>
    private SceneViewportFraming(uint surfaceWidth, uint surfaceHeight, int width, int height)
    {
        SurfaceWidth = surfaceWidth;
        SurfaceHeight = surfaceHeight;
        Width = width;
        Height = height;
        X = ((int)surfaceWidth - width) / 2;
        Y = ((int)surfaceHeight - height) / 2;
    }

    /// <summary>Gets the content's left pixel boundary.</summary>
    public int X { get; }

    /// <summary>Gets the content's top pixel boundary.</summary>
    public int Y { get; }

    /// <summary>Gets the content width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the content height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the unchanged full surface width in pixels.</summary>
    public uint SurfaceWidth { get; }

    /// <summary>Gets the unchanged full surface height in pixels.</summary>
    public uint SurfaceHeight { get; }

    /// <summary>Gets the resolved content width divided by height; undefined for the default value.</summary>
    public float AspectRatio => Width / (float)Height;

    /// <summary>Gets whether valid content fills the entire surface without bars.</summary>
    public bool IsFullSurface => Width > 0 && Height > 0 && Width == SurfaceWidth && Height == SurfaceHeight;

    /// <summary>Contains an optional source aspect without cropping or changing the allocated surface dimensions.</summary>
    /// <param name="surfaceWidth">Physical width from one through 16,384 pixels.</param>
    /// <param name="surfaceHeight">Physical height from one through 16,384 pixels.</param>
    /// <param name="preferredAspectRatio">Finite positive source width divided by height, or null for the full surface.</param>
    /// <returns>A centered integer rectangle with at least one pixel on each axis.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or supplied aspect is outside its domain.</exception>
    public static SceneViewportFraming Resolve(uint surfaceWidth, uint surfaceHeight,
        double? preferredAspectRatio = null)
    {
        if (surfaceWidth is 0 or > SceneCaptureState.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(surfaceWidth));
        }

        if (surfaceHeight is 0 or > SceneCaptureState.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(surfaceHeight));
        }

        ValidateAspectRatio(preferredAspectRatio);
        var width = (int)surfaceWidth;
        var height = (int)surfaceHeight;
        if (preferredAspectRatio is { } ratio)
        {
            // Each branch evaluates only the bounded quotient/product. Even the smallest/largest finite double
            // cannot overflow the intermediate; subpixel extents deliberately resolve to one physical pixel.
            var surfaceAspect = surfaceWidth / (double)surfaceHeight;
            if (ratio > surfaceAspect)
            {
                height = (int)Math.Max(1, Math.Floor(surfaceWidth / ratio));
            }
            else if (ratio < surfaceAspect)
            {
                width = (int)Math.Max(1, Math.Floor(surfaceHeight * ratio));
            }
        }

        return new SceneViewportFraming(surfaceWidth, surfaceHeight, width, height);
    }

    /// <summary>Validates the optional source width/height ratio without imposing a viewport-dependent range.</summary>
    /// <param name="preferredAspectRatio">Null, or a finite strictly positive ratio.</param>
    /// <exception cref="ArgumentOutOfRangeException">The supplied ratio is nonfinite, zero or negative.</exception>
    public static void ValidateAspectRatio(double? preferredAspectRatio)
    {
        if (preferredAspectRatio is { } ratio && (!double.IsFinite(ratio) || ratio <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(preferredAspectRatio));
        }
    }

    /// <summary>Tests a surface-pixel coordinate against the drawn content, excluding its bars.</summary>
    /// <param name="pixelX">Horizontal coordinate measured from the full surface's left edge.</param>
    /// <param name="pixelY">Vertical coordinate measured from the full surface's top edge.</param>
    /// <returns>False for invalid/default framing, nonfinite coordinates, outside coordinates or bars.</returns>
    /// <remarks>
    ///     Left/top edges belong to content. Internal right/bottom edges belong to the adjacent bar.
    ///     An edge coincident with the outer surface remains inclusive, preserving legacy normalized coordinates of one.
    /// </remarks>
    public bool Contains(double pixelX, double pixelY)
    {
        if (Width <= 0 || Height <= 0 || !double.IsFinite(pixelX) || !double.IsFinite(pixelY) ||
            pixelX < X || pixelY < Y)
        {
            return false;
        }

        var right = X + Width;
        var bottom = Y + Height;
        return (pixelX < right || (right == SurfaceWidth && pixelX == right)) &&
               (pixelY < bottom || (bottom == SurfaceHeight && pixelY == bottom));
    }

    /// <summary>Maps panel-relative DIPs to a physical pixel in the complete surface, refusing input over a bar.</summary>
    /// <param name="x">Horizontal coordinate in the supplied layout's units.</param>
    /// <param name="y">Vertical coordinate in the supplied layout's units.</param>
    /// <param name="layoutWidth">Finite positive full layout width in DIPs.</param>
    /// <param name="layoutHeight">Finite positive full layout height in DIPs.</param>
    /// <param name="column">Full-surface pixel column on success, otherwise minus one.</param>
    /// <param name="row">Full-surface pixel row on success, otherwise minus one.</param>
    /// <returns>Whether the point belongs to a content pixel in valid framing and layout.</returns>
    /// <remarks>
    ///     Only an accepted outer boundary maps to the last pixel; content offsets and derivative-quad parity remain
    ///     intact.
    /// </remarks>
    public bool TryGetPixel(double x, double y, double layoutWidth, double layoutHeight, out int column, out int row)
    {
        column = row = -1;
        if (!double.IsFinite(layoutWidth) || !double.IsFinite(layoutHeight) || layoutWidth <= 0 || layoutHeight <= 0 ||
            !double.IsFinite(x) || !double.IsFinite(y) || x < 0 || y < 0 || x > layoutWidth || y > layoutHeight)
        {
            return false;
        }

        var pixelX = x / layoutWidth * SurfaceWidth;
        var pixelY = y / layoutHeight * SurfaceHeight;
        if (!Contains(pixelX, pixelY))
        {
            return false;
        }

        column = Math.Min((int)pixelX, (int)SurfaceWidth - 1);
        row = Math.Min((int)pixelY, (int)SurfaceHeight - 1);
        return true;
    }

    /// <summary>Maps full-surface normalized input into content coordinates, refusing input over a bar.</summary>
    /// <param name="surfaceNormalized">Full-surface position, with zero at top-left and one at bottom-right.</param>
    /// <param name="contentNormalized">Content-relative position on success, otherwise zero.</param>
    /// <returns>Whether the position belongs to the content rectangle.</returns>
    /// <remarks>Full-surface framing returns the exact input components without extra floating-point arithmetic.</remarks>
    public bool TryNormalize(Vector2 surfaceNormalized, out Vector2 contentNormalized)
    {
        contentNormalized = default;
        var pixelX = (double)surfaceNormalized.X * SurfaceWidth;
        var pixelY = (double)surfaceNormalized.Y * SurfaceHeight;
        if (!Contains(pixelX, pixelY))
        {
            return false;
        }

        contentNormalized = IsFullSurface
            ? surfaceNormalized
            : new Vector2((float)((pixelX - X) / Width), (float)((pixelY - Y) / Height));
        return true;
    }
}
