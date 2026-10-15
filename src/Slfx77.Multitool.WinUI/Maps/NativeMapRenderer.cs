using System.Numerics;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Draws admitted portable raster, vector, grid and marker layers through one borrowed Win2D device.</summary>
/// <remarks>
///     Map documents bound pixel and geometry counts. Cached GPU images, text layouts and grid geometry expire with
///     the document, device or mounted canvas. Producers retain immutable decoded pixels for that entire lifetime.
///     Within a layer the renderer draws placed rasters, shapes and materialized markers (with their labels), in that
///     order; the cell grid follows the background layers, and selection and hover outlines come last. Superseded
///     layers are skipped, as hit tests skip them. Each placed raster lands on whole device pixels
///     (<see cref="MapRasterPlacement" />), is resampled by the one rule <see cref="MapRasterSampling.Choose" /> at the
///     device density, and uploads as its <see cref="MapRaster.Alpha" /> declares (<see cref="MapRasterUploadPlan" />).
/// </remarks>
internal sealed class NativeMapRenderer : IDisposable
{
    private readonly MapGridRenderer _grid = new();
    private readonly Dictionary<MapRaster, CanvasBitmap> _images = new(ReferenceEqualityComparer.Instance);
    private readonly List<MapMarkerDrawItem> _markerItems = [];
    private readonly MapMarkerRenderer _markers = new();

    private readonly Dictionary<MapShape, (double MinX, double MinY, double MaxX, double MaxY)> _shapeBounds =
        new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<string> _superseded = new(StringComparer.Ordinal);

    /// <summary>Releases device images, text layouts and geometry before their canvas or source binding retires.</summary>
    public void Dispose()
    {
        foreach (var image in _images.Values) image.Dispose();
        _images.Clear();
        _shapeBounds.Clear();
        _markerItems.Clear();
        _markers.Dispose();
        _grid.Dispose();
    }

    /// <summary>Draws visible layers in document order, clipping raster submissions to the viewport.</summary>
    /// <param name="device">The current canvas's borrowed device.</param>
    /// <param name="drawing">The current canvas-owned drawing session.</param>
    /// <param name="document">The immutable source presentation.</param>
    /// <param name="view">The current coordinate transform in DIPs.</param>
    /// <param name="frame">The view's visibility, options and highlights for this frame.</param>
    /// <param name="token">The source lifetime, checked before native uploads and between layers.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, MapDocument document,
        MapViewportState view, Frame frame, CancellationToken token)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        var extent = new MapRectangle(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        if (frame.Options.Background == MapBackgroundMode.Solid)
            drawing.Clear(MapMarkerRenderer.ToColor(frame.Options.BackgroundColor));
        else DrawCheckerboard(drawing, view.ViewportWidth, view.ViewportHeight);
        _superseded.Clear();
        foreach (var visible in document.Layers.Where(candidate => frame.VisibleLayers.Contains(candidate.Id)))
            _superseded.UnionWith(visible.SupersedesLayerIds);
        _markerItems.Clear();
        MapMarkerDrawPlan.Build(document, view, frame.VisibleLayers, frame.VisibleCategories, frame.IncludeDisabled,
            _markerItems, token);
        var gridAfter = frame.ShowGrid && document.Grid is not null ? GridPosition(document) : int.MinValue;
        if (gridAfter == -1) _grid.Draw(device, drawing, document.Grid!, view);
        var nextMarker = 0;
        for (var layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            token.ThrowIfCancellationRequested();
            var layer = document.Layers[layerIndex];
            if (frame.VisibleLayers.Contains(layer.Id) && !_superseded.Contains(layer.Id))
                DrawContent(device, drawing, layer, view, extent, frame.Filtering, token);
            for (; nextMarker < _markerItems.Count && _markerItems[nextMarker].LayerIndex == layerIndex; nextMarker++)
                _markers.Draw(device, drawing, _markerItems[nextMarker], frame.Options.MarkerLabelColor);
            if (layerIndex == gridAfter) _grid.Draw(device, drawing, document.Grid!, view);
        }

        DrawSelection(device, drawing, view, extent, frame);
        if (frame.HoverItem is { } hover)
            MapMarkerRenderer.DrawHighlight(device, drawing, hover, Highlight(frame.Options.HoverColor,
                frame.Options.HoverStroke, frame.Options.SelectionUnderlayColor, 0, frame.Options.HoverFallbackRadius));
    }

    /// <summary>Draws one visible layer's placed rasters and shapes.</summary>
    /// <param name="device">The borrowed device.</param>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="layer">The layer.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="filtering">Whether enlarged rasters are interpolated linearly instead of keeping hard-edged texels.</param>
    /// <param name="token">Cancellation checked between primitives.</param>
    private void DrawContent(CanvasDevice device, CanvasDrawingSession drawing, MapLayer layer,
        MapViewportState view, MapRectangle extent, bool filtering, CancellationToken token)
    {
        var devicePixelsPerDip = drawing.Dpi / 96d;
        foreach (var raster in layer.Rasters)
        {
            token.ThrowIfCancellationRequested();
            if (!Overlaps(raster.Bounds, extent) || Place(raster, view, devicePixelsPerDip) is not { } placement)
                continue;
            var bitmap = GetBitmap(device, raster, token);
            var interpolation = MapRasterSampling.Choose(raster.Image.Width / raster.Bounds.Width,
                raster.Image.Height / raster.Bounds.Height, view.Scale * devicePixelsPerDip, filtering,
                MapRasterDrawKind.Placed);
            drawing.DrawImage(bitmap,
                new Rect(placement.DestinationX, placement.DestinationY, placement.DestinationWidth,
                    placement.DestinationHeight),
                new Rect(placement.SourceLeft, placement.SourceTop, placement.SourceWidth, placement.SourceHeight), 1,
                ToNative(interpolation));
        }

        foreach (var shape in layer.Shapes)
        {
            token.ThrowIfCancellationRequested();
            if (!IsShapeVisible(shape, extent, view.Scale, token)) continue;
            DrawShape(device, drawing, shape, view, token);
        }
    }

    /// <summary>Outlines the selected marker, or else the selected occurrence's described bounds.</summary>
    /// <param name="device">The borrowed device.</param>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="frame">The frame's options and selection.</param>
    private static void DrawSelection(CanvasDevice device, CanvasDrawingSession drawing, MapViewportState view,
        MapRectangle extent, Frame frame)
    {
        var options = frame.Options;
        if (frame.SelectionItem is { } item)
        {
            MapMarkerRenderer.DrawHighlight(device, drawing, item, Highlight(options.SelectionColor,
                options.SelectionStroke, options.SelectionUnderlayColor, options.SelectionUnderlayStroke,
                options.SelectionFallbackRadius));
            return;
        }

        if (frame.SelectionBounds is not { } bounds || !bounds.Intersects(extent)) return;
        var rectangle = ScreenRect(bounds, view);
        if (options.SelectionUnderlayStroke > 0)
            drawing.DrawRectangle(rectangle, MapMarkerRenderer.ToColor(options.SelectionUnderlayColor),
                (float)options.SelectionUnderlayStroke);
        drawing.DrawRectangle(rectangle, MapMarkerRenderer.ToColor(options.SelectionColor),
            (float)options.SelectionStroke);
    }

    /// <summary>Converts outline options into native highlight values.</summary>
    /// <param name="color">The outline color.</param>
    /// <param name="stroke">The outline width.</param>
    /// <param name="underlay">The underlay color.</param>
    /// <param name="underlayStroke">The underlay width; zero draws none.</param>
    /// <param name="fallbackRadius">The circle radius for markers without a footprint on footprint layers.</param>
    /// <returns>The native highlight.</returns>
    private static MapMarkerRenderer.Highlight Highlight(Vector4 color, double stroke, Vector4 underlay,
        double underlayStroke, double fallbackRadius)
    {
        return new MapMarkerRenderer.Highlight(MapMarkerRenderer.ToColor(color), (float)stroke,
            MapMarkerRenderer.ToColor(underlay), (float)underlayStroke, (float)fallbackRadius);
    }

    /// <summary>Finds the layer after which the cell grid is drawn, so the grid lies over the background only.</summary>
    /// <param name="document">The document.</param>
    /// <returns>
    ///     The last layer of an exclusive (background) group; without such a group, the last of the leading layers that
    ///     carry no markers; minus one to draw the grid right after the view background.
    /// </returns>
    private static int GridPosition(MapDocument document)
    {
        var position = -1;
        for (var index = 0; index < document.Layers.Count; index++)
            if (document.Layers[index].ExclusiveGroupId is not null)
                position = index;
        if (position >= 0) return position;
        while (position + 1 < document.Layers.Count && document.Layers[position + 1].Markers.Count == 0 &&
               document.Layers[position + 1].MarkerSource is null)
            position++;
        return position;
    }

    /// <summary>Creates one cached native bitmap through the raster's upload plan.</summary>
    /// <param name="device">The canvas's current device.</param>
    /// <param name="raster">The retained decoded raster.</param>
    /// <param name="token">Cancellation checked before and after native upload.</param>
    /// <returns>The cached device-owned bitmap.</returns>
    private CanvasBitmap GetBitmap(CanvasDevice device, MapRaster raster, CancellationToken token)
    {
        if (_images.TryGetValue(raster, out var existing)) return existing;
        token.ThrowIfCancellationRequested();
        var maximumDimension = device.MaximumBitmapSizeInPixels;
        if (raster.Image.Width > maximumDimension || raster.Image.Height > maximumDimension)
            throw new NotSupportedException(
                $"The map raster is {raster.Image.Width} by {raster.Image.Height} pixels; this device supports bitmap dimensions up to {maximumDimension}. The adapter must provide bounded tiles.");
        // Direct2D does not admit straight alpha for RGBA/BGRA CanvasBitmap formats. A straight raster takes the same
        // conversion as the native image controls, retaining the producer's straight-alpha pixels; only this one
        // image-sized temporary is allocated, and document admission bounds it to 256 MiB. A premultiplied or opaque
        // raster uploads its own bytes, or one copy of them when its pixel memory is not a whole array.
        var plan = MapRasterUploadPlan.Create(raster.Image.Width, raster.Image.Height, raster.Alpha,
            raster.Image.Pixels);
        var bytes = plan.Bytes ?? PixelBuffers.PremultiplyRgba(raster.Image.Pixels.Span, token);
        token.ThrowIfCancellationRequested();
        var bitmap = CanvasBitmap.CreateFromBytes(device, bytes, raster.Image.Width, raster.Image.Height,
            plan.RedFirst ? DirectXPixelFormat.R8G8B8A8UIntNormalized : DirectXPixelFormat.B8G8R8A8UIntNormalized, 96,
            CanvasAlphaMode.Premultiplied);
        try
        {
            token.ThrowIfCancellationRequested();
            _images.Add(raster, bitmap);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    /// <summary>Draws a bounded vector primitive with coordinates converted relative to the camera.</summary>
    /// <param name="device">The borrowed geometry device.</param>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="shape">The validated primitive.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="token">Cancellation checked during potentially long path construction.</param>
    private static void DrawShape(CanvasDevice device, CanvasDrawingSession drawing, MapShape shape,
        MapViewportState view,
        CancellationToken token)
    {
        var stroke = ToColor(shape.Stroke);
        var width = shape.StrokeWidth;
        if (shape.Kind is MapShapeKind.Rectangle or MapShapeKind.Ellipse)
        {
            var first = view.ToScreen(shape.Points[0]);
            var last = view.ToScreen(shape.Points[1]);
            var rect = new Rect(Math.Min(first.X, last.X), Math.Min(first.Y, last.Y),
                Math.Abs(last.X - first.X), Math.Abs(last.Y - first.Y));
            if (shape.Kind == MapShapeKind.Rectangle)
            {
                if (shape.Fill is { } fill) drawing.FillRectangle(rect, ToColor(fill));
                if (width > 0) drawing.DrawRectangle(rect, stroke, width);
            }
            else
            {
                var center = new Vector2((float)(rect.X + rect.Width / 2), (float)(rect.Y + rect.Height / 2));
                if (shape.Fill is { } fill)
                    drawing.FillEllipse(center, (float)rect.Width / 2, (float)rect.Height / 2, ToColor(fill));
                if (width > 0)
                    drawing.DrawEllipse(center, (float)rect.Width / 2, (float)rect.Height / 2, stroke, width);
            }

            return;
        }

        using var builder = new CanvasPathBuilder(device);
        var start = view.ToScreen(shape.Points[0]);
        builder.BeginFigure((float)start.X, (float)start.Y);
        for (var index = 1; index < shape.Points.Count; index++)
        {
            if ((index & 1023) == 0) token.ThrowIfCancellationRequested();
            var point = view.ToScreen(shape.Points[index]);
            builder.AddLine((float)point.X, (float)point.Y);
        }

        builder.EndFigure(shape.Kind == MapShapeKind.Polygon ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        using var geometry = CanvasGeometry.CreatePath(builder);
        if (shape.Fill is { } polygonFill) drawing.FillGeometry(geometry, ToColor(polygonFill));
        if (width > 0) drawing.DrawGeometry(geometry, stroke, width);
    }

    /// <summary>Caches immutable point extents and rejects offscreen shapes before allocating native geometry.</summary>
    /// <param name="shape">The retained vector primitive.</param>
    /// <param name="viewport">Visible map coordinates.</param>
    /// <param name="scale">DIPs per map unit, used only to expand culling for screen-space strokes.</param>
    /// <param name="token">Cancellation checked while scanning a new shape's bounded points.</param>
    /// <returns>True when fill or stroke may contribute visible pixels.</returns>
    /// <remarks>The conservative ten-stroke-width margin includes the default miter reach and one DIP of antialiasing.</remarks>
    private bool IsShapeVisible(MapShape shape, MapRectangle viewport, double scale, CancellationToken token)
    {
        var hasStroke = shape.StrokeWidth > 0 && shape.Stroke.W > 0;
        if (!hasStroke && shape.Fill is not { W: > 0 }) return false;
        if (!_shapeBounds.TryGetValue(shape, out var bounds))
        {
            var first = shape.Points[0];
            bounds = (first.X, first.Y, first.X, first.Y);
            for (var index = 1; index < shape.Points.Count; index++)
            {
                if ((index & 1023) == 0) token.ThrowIfCancellationRequested();
                var point = shape.Points[index];
                bounds.MinX = Math.Min(bounds.MinX, point.X);
                bounds.MinY = Math.Min(bounds.MinY, point.Y);
                bounds.MaxX = Math.Max(bounds.MaxX, point.X);
                bounds.MaxY = Math.Max(bounds.MaxY, point.Y);
            }

            token.ThrowIfCancellationRequested();
            _shapeBounds.Add(shape, bounds);
        }

        var padding = ((hasStroke ? (double)shape.StrokeWidth * 10 : 0) + 1) / scale;
        return bounds.MaxX + padding >= viewport.X && bounds.MinX - padding <= viewport.Right &&
               bounds.MaxY + padding >= viewport.Y && bounds.MinY - padding <= viewport.Bottom;
    }

    /// <summary>Displays transparency independently of exported source pixels using screen-sized squares.</summary>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="width">Viewport width in DIPs.</param>
    /// <param name="height">Viewport height in DIPs.</param>
    private static void DrawCheckerboard(CanvasDrawingSession drawing, double width, double height)
    {
        drawing.Clear(Color.FromArgb(255, 96, 96, 96));
        const int cell = 16;
        for (var y = 0; y < height; y += cell)
        for (var x = 0; x < width; x += cell)
            if (((x / cell + y / cell) & 1) == 0)
                drawing.FillRectangle(x, y, cell, cell, Color.FromArgb(255, 148, 148, 148));
    }

    /// <summary>Finds strictly positive raster overlap; touching edges have no pixels and require no upload.</summary>
    /// <param name="left">Raster bounds.</param>
    /// <param name="right">Visible map bounds.</param>
    /// <returns>True only for positive overlap on both axes.</returns>
    private static bool Overlaps(MapRectangle left, MapRectangle right)
    {
        return Math.Min(left.Right, right.Right) > Math.Max(left.X, right.X) &&
               Math.Min(left.Bottom, right.Bottom) > Math.Max(left.Y, right.Y);
    }

    /// <summary>Places a visible raster on whole device pixels and clips it to the viewport.</summary>
    /// <param name="raster">The raster, which overlaps the visible map area.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <returns>The placement, or null when no device pixel of the raster is visible.</returns>
    private static MapRasterPlacement? Place(MapRaster raster, MapViewportState view, double devicePixelsPerDip)
    {
        var near = view.ToScreen(new MapPoint(raster.Bounds.X, raster.Bounds.Y));
        var far = view.ToScreen(new MapPoint(raster.Bounds.Right, raster.Bounds.Bottom));
        return MapRasterPlacement.Snap(near.X, near.Y, far.X, far.Y, devicePixelsPerDip, raster.Image.Width,
            raster.Image.Height)?.Clip(view.ViewportWidth, view.ViewportHeight);
    }

    /// <summary>Converts a portable interpolation mode to the Win2D mode of the same name.</summary>
    /// <param name="interpolation">The defined portable mode.</param>
    /// <returns>The native mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is undefined.</exception>
    private static CanvasImageInterpolation ToNative(MapRasterInterpolation interpolation)
    {
        return interpolation switch
        {
            MapRasterInterpolation.NearestNeighbor => CanvasImageInterpolation.NearestNeighbor,
            MapRasterInterpolation.Linear => CanvasImageInterpolation.Linear,
            MapRasterInterpolation.MultiSampleLinear => CanvasImageInterpolation.MultiSampleLinear,
            MapRasterInterpolation.Anisotropic => CanvasImageInterpolation.Anisotropic,
            MapRasterInterpolation.HighQualityCubic => CanvasImageInterpolation.HighQualityCubic,
            _ => throw new ArgumentOutOfRangeException(nameof(interpolation))
        };
    }

    /// <summary>Maps logical bounds to a native screen rectangle.</summary>
    private static Rect ScreenRect(MapRectangle bounds, MapViewportState view)
    {
        var origin = view.ToScreen(new MapPoint(bounds.X, bounds.Y));
        return new Rect(origin.X, origin.Y, bounds.Width * view.Scale, bounds.Height * view.Scale);
    }

    /// <summary>Converts a validated normalized straight RGBA color to native byte channels.</summary>
    private static Color ToColor(Vector4 value)
    {
        return Color.FromArgb((byte)MathF.Round(value.W * 255),
            (byte)MathF.Round(value.X * 255), (byte)MathF.Round(value.Y * 255), (byte)MathF.Round(value.Z * 255));
    }

    /// <summary>The view state one frame draws: visibility, options and highlights.</summary>
    internal readonly struct Frame
    {
        /// <summary>Gets the visible layer identities.</summary>
        internal required IReadOnlySet<string> VisibleLayers { get; init; }

        /// <summary>Gets the visible category identities, or null when categories are not filtered.</summary>
        internal IReadOnlySet<string>? VisibleCategories { get; init; }

        /// <summary>Gets whether disabled markers are shown.</summary>
        internal bool IncludeDisabled { get; init; }

        /// <summary>Gets whether the document's grid is drawn.</summary>
        internal bool ShowGrid { get; init; }

        /// <summary>
        ///     Gets whether enlarged rasters are interpolated linearly instead of keeping hard-edged texels; shrunk rasters
        ///     are smoothed either way (<see cref="MapRasterSampling" />).
        /// </summary>
        internal bool Filtering { get; init; }

        /// <summary>Gets the view options.</summary>
        internal required MapViewOptions Options { get; init; }

        /// <summary>Gets the selected marker, resolved at the current scale.</summary>
        internal MapMarkerDrawItem? SelectionItem { get; init; }

        /// <summary>Gets the described bounds of a selection that is not a marker.</summary>
        internal MapRectangle? SelectionBounds { get; init; }

        /// <summary>Gets the hovered marker, resolved at the current scale.</summary>
        internal MapMarkerDrawItem? HoverItem { get; init; }
    }
}
