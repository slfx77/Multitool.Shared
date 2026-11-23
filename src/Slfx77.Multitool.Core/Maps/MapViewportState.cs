namespace Slfx77.Multitool.Core.Maps;

/// <summary>An immutable centered map viewport; scale is device-independent pixels per map unit.</summary>
/// <remarks>Uses Bethesda's cursor-anchored zoom and center-preserving resize behavior without game coordinates.</remarks>
public sealed class MapViewportState
{
    /// <summary>Smallest admitted number of device-independent pixels per map unit.</summary>
    public const double MinScale = .000001;

    /// <summary>Largest admitted number of device-independent pixels per map unit.</summary>
    public const double MaxScale = 1_000_000;

    /// <summary>Retains a finite center, admitted scale, and positive viewport dimensions.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A position, scale, or viewport dimension is invalid.</exception>
    public MapViewportState(MapPoint center, double scale, double viewportWidth, double viewportHeight)
    {
        MapValidation.Point(center, nameof(center));
        if (!double.IsFinite(scale) || scale < MinScale || scale > MaxScale)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        RequireSize(viewportWidth, viewportHeight);
        Center = center;
        Scale = scale;
        ViewportWidth = viewportWidth;
        ViewportHeight = viewportHeight;
    }

    /// <summary>Gets the document point at the viewport center.</summary>
    public MapPoint Center { get; }

    /// <summary>Gets device-independent pixels per map unit.</summary>
    public double Scale { get; }

    /// <summary>Gets the viewport width in device-independent pixels.</summary>
    public double ViewportWidth { get; }

    /// <summary>Gets the viewport height in device-independent pixels.</summary>
    public double ViewportHeight { get; }

    /// <summary>Centers bounds within the requested viewport and clamps the fitted scale.</summary>
    /// <param name="bounds">Positive document bounds.</param>
    /// <param name="width">Positive viewport width in device-independent pixels.</param>
    /// <param name="height">Positive viewport height in device-independent pixels.</param>
    /// <param name="margin">Fraction of the viewport used by the fitted bounds, greater than zero and at most one.</param>
    /// <returns>The fitted viewport; scale limits may prevent fitting extreme extents.</returns>
    public static MapViewportState Fit(MapRectangle bounds, double width, double height, double margin = .9)
    {
        MapValidation.Rectangle(bounds, nameof(bounds));
        RequireSize(width, height);
        if (!double.IsFinite(margin) || margin <= 0 || margin > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(margin));
        }

        var scale = Math.Clamp(Math.Min(width / bounds.Width, height / bounds.Height) * margin, MinScale, MaxScale);
        return new MapViewportState(bounds.Center, scale, width, height);
    }

    /// <summary>Transforms a document point into screen coordinates, rejecting overflow.</summary>
    public MapPoint ToScreen(MapPoint point)
    {
        MapValidation.Point(point, nameof(point));
        var result = new MapPoint((point.X - Center.X) * Scale + ViewportWidth * .5,
            (point.Y - Center.Y) * Scale + ViewportHeight * .5);
        MapValidation.Point(result, nameof(point));
        return result;
    }

    /// <summary>Transforms a screen position into document coordinates, rejecting overflow.</summary>
    public MapPoint ToMap(MapPoint point)
    {
        MapValidation.Point(point, nameof(point));
        var result = new MapPoint((point.X - ViewportWidth * .5) / Scale + Center.X,
            (point.Y - ViewportHeight * .5) / Scale + Center.Y);
        MapValidation.Point(result, nameof(point));
        return result;
    }

    /// <summary>Moves the displayed content by a screen-space displacement without changing zoom.</summary>
    public MapViewportState Pan(double dx, double dy)
    {
        MapValidation.Point(new MapPoint(dx, dy), nameof(dx));
        return new MapViewportState(new MapPoint(Center.X - dx / Scale, Center.Y - dy / Scale),
            Scale, ViewportWidth, ViewportHeight);
    }

    /// <summary>Changes scale while keeping the document point beneath the supplied screen position fixed.</summary>
    public MapViewportState ZoomAt(MapPoint screen, double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        var anchor = ToMap(screen);
        var scale = Math.Clamp(Scale * factor, MinScale, MaxScale);
        var center = new MapPoint(anchor.X - (screen.X - ViewportWidth * .5) / scale,
            anchor.Y - (screen.Y - ViewportHeight * .5) / scale);
        return new MapViewportState(center, scale, ViewportWidth, ViewportHeight);
    }

    /// <summary>Changes viewport dimensions while retaining the exact center and scale.</summary>
    public MapViewportState Resize(double width, double height)
    {
        return new MapViewportState(Center, Scale, width, height);
    }

    /// <summary>Fits new bounds into the current viewport with the standard ten-percent margin.</summary>
    public MapViewportState Frame(MapRectangle bounds)
    {
        return Fit(bounds, ViewportWidth, ViewportHeight);
    }

    /// <summary>Rejects zero, negative, or non-finite viewport dimensions.</summary>
    private static void RequireSize(double width, double height)
    {
        if (!double.IsFinite(width) || width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (!double.IsFinite(height) || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }
    }
}
