// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Connects one immutable image footprint to its original selectable occurrence.</summary>
/// <remarks>
///     Repeated artwork can share one compact coverage mask while retaining distinct targets.
///     Bounds map the complete, unrotated source image to map coordinates; clipping belongs to the provider.
///     Producers with rotation, filtering, masks or other alpha changes must supply the resulting raster
///     footprint or explicitly omit coverage rather than claim exact source-pixel evidence.
/// </remarks>
public sealed class MapRasterInspectionPlacement
{
    /// <summary>Retains copied placement values and an optional immutable alpha mask without retaining RGBA pixels.</summary>
    /// <param name="target">The original source and placement identity.</param>
    /// <param name="layerId">The exact visibility-layer identifier supplied by the map document.</param>
    /// <param name="bounds">The complete image footprint, before room or viewport clipping.</param>
    /// <param name="coverage">Shared immutable source-pixel evidence, or null for an explicit bounds fallback.</param>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="ArgumentException">The layer identifier is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The footprint is uninitialized.</exception>
    public MapRasterInspectionPlacement(InspectionTarget target, string layerId, MapRectangle bounds,
        MapRasterCoverage? coverage = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(layerId);
        MapValidation.Rectangle(bounds, nameof(bounds));
        Target = target;
        LayerId = layerId;
        Bounds = bounds;
        Coverage = coverage;
    }

    /// <summary>Gets the original occurrence, independent of art names and drawing order.</summary>
    public InspectionTarget Target { get; }

    /// <summary>Gets the document layer controlling this placement's visibility.</summary>
    public string LayerId { get; }

    /// <summary>Gets the complete image footprint, preserving the coordinates of clipped source pixels.</summary>
    public MapRectangle Bounds { get; }

    /// <summary>Gets immutable alpha evidence, or null when only conservative bounds are available.</summary>
    public MapRasterCoverage? Coverage { get; }
}
