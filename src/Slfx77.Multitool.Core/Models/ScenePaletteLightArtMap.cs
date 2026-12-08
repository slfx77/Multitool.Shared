// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     A depth scale's art map: where, at full strength, a side wall drawn with one image reads that image so that the
///     wall shows the consumer's original art as the original screen drew it. The image is a tile flattened from a
///     side wall drawn in perspective, its columns spaced evenly in the logarithm of the distance from the point the
///     brick lines aim at and its rows by the slope from that point.
/// </summary>
/// <remarks>
///     <para>
///         The pixel stage reads, for a pixel of a face whose depth changes across the screen and whose image is
///         <see cref="ImageDigest" />, the screen position the full-strength scale draws its point at, in view
///         pixels: gx = <see cref="CenterX" /> + ShiftX + x s_h(D), gy = <see cref="CenterY" /> + ShiftY - y s_v(D).
///         On the right (x &gt;= 0) the sheet column is c = <see cref="SheetA" /> + <see cref="SheetB" /> gx; on the
///         left the same of 2 <see cref="MirrorX" /> - gx (the left wall the mirror image of the right about that
///         column, which need not be the view's middle: a screen whose last column is cut short mirrors about
///         another). With e = c - <see cref="PointX" /> and the distance d = <see cref="Direction" /> e, the
///         coordinate is u = ln(<see cref="DistanceNear" /> / d) / <see cref="PeriodLog" /> and
///         v = ((gy - <see cref="PointY" />) / e - <see cref="SlopeLow" />) /
///         (<see cref="SlopeHigh" /> - <see cref="SlopeLow" />), v by its repeat (a wall taller than the tile's
///         slopes reads the tile again above and below), for d above <see cref="MinimumDistance" />. At strength t
///         the pixel reads its ordinary coordinate moved t of the way towards that one (u by its nearest repeat).
///     </para>
///     <para>
///         Exact at full strength for the level, unturned camera and the walls beside the eye's row of cells; between
///         and elsewhere an approximation. Only the palette light route reads it.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightArtMap
{
    /// <summary>The words the art map adds after the depth scale's flag word.</summary>
    public const int WordCount = 14;

    /// <summary>
    ///     The least distance from the point the coordinate is read at; the pixel stage uses the same bound.
    /// </summary>
    public const float MinimumDistance = 1e-3f;

    /// <summary>Retains an art map.</summary>
    /// <param name="imageDigest">
    ///     The digest of the palette light image it applies to (a program's BaseImageDigest); the environment refuses a
    ///     digest it holds no image for.
    /// </param>
    /// <param name="centerX">The view's middle column in view pixels.</param>
    /// <param name="centerY">The view's middle row in view pixels.</param>
    /// <param name="sheetA">The right wall's sheet column at screen column 0.</param>
    /// <param name="sheetB">The right wall's sheet columns a screen column, 1 or -1.</param>
    /// <param name="pointX">The column the brick lines aim at.</param>
    /// <param name="pointY">The row the brick lines aim at.</param>
    /// <param name="direction">1 when the wall lies right of that point in the sheet, -1 when left.</param>
    /// <param name="distanceNear">The distance in columns from the point to the tile's first column, positive.</param>
    /// <param name="periodLog">The tile's length in log units, positive.</param>
    /// <param name="slopeLow">The slope of the tile's top row.</param>
    /// <param name="slopeHigh">The slope of the tile's bottom row, above the top's.</param>
    /// <param name="mirrorX">The screen column the left wall mirrors the right about, in view pixels.</param>
    /// <param name="viewWidth">The width of the original art window in pixels, positive and finite.</param>
    /// <param name="viewHeight">The height of the original art window in pixels, positive and finite.</param>
    /// <exception cref="ArgumentException">A value is out of range or not finite, or the digest is blank.</exception>
    public ScenePaletteLightArtMap(string imageDigest, float centerX, float centerY, float sheetA, float sheetB,
        float pointX, float pointY, float direction, float distanceNear, float periodLog, float slopeLow,
        float slopeHigh, float mirrorX, float viewWidth, float viewHeight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imageDigest);
        if (!float.IsFinite(viewWidth) || viewWidth <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(viewWidth));
        }
        if (!float.IsFinite(viewHeight) || viewHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(viewHeight));
        }

        float[] values =
        [
            centerX, centerY, sheetA, sheetB, pointX, pointY, direction, distanceNear, periodLog, slopeLow, slopeHigh,
            mirrorX
        ];
        if (values.Any(static value => !float.IsFinite(value)))
        {
            throw new ArgumentException("Every value of an art map is finite.", nameof(centerX));
        }

        if (sheetB is not (1f or -1f) || direction is not (1f or -1f))
        {
            throw new ArgumentException("The sheet step and the direction are 1 or -1.", nameof(sheetB));
        }

        if (distanceNear <= 0f || periodLog <= 0f || slopeHigh <= slopeLow)
        {
            throw new ArgumentException("The near distance and the length are positive and the slopes ascend.",
                nameof(distanceNear));
        }
        ImageDigest = imageDigest;
        CenterX = centerX;
        CenterY = centerY;
        SheetA = sheetA;
        SheetB = sheetB;
        PointX = pointX;
        PointY = pointY;
        Direction = direction;
        DistanceNear = distanceNear;
        PeriodLog = periodLog;
        SlopeLow = slopeLow;
        SlopeHigh = slopeHigh;
        MirrorX = mirrorX;
        ViewWidth = viewWidth;
        ViewHeight = viewHeight;
    }

    /// <summary>The digest of the image it applies to.</summary>
    public string ImageDigest { get; }

    /// <summary>The view's middle column in view pixels.</summary>
    public float CenterX { get; }

    /// <summary>The view's middle row in view pixels.</summary>
    public float CenterY { get; }

    /// <summary>The right wall's sheet column at screen column 0.</summary>
    public float SheetA { get; }

    /// <summary>The right wall's sheet columns a screen column.</summary>
    public float SheetB { get; }

    /// <summary>The column the brick lines aim at.</summary>
    public float PointX { get; }

    /// <summary>The row the brick lines aim at.</summary>
    public float PointY { get; }

    /// <summary>1 when the wall lies right of the point in the sheet, -1 when left.</summary>
    public float Direction { get; }

    /// <summary>The distance in columns from the point to the tile's first column.</summary>
    public float DistanceNear { get; }

    /// <summary>The tile's length in log units.</summary>
    public float PeriodLog { get; }

    /// <summary>The slope of the tile's top row.</summary>
    public float SlopeLow { get; }

    /// <summary>The slope of the tile's bottom row.</summary>
    public float SlopeHigh { get; }

    /// <summary>The screen column the left wall mirrors the right about, in view pixels.</summary>
    public float MirrorX { get; }

    /// <summary>The width of the original art window in pixels.</summary>
    public float ViewWidth { get; }

    /// <summary>The height of the original art window in pixels.</summary>
    public float ViewHeight { get; }

    /// <summary>Checks the half-open art window at the full-strength screen position, before mirroring.</summary>
    public bool InWindow(float gx, float gy) => gx >= 0f && gx < ViewWidth && gy >= 0f && gy < ViewHeight;

    /// <summary>The float32 words the pixel stage reads, in its order (<see cref="WordCount" /> words).</summary>
    /// <returns>The words.</returns>
    public float[] Words()
    {
        return
        [
            CenterX, CenterY, SheetA, SheetB, PointX, PointY, Direction, DistanceNear, PeriodLog, SlopeLow, SlopeHigh,
            MirrorX, ViewWidth, ViewHeight
        ];
    }

    /// <summary>The coordinate the art map gives a screen position (CPU reference of the pixel stage).</summary>
    /// <param name="gx">The screen column in view pixels.</param>
    /// <param name="gy">The screen row in view pixels.</param>
    /// <param name="left">Whether the point lies left of the eye.</param>
    /// <returns>
    ///     (u, v), v reduced to 0 to 1 by its repeat; null where the distance is not above
    ///     <see cref="MinimumDistance" />.
    /// </returns>
    public (float U, float V)? Coordinate(float gx, float gy, bool left)
    {
        var x = left ? 2f * MirrorX - gx : gx;
        var e = SheetA + SheetB * x - PointX;
        var d = Direction * e;
        if (d <= MinimumDistance)
        {
            return null;
        }

        var u = MathF.Log(DistanceNear / d) / PeriodLog;
        var slope = ((gy - PointY) / e - SlopeLow) / (SlopeHigh - SlopeLow);
        var v = slope - MathF.Floor(slope);
        return (u, v);
    }

    /// <summary>Writes the canonical serialization.</summary>
    /// <param name="writer">The writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.WriteString(ImageDigest);
        foreach (var value in Words())
        {
            writer.WriteSingle(value);
        }
    }
}
