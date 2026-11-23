// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>How a layer's markers are sized, labeled, gated by zoom and hit-tested; data only, no drawing code.</summary>
/// <remarks>
///     Sizes are device-independent pixels (DIPs); scales are DIPs per map unit, the unit of
///     <see cref="MapViewportState.Scale" />. Scale thresholds are exclusive: a feature applies only when the view scale
///     is strictly greater. Zoom-aware sizing grows a marker from <see cref="MinimumSizeFactor" /> at scale zero to full
///     size at <see cref="FullSizeScale" />. The hit radius follows the drawn size:
///     <c>max(MinimumHitRadius, HitRadius * factor, max(diameter, iconHeight) / 2)</c>, where the factor applies only to
///     zoom-aware styles. With the values of BMT's per-game marker metrics this reproduces their size and hit radius.
/// </remarks>
public sealed class MapMarkerStyle
{
    private readonly double _diameter = 8;
    private readonly double _disabledOpacity = .5;
    private readonly double _footprintMinimumScale = double.PositiveInfinity;
    private readonly double _footprintPadding;
    private readonly double? _fullSizeScale;
    private readonly double _hitRadius = 12;
    private readonly double _iconScale = 1;
    private readonly double _labelMinimumScale;
    private readonly int _maximumLabels = 256;
    private readonly double _minimumHitRadius = 12;
    private readonly double _minimumScale;
    private readonly double _minimumSizeFactor = 1;
    private readonly double _smallFootprintArea = double.PositiveInfinity;

    /// <summary>Gets the shared style with the documented default for every property.</summary>
    public static MapMarkerStyle Default { get; } = new();

    /// <summary>Gets the full-size dot or icon diameter in DIPs; default 8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double Diameter
    {
        get => _diameter;
        init => _diameter = Finite(value, nameof(Diameter));
    }

    /// <summary>Gets the icon height as a multiple of the diameter; default 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double IconScale
    {
        get => _iconScale;
        init => _iconScale = Finite(value, nameof(IconScale));
    }

    /// <summary>Gets the scale at which zoom-aware markers reach full size, or null for a constant size; default null.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive and finite.</exception>
    public double? FullSizeScale
    {
        get => _fullSizeScale;
        init => _fullSizeScale = value is not { } scale || (double.IsFinite(scale) && scale > 0)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(FullSizeScale));
    }

    /// <summary>Gets the size factor of a zoom-aware marker at scale zero; default 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not greater than zero and at most one.</exception>
    public double MinimumSizeFactor
    {
        get => _minimumSizeFactor;
        init => _minimumSizeFactor = double.IsFinite(value) && value > 0 && value <= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MinimumSizeFactor));
    }

    /// <summary>Gets the base hit radius in DIPs, scaled with zoom-aware markers; default 12.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double HitRadius
    {
        get => _hitRadius;
        init => _hitRadius = Finite(value, nameof(HitRadius));
    }

    /// <summary>
    ///     Gets the smallest hit radius in DIPs, also used for markers without a footprint while footprints apply;
    ///     default 12.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double MinimumHitRadius
    {
        get => _minimumHitRadius;
        init => _minimumHitRadius = Finite(value, nameof(MinimumHitRadius));
    }

    /// <summary>Gets the exclusive scale above which the layer's markers are drawn and hit-tested; default 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or NaN.</exception>
    public double MinimumScale
    {
        get => _minimumScale;
        init => _minimumScale = Threshold(value, nameof(MinimumScale));
    }

    /// <summary>
    ///     Gets the exclusive scale above which footprints are drawn and hit-tested instead of dots; default positive
    ///     infinity, which never uses footprints.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or NaN.</exception>
    public double FootprintMinimumScale
    {
        get => _footprintMinimumScale;
        init => _footprintMinimumScale = Threshold(value, nameof(FootprintMinimumScale));
    }

    /// <summary>Gets the padding in DIPs added to every footprint edge for hit testing; default 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double FootprintPadding
    {
        get => _footprintPadding;
        init => _footprintPadding = Finite(value, nameof(FootprintPadding));
    }

    /// <summary>
    ///     Gets the footprint area, in square map units, above which a marker ranks after every smaller hit;
    ///     default positive infinity, which ranks all markers alike.
    /// </summary>
    /// <remarks>Markers without a footprint are always small, so objects under a large footprint stay selectable.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or NaN.</exception>
    public double SmallFootprintArea
    {
        get => _smallFootprintArea;
        init => _smallFootprintArea = Threshold(value, nameof(SmallFootprintArea));
    }

    /// <summary>Gets the exclusive scale above which marker labels are drawn; default 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or NaN; positive infinity disables labels.</exception>
    public double LabelMinimumScale
    {
        get => _labelMinimumScale;
        init => _labelMinimumScale = Threshold(value, nameof(LabelMinimumScale));
    }

    /// <summary>Gets the most labels the layer draws in one frame; default 256.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaximumLabels
    {
        get => _maximumLabels;
        init => _maximumLabels = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(MaximumLabels));
    }

    /// <summary>Gets the opacity multiplier for disabled markers when a view shows them; default 0.5.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside zero to one.</exception>
    public double DisabledOpacity
    {
        get => _disabledOpacity;
        init => _disabledOpacity = double.IsFinite(value) && value >= 0 && value <= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(DisabledOpacity));
    }

    /// <summary>
    ///     Gets the hit priority; hits on a higher-priority layer rank before every hit on a lower one, and layers
    ///     of equal priority rank their hits together; default 0.
    /// </summary>
    public int HitPriority { get; init; }

    /// <summary>Gets whether the layer's markers can be hit at all; default true. Overlays drawn for context only set false.</summary>
    public bool Selectable { get; init; } = true;

    /// <summary>Resolves the zoom-aware size factor at a view scale.</summary>
    /// <param name="scale">Nonnegative finite DIPs per map unit.</param>
    /// <returns>One for constant-size styles; otherwise a factor from the minimum up to one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scale is negative or non-finite.</exception>
    public double ResolveSizeFactor(double scale)
    {
        if (!double.IsFinite(scale) || scale < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        if (FullSizeScale is not { } full)
        {
            return 1;
        }

        return MinimumSizeFactor + (1 - MinimumSizeFactor) * Math.Clamp(scale / full, 0, 1);
    }

    /// <summary>Resolves the drawn diameter in DIPs at a view scale.</summary>
    /// <param name="scale">Nonnegative finite DIPs per map unit.</param>
    /// <returns>The diameter times the size factor.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scale is negative or non-finite.</exception>
    public double ResolveDiameter(double scale)
    {
        return Diameter * ResolveSizeFactor(scale);
    }

    /// <summary>Resolves the hit radius in DIPs at a view scale.</summary>
    /// <param name="scale">Nonnegative finite DIPs per map unit.</param>
    /// <returns>The largest of the minimum radius, the (zoom-scaled) base radius and half the drawn size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scale is negative or non-finite.</exception>
    public double ResolveHitRadius(double scale)
    {
        var factor = ResolveSizeFactor(scale);
        var diameter = Diameter * factor;
        var scaledRadius = FullSizeScale is null ? HitRadius : HitRadius * factor;
        return Math.Max(MinimumHitRadius, Math.Max(scaledRadius, Math.Max(diameter, diameter * IconScale) * .5));
    }

    /// <summary>Admits a nonnegative finite size.</summary>
    /// <param name="value">The size.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static double Finite(double value, string name)
    {
        return double.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits a nonnegative threshold, allowing positive infinity to mean never.</summary>
    /// <param name="value">The threshold.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static double Threshold(double value, string name)
    {
        return !double.IsNaN(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name);
    }
}
