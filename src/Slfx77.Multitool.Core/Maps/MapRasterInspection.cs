// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Picks visible source pixels from a retained, axis-aligned painter-order raster composition.</summary>
/// <remarks>
///     Only nonzero alpha contributes. Fully opaque exact samples stop the scan; translucent
///     samples remain independently selectable in front-to-back order. This is source-pixel evidence,
///     not a claim of the native display's filtered/subpixel coverage or color quantization. Missing
///     coverage and screen-padded hits are explicitly bounds fallbacks and never occlude later hits.
///     The caller keeps descriptions and source lifetime; the existing selection controller rejects stale domains.
/// </remarks>
public sealed class MapRasterInspection : IInspectionProvider<MapInspectionContext>
{
    /// <summary>The existing native map selection limit, bounding result and duplicate-tracking storage.</summary>
    public const int MaximumResults = 64;

    /// <summary>Maximum retained unique two-bit coverage bytes, corresponding to the map's RGBA budget.</summary>
    public const long MaximumCoverageBytes = MapLimits.MaximumRasterBytes / 16;

    private readonly MapRectangle _clip;
    private readonly MapRasterInspectionPlacement[] _placements;

    /// <summary>Copies drawing order while retaining immutable masks shared by repeated art occurrences.</summary>
    /// <param name="domain">The original source generation and occurrence mapping used by every placement.</param>
    /// <param name="clip">The visible composition rectangle; its right and bottom edges are half-open for picking.</param>
    /// <param name="placements">Placements in back-to-front drawing order, not sorted by names or labels.</param>
    /// <param name="maximumCoverageBytes">The retained unique mask budget, from zero to the map-wide maximum.</param>
    /// <param name="cancellationToken">Cancels bounded collection validation and copying.</param>
    /// <exception cref="ArgumentNullException">The domain or placement collection is null.</exception>
    /// <exception cref="ArgumentException">A placement is null or belongs to another occurrence domain.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The clip is uninitialized, or raster count or unique coverage exceeds map
    ///     limits.
    /// </exception>
    /// <exception cref="OperationCanceledException">Construction is canceled.</exception>
    public MapRasterInspection(InspectionDomain domain, MapRectangle clip,
        IReadOnlyList<MapRasterInspectionPlacement> placements, long maximumCoverageBytes = MaximumCoverageBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(placements);
        MapValidation.Rectangle(clip, nameof(clip));
        cancellationToken.ThrowIfCancellationRequested();
        if (maximumCoverageBytes is < 0 or > MaximumCoverageBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumCoverageBytes));
        }

        if (placements.Count > MapLimits.MaximumRasters)
        {
            throw new ArgumentOutOfRangeException(nameof(placements));
        }

        _placements = new MapRasterInspectionPlacement[placements.Count];
        var masks = new HashSet<MapRasterCoverage>(ReferenceEqualityComparer.Instance);
        long coverageBytes = 0;
        for (var index = 0; index < _placements.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var placement = placements[index];
            if (placement is null || !ReferenceEquals(placement.Target.Domain, domain))
            {
                throw new ArgumentException("Every raster placement must belong to the supplied inspection domain.",
                    nameof(placements));
            }

            if (placement.Coverage is { } coverage && masks.Add(coverage))
            {
                coverageBytes += coverage.StorageBytes;
                if (coverageBytes > maximumCoverageBytes)
                {
                    throw new ArgumentOutOfRangeException(nameof(placements),
                        "Unique raster coverage exceeds the map byte budget.");
                }
            }

            _placements[index] = placement;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Domain = domain;
        _clip = clip;
    }

    /// <summary>Gets the exact retained source generation and occurrence mapping.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Returns visible contributors in front-to-back order, stopping at an exact opaque source pixel.</summary>
    /// <param name="context">The map point, fallback padding and copied visibility choices.</param>
    /// <param name="cancellationToken">Cancels before and throughout the placement scan.</param>
    /// <returns>At most 64 distinct targets, with exact raster evidence distinguished from bounds fallbacks.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    /// <exception cref="OperationCanceledException">The query or source lifetime is canceled.</exception>
    /// <remarks>
    ///     Tolerance does not search through transparent holes. A padded hit outside a footprint
    ///     samples its nearest clipped edge pixel, and is still reported as Bounds. Hidden layers and
    ///     fully clipped placements neither contribute hits nor block objects behind them.
    /// </remarks>
    public IReadOnlyList<InspectionResult> Query(MapInspectionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Contains(_clip, context.Point))
        {
            return [];
        }

        var results = new List<InspectionResult>();
        var positions = new Dictionary<InspectionTarget, int>();
        for (var index = _placements.Length - 1; index >= 0 && results.Count < MaximumResults; index--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var placement = _placements[index];
            if (!context.VisibleLayers.Contains(placement.LayerId) || Clip(placement.Bounds) is not { } visible ||
                !ContainsPadded(visible, context.Point, context.Tolerance))
            {
                continue;
            }

            var exact = Contains(visible, context.Point);
            var coverage = placement.Coverage;
            var pixel = coverage is null
                ? RasterPixelCoverage.Translucent
                : Sample(coverage, placement.Bounds, visible, context.Point);
            if (pixel == RasterPixelCoverage.Transparent)
            {
                continue;
            }

            var kind = coverage is not null && exact ? InspectionHitKind.RasterPixel : InspectionHitKind.Bounds;
            if (positions.TryGetValue(placement.Target, out var position))
            {
                if (kind == InspectionHitKind.RasterPixel && results[position].Kind == InspectionHitKind.Bounds)
                {
                    results[position] = new InspectionResult(placement.Target, kind);
                }
            }
            else
            {
                positions.Add(placement.Target, results.Count);
                results.Add(new InspectionResult(placement.Target, kind));
            }

            if (kind == InspectionHitKind.RasterPixel && pixel == RasterPixelCoverage.Opaque)
            {
                break;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return results.AsReadOnly();
    }

    /// <summary>Intersects the original image footprint with the composition without changing source-pixel mapping.</summary>
    /// <param name="bounds">The full authored image footprint.</param>
    /// <returns>The nonempty visible rectangle, or null for fully clipped art.</returns>
    private MapRectangle? Clip(MapRectangle bounds)
    {
        var left = Math.Max(bounds.X, _clip.X);
        var top = Math.Max(bounds.Y, _clip.Y);
        var right = Math.Min(bounds.Right, _clip.Right);
        var bottom = Math.Min(bounds.Bottom, _clip.Bottom);
        return right > left && bottom > top ? new MapRectangle(left, top, right - left, bottom - top) : null;
    }

    /// <summary>Maps a point or nearest padded edge into the original top-left source pixel.</summary>
    /// <param name="coverage">The immutable mask.</param>
    /// <param name="bounds">The full image footprint before clipping.</param>
    /// <param name="visible">The nonempty clipped rectangle.</param>
    /// <param name="point">The query point, possibly inside padding.</param>
    /// <returns>The source alpha classification without native filtering or color inference.</returns>
    private static RasterPixelCoverage Sample(MapRasterCoverage coverage, MapRectangle bounds,
        MapRectangle visible, MapPoint point)
    {
        var x = Math.Clamp(point.X, visible.X, Math.BitDecrement(visible.Right));
        var y = Math.Clamp(point.Y, visible.Y, Math.BitDecrement(visible.Bottom));
        var column = Math.Clamp((int)((x - bounds.X) / bounds.Width * coverage.Width), 0, coverage.Width - 1);
        var row = Math.Clamp((int)((y - bounds.Y) / bounds.Height * coverage.Height), 0, coverage.Height - 1);
        return coverage.GetPixel(column, row);
    }

    /// <summary>Tests half-open image edges without admitting pixels outside the composition.</summary>
    /// <param name="bounds">The nonempty rectangle.</param>
    /// <param name="point">The finite point.</param>
    /// <returns>Whether the point belongs to the footprint.</returns>
    private static bool Contains(MapRectangle bounds, MapPoint point)
    {
        return point.X >= bounds.X && point.Y >= bounds.Y && point.X < bounds.Right && point.Y < bounds.Bottom;
    }

    /// <summary>Applies finite map-unit padding without using it as opaque-pixel evidence.</summary>
    /// <param name="bounds">The clipped rectangle.</param>
    /// <param name="point">The finite point.</param>
    /// <param name="tolerance">Nonnegative map-space padding.</param>
    /// <returns>Whether the point belongs to the padded footprint.</returns>
    private static bool ContainsPadded(MapRectangle bounds, MapPoint point, double tolerance)
    {
        return point.X >= bounds.X - tolerance && point.Y >= bounds.Y - tolerance &&
               point.X < bounds.Right + tolerance && point.Y < bounds.Bottom + tolerance;
    }
}
