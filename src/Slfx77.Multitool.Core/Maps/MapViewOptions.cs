// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Navigation, drawing and interaction policy of one map view; immutable, copied with <c>with</c>.</summary>
/// <remarks>
///     Sizes and distances are device-independent pixels (DIPs); scales are DIPs per map unit, the unit of
///     <see cref="MapViewportState.Scale" />. Colors are straight-alpha RGBA with components between zero and one.
///     <see cref="Default" /> reproduces the shared map preview exactly as it behaved before these options existed, so
///     existing hosts see no change. <see cref="WorldMap" /> reproduces Bethesda Multitool's World tab: wheel zoom of
///     1.15 per event clamped to 0.001 to 50, panning with any button, 22 DIPs per 33 ms keyboard tick, a solid
///     (20, 20, 25) canvas, cyan selection and yellow hover outlines, hover queries and the legend overlay.
/// </remarks>
public sealed record MapViewOptions
{
    private readonly MapBackgroundMode _background = MapBackgroundMode.Checkerboard;
    private readonly Vector4 _backgroundColor = Rgb(20, 20, 25);
    private readonly double _buttonZoomFactor = 1.2;
    private readonly double _dragThreshold = 3;
    private readonly double _fitMargin = .9;
    private readonly double _hitTolerance = 6;
    private readonly Vector4 _hoverColor = Rgb(255, 255, 0);
    private readonly double _hoverFallbackRadius = 12;
    private readonly double _hoverStroke = 3;
    private readonly TimeSpan _keyboardPanInterval = TimeSpan.FromMilliseconds(16);
    private readonly double _keyboardPanSpeed = 360;
    private readonly Vector4 _markerLabelColor = Vector4.One;
    private readonly double _maximumScale = MapViewportState.MaxScale;
    private readonly double _minimumScale = MapViewportState.MinScale;
    private readonly MapPanButtons _panButtons = MapPanButtons.Left | MapPanButtons.Middle;
    private readonly Vector4 _selectionColor = Rgb(255, 203, 77);
    private readonly double _selectionFallbackRadius = 14;
    private readonly double _selectionStroke = 2;
    private readonly Vector4 _selectionUnderlayColor = Rgb(0, 0, 0);
    private readonly double _selectionUnderlayStroke = 4;
    private readonly double _wheelFactor = 1.2;
    private readonly MapWheelZoomMode _wheelMode = MapWheelZoomMode.PerDetent;

    /// <summary>Gets the shared map preview's original policy, used by hosts that set no options.</summary>
    public static MapViewOptions Default { get; } = new();

    /// <summary>Gets the policy of Bethesda Multitool's World tab, for world viewers.</summary>
    public static MapViewOptions WorldMap { get; } = new()
    {
        MinimumScale = .001,
        MaximumScale = 50,
        WheelMode = MapWheelZoomMode.PerEvent,
        WheelFactor = 1.15,
        PanButtons = MapPanButtons.Any,
        KeyboardPanSpeed = 22 / .033,
        KeyboardPanInterval = TimeSpan.FromMilliseconds(33),
        Background = MapBackgroundMode.Solid,
        SelectionColor = Rgb(0, 200, 255),
        SelectionStroke = 4,
        SelectionUnderlayStroke = 0,
        QueryOnHover = true,
        ShowLegendOverlay = true
    };

    /// <summary>Gets the smallest scale the view zooms to; default <see cref="MapViewportState.MinScale" />.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the viewport's admitted scale range.</exception>
    public double MinimumScale
    {
        get => _minimumScale;
        init => _minimumScale = Scale(value, nameof(MinimumScale));
    }

    /// <summary>Gets the largest scale the view zooms to; default <see cref="MapViewportState.MaxScale" />.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the viewport's admitted scale range.</exception>
    public double MaximumScale
    {
        get => _maximumScale;
        init => _maximumScale = Scale(value, nameof(MaximumScale));
    }

    /// <summary>Gets the fraction of the viewport a fitted area fills; default 0.9.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not greater than zero and at most one.</exception>
    public double FitMargin
    {
        get => _fitMargin;
        init => _fitMargin = double.IsFinite(value) && value > 0 && value <= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(FitMargin));
    }

    /// <summary>Gets how a wheel event becomes a zoom factor; default <see cref="MapWheelZoomMode.PerDetent" />.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    public MapWheelZoomMode WheelMode
    {
        get => _wheelMode;
        init => _wheelMode = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(WheelMode));
    }

    /// <summary>Gets the zoom factor of one wheel detent or event; default 1.2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite and greater than one.</exception>
    public double WheelFactor
    {
        get => _wheelFactor;
        init => _wheelFactor = Factor(value, nameof(WheelFactor));
    }

    /// <summary>Gets the zoom factor of the zoom buttons and the plus and minus keys; default 1.2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite and greater than one.</exception>
    public double ButtonZoomFactor
    {
        get => _buttonZoomFactor;
        init => _buttonZoomFactor = Factor(value, nameof(ButtonZoomFactor));
    }

    /// <summary>Gets the pointer buttons that pan when dragged; default left and middle.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value sets an undefined bit.</exception>
    public MapPanButtons PanButtons
    {
        get => _panButtons;
        init => _panButtons = (value & ~MapPanButtons.Any) == 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(PanButtons));
    }

    /// <summary>Gets the pointer travel in DIPs that turns a press into a drag instead of a click; default 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double DragThreshold
    {
        get => _dragThreshold;
        init => _dragThreshold = Nonnegative(value, nameof(DragThreshold));
    }

    /// <summary>Gets the keyboard pan speed in DIPs per second; default 360.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double KeyboardPanSpeed
    {
        get => _keyboardPanSpeed;
        init => _keyboardPanSpeed = Nonnegative(value, nameof(KeyboardPanSpeed));
    }

    /// <summary>Gets the keyboard pan timer interval; default 16 milliseconds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The interval is not positive or exceeds one second.</exception>
    public TimeSpan KeyboardPanInterval
    {
        get => _keyboardPanInterval;
        init => _keyboardPanInterval = value > TimeSpan.Zero && value <= TimeSpan.FromSeconds(1)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(KeyboardPanInterval));
    }

    /// <summary>Gets what the view draws behind its layers; default <see cref="MapBackgroundMode.Checkerboard" />.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    public MapBackgroundMode Background
    {
        get => _background;
        init => _background = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Background));
    }

    /// <summary>Gets the solid background color; default (20, 20, 25), the World tab's canvas color.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside zero to one or non-finite.</exception>
    public Vector4 BackgroundColor
    {
        get => _backgroundColor;
        init => _backgroundColor = Color(value, nameof(BackgroundColor));
    }

    /// <summary>Gets the selection outline color; default amber (255, 203, 77).</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside zero to one or non-finite.</exception>
    public Vector4 SelectionColor
    {
        get => _selectionColor;
        init => _selectionColor = Color(value, nameof(SelectionColor));
    }

    /// <summary>Gets the selection outline width in DIPs; default 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double SelectionStroke
    {
        get => _selectionStroke;
        init => _selectionStroke = Nonnegative(value, nameof(SelectionStroke));
    }

    /// <summary>Gets the color of the outline drawn under the selection outline; default black.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside zero to one or non-finite.</exception>
    public Vector4 SelectionUnderlayColor
    {
        get => _selectionUnderlayColor;
        init => _selectionUnderlayColor = Color(value, nameof(SelectionUnderlayColor));
    }

    /// <summary>Gets the width in DIPs of the outline drawn under the selection outline; default 4, zero for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double SelectionUnderlayStroke
    {
        get => _selectionUnderlayStroke;
        init => _selectionUnderlayStroke = Nonnegative(value, nameof(SelectionUnderlayStroke));
    }

    /// <summary>
    ///     Gets the radius in DIPs of the circle outlining a selected marker without a footprint on a layer that uses
    ///     footprints; default 14.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double SelectionFallbackRadius
    {
        get => _selectionFallbackRadius;
        init => _selectionFallbackRadius = Nonnegative(value, nameof(SelectionFallbackRadius));
    }

    /// <summary>Gets the hover outline color; default yellow.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside zero to one or non-finite.</exception>
    public Vector4 HoverColor
    {
        get => _hoverColor;
        init => _hoverColor = Color(value, nameof(HoverColor));
    }

    /// <summary>Gets the hover outline width in DIPs; default 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double HoverStroke
    {
        get => _hoverStroke;
        init => _hoverStroke = Nonnegative(value, nameof(HoverStroke));
    }

    /// <summary>
    ///     Gets the radius in DIPs of the circle outlining a hovered marker without a footprint on a layer that uses
    ///     footprints; default 12.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double HoverFallbackRadius
    {
        get => _hoverFallbackRadius;
        init => _hoverFallbackRadius = Nonnegative(value, nameof(HoverFallbackRadius));
    }

    /// <summary>Gets the marker label text color; default white. World viewers may tint it to their background scheme.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is outside zero to one or non-finite.</exception>
    public Vector4 MarkerLabelColor
    {
        get => _markerLabelColor;
        init => _markerLabelColor = Color(value, nameof(MarkerLabelColor));
    }

    /// <summary>Gets whether pointer movement queries the inspection provider for hover feedback; default false.</summary>
    public bool QueryOnHover { get; init; }

    /// <summary>Gets whether the view shows its legend over the bottom-left corner of the map; default false.</summary>
    public bool ShowLegendOverlay { get; init; }

    /// <summary>
    ///     Gets the click and hover tolerance in DIPs passed to inspection providers; default 6. Marker layers use
    ///     their own style radii above it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or non-finite.</exception>
    public double HitTolerance
    {
        get => _hitTolerance;
        init => _hitTolerance = Nonnegative(value, nameof(HitTolerance));
    }

    /// <summary>Clamps a scale to <see cref="MinimumScale" /> and <see cref="MaximumScale" />.</summary>
    /// <param name="scale">A finite scale.</param>
    /// <returns>The clamped scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not finite.</exception>
    /// <exception cref="InvalidOperationException">The minimum scale exceeds the maximum scale.</exception>
    public double ClampScale(double scale)
    {
        if (!double.IsFinite(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        if (MinimumScale > MaximumScale)
        {
            throw new InvalidOperationException("The minimum map scale exceeds the maximum map scale.");
        }

        return Math.Clamp(scale, MinimumScale, MaximumScale);
    }

    /// <summary>Converts one wheel event's delta into a zoom factor under <see cref="WheelMode" />.</summary>
    /// <param name="delta">The event's wheel delta; 120 is one detent.</param>
    /// <returns>
    ///     <see cref="WheelFactor" /> raised to delta / 120 per detent; per event, the factor for a positive delta and
    ///     its reciprocal otherwise, as the World tab treats every non-positive delta as zooming out.
    /// </returns>
    public double ResolveWheelFactor(int delta)
    {
        if (WheelMode == MapWheelZoomMode.PerDetent)
        {
            return Math.Pow(WheelFactor, delta / 120.0);
        }

        return delta > 0 ? WheelFactor : 1 / WheelFactor;
    }

    /// <summary>Converts 8-bit channels into an opaque normalized color.</summary>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <returns>The normalized color.</returns>
    private static Vector4 Rgb(byte red, byte green, byte blue)
    {
        return new Vector4(red / 255f, green / 255f, blue / 255f, 1);
    }

    /// <summary>Admits a scale inside the viewport's own range.</summary>
    /// <param name="value">The scale.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static double Scale(double value, string name)
    {
        return double.IsFinite(value) && value >= MapViewportState.MinScale && value <= MapViewportState.MaxScale
            ? value
            : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits a finite zoom factor greater than one.</summary>
    /// <param name="value">The factor.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static double Factor(double value, string name)
    {
        return double.IsFinite(value) && value > 1 ? value : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits a nonnegative finite size.</summary>
    /// <param name="value">The size.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static double Nonnegative(double value, string name)
    {
        return double.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Admits a normalized straight-alpha color.</summary>
    /// <param name="value">The color.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The unchanged value.</returns>
    private static Vector4 Color(Vector4 value, string name)
    {
        MapValidation.Color(value, name);
        return value;
    }
}
