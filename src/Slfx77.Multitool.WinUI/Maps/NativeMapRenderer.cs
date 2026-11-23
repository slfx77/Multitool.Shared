using System.Numerics;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Draws admitted portable raster, vector, grid and marker layers through one borrowed Win2D device.</summary>
/// <remarks>
///     Map documents bound pixel and geometry counts. Cached GPU images, text layouts, grid geometry and cached shape
///     geometry expire with the document, device or mounted canvas. Producers retain immutable decoded pixels for that
///     entire lifetime.
///     Within a layer the renderer draws streamed tiles, placed rasters, shapes and materialized markers (with their
///     labels), in that order; the cell grid follows the background layers, and selection and hover outlines come last.
///     Superseded layers are skipped, as hit tests skip them. Each placed raster lands on whole device pixels
///     (<see cref="MapRasterPlacement" />), is resampled by the one rule <see cref="MapRasterSampling.Choose" /> at the
///     device density, and uploads as its <see cref="MapRaster.Alpha" /> declares (<see cref="MapRasterUploadPlan" />).
///     Shapes draw in paint order through <see cref="MapShapeGeometryCache" />: runs of strokes from path geometry built
///     once per shape set, scale, density and device (<see cref="MapShapeBatchPlan" />), all else one path a frame.
///     <para>
///         A layer with a <see cref="MapLayer.TileSource" /> draws the tiles the frame's <see cref="MapTileStreamer" />
///         planned and holds, at each tile's own bounds, placed like rasters and sampled with the kind
///         <see cref="MapRasterDrawKind.Tile" /> (<see cref="MapRasterDrawKind.SingleTile" /> for a level of one tile).
///         A visible tile that is not cached draws its stand-in instead: the cached tiles of the level
///         <see cref="MapTileStreamPlanner.FindStandIn" /> names, clipped to the missing tile's snapped rectangle, so a
///         stand-in never paints over a neighbor. Without a streamer in the frame, no tile is drawn.
///     </para>
/// </remarks>
internal sealed class NativeMapRenderer : IDisposable
{
    private readonly MapGridRenderer _grid = new();
    private readonly Dictionary<MapRaster, CanvasBitmap> _images = new(ReferenceEqualityComparer.Instance);
    private readonly List<MapMarkerDrawItem> _markerItems = [];
    private readonly MapMarkerRenderer _markers = new();
    private readonly MapShapeGeometryCache _shapes = new();
    private readonly HashSet<string> _superseded = new(StringComparer.Ordinal);

    /// <summary>Gets how the shapes of the last frame were drawn; the world viewer probe reports it.</summary>
    internal MapShapeGeometryCache.DrawCounts ShapeCounts => _shapes.Counts;

    /// <summary>Releases device images, text layouts and geometry before their canvas or source binding retires.</summary>
    public void Dispose()
    {
        foreach (var image in _images.Values)
        {
            image.Dispose();
        }

        _images.Clear();
        _shapes.Dispose();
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
        _shapes.BeginFrame();
        frame.Tiles?.BeginFrame(device);
        if (frame.Options.Background == MapBackgroundMode.Solid)
        {
            drawing.Clear(MapMarkerRenderer.ToColor(frame.Options.BackgroundColor));
        }
        else
        {
            DrawCheckerboard(drawing, view.ViewportWidth, view.ViewportHeight);
        }

        _superseded.Clear();
        foreach (var visible in document.Layers.Where(candidate => frame.VisibleLayers.Contains(candidate.Id)))
        {
            _superseded.UnionWith(visible.SupersedesLayerIds);
        }

        _markerItems.Clear();
        MapMarkerDrawPlan.Build(document, view, frame.VisibleLayers, frame.VisibleCategories, frame.IncludeDisabled,
            _markerItems, token);
        var gridAfter = frame.ShowGrid && document.Grid is not null ? GridPosition(document) : int.MinValue;
        if (gridAfter == -1)
        {
            _grid.Draw(device, drawing, document.Grid!, view);
        }

        var nextMarker = 0;
        for (var layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            token.ThrowIfCancellationRequested();
            var layer = document.Layers[layerIndex];
            if (frame.VisibleLayers.Contains(layer.Id) && !_superseded.Contains(layer.Id))
            {
                DrawContent(device, drawing, layer, view, extent, frame, token);
            }

            for (; nextMarker < _markerItems.Count && _markerItems[nextMarker].LayerIndex == layerIndex; nextMarker++)
            {
                _markers.Draw(device, drawing, _markerItems[nextMarker], frame.Options.MarkerLabelColor);
            }

            if (layerIndex == gridAfter)
            {
                _grid.Draw(device, drawing, document.Grid!, view);
            }
        }

        frame.Tiles?.EndFrame();
        DrawSelection(device, drawing, view, extent, frame);
        if (frame.HoverItem is { } hover)
        {
            MapMarkerRenderer.DrawHighlight(device, drawing, hover, Highlight(frame.Options.HoverColor,
                frame.Options.HoverStroke, frame.Options.SelectionUnderlayColor, 0, frame.Options.HoverFallbackRadius));
        }
    }

    /// <summary>Draws one visible layer's streamed tiles and placed rasters, then its shapes through the geometry cache.</summary>
    /// <param name="device">The borrowed device.</param>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="layer">The layer.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="frame">The frame: its Filtering (enlarged images linear instead of hard texels) and its tile streamer.</param>
    /// <param name="token">Cancellation checked between primitives and during geometry construction.</param>
    private void DrawContent(CanvasDevice device, CanvasDrawingSession drawing, MapLayer layer,
        MapViewportState view, MapRectangle extent, Frame frame, CancellationToken token)
    {
        var devicePixelsPerDip = drawing.Dpi / 96d;
        var filtering = frame.Filtering;
        if (layer.TileSource is { } source &&
            frame.Tiles?.Prepare(source, view, extent, devicePixelsPerDip) is { } tiled)
        {
            DrawTiles(drawing, tiled, view, extent, filtering, devicePixelsPerDip, token);
        }

        foreach (var raster in layer.Rasters)
        {
            token.ThrowIfCancellationRequested();
            if (!Overlaps(raster.Bounds, extent) ||
                Place(raster.Bounds, raster.Image.Width, raster.Image.Height, view, devicePixelsPerDip) is not
                    { } placement)
            {
                continue;
            }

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

        _shapes.Draw(device, drawing, layer.Shapes, view, extent, token);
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

        if (frame.SelectionBounds is not { } bounds || !bounds.Intersects(extent))
        {
            return;
        }

        var rectangle = ScreenRect(bounds, view);
        if (options.SelectionUnderlayStroke > 0)
        {
            drawing.DrawRectangle(rectangle, MapMarkerRenderer.ToColor(options.SelectionUnderlayColor),
                (float)options.SelectionUnderlayStroke);
        }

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
        {
            if (document.Layers[index].ExclusiveGroupId is not null)
            {
                position = index;
            }
        }

        if (position >= 0)
        {
            return position;
        }

        while (position + 1 < document.Layers.Count && document.Layers[position + 1].Markers.Count == 0 &&
               document.Layers[position + 1].MarkerSource is null)
        {
            position++;
        }

        return position;
    }

    /// <summary>Creates one cached native bitmap through the raster's upload plan.</summary>
    /// <param name="device">The canvas's current device.</param>
    /// <param name="raster">The retained decoded raster.</param>
    /// <param name="token">Cancellation checked before and after native upload.</param>
    /// <returns>The cached device-owned bitmap.</returns>
    private CanvasBitmap GetBitmap(CanvasDevice device, MapRaster raster, CancellationToken token)
    {
        if (_images.TryGetValue(raster, out var existing))
        {
            return existing;
        }

        token.ThrowIfCancellationRequested();
        var maximumDimension = device.MaximumBitmapSizeInPixels;
        if (raster.Image.Width > maximumDimension || raster.Image.Height > maximumDimension)
        {
            throw new NotSupportedException(
                $"The map raster is {raster.Image.Width} by {raster.Image.Height} pixels; this device supports bitmap dimensions up to {maximumDimension}. The adapter must provide bounded tiles.");
        }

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
        {
            if (((x / cell + y / cell) & 1) == 0)
            {
                drawing.FillRectangle(x, y, cell, cell, Color.FromArgb(255, 148, 148, 148));
            }
        }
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
    /// <param name="bounds">The raster's map bounds, which overlap the visible map area.</param>
    /// <param name="width">The image width in pixels.</param>
    /// <param name="height">The image height in pixels.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <returns>The placement, or null when no device pixel of the raster is visible.</returns>
    private static MapRasterPlacement? Place(MapRectangle bounds, int width, int height, MapViewportState view,
        double devicePixelsPerDip)
    {
        return Snap(bounds, width, height, view, devicePixelsPerDip)?.Clip(view.ViewportWidth, view.ViewportHeight);
    }

    /// <summary>Snaps an image's whole screen rectangle to whole device pixels, unclipped.</summary>
    /// <param name="bounds">The image's map bounds.</param>
    /// <param name="width">The image width in pixels.</param>
    /// <param name="height">The image height in pixels.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <returns>The placement, or null when the rectangle snaps to no device pixel.</returns>
    private static MapRasterPlacement? Snap(MapRectangle bounds, int width, int height, MapViewportState view,
        double devicePixelsPerDip)
    {
        var near = view.ToScreen(new MapPoint(bounds.X, bounds.Y));
        var far = view.ToScreen(new MapPoint(bounds.Right, bounds.Bottom));
        return MapRasterPlacement.Snap(near.X, near.Y, far.X, far.Y, devicePixelsPerDip, width, height);
    }

    /// <summary>
    ///     Draws a tiled layer's visible tiles at its planned level, nearest the view center first; a missing tile draws
    ///     its stand-in, clipped to its own snapped rectangle.
    /// </summary>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="layer">The layer as the streamer planned it this frame.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="filtering">Whether enlarged tiles are interpolated linearly.</param>
    /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <param name="token">Cancellation checked between tiles.</param>
    private static void DrawTiles(CanvasDrawingSession drawing, MapTileStreamer.TiledLayer layer,
        MapViewportState view, MapRectangle extent, bool filtering, double devicePixelsPerDip, CancellationToken token)
    {
        var level = layer.SelectedLevel;
        var kind = Kind(level);
        var canvas = new TileCanvas(drawing, view, devicePixelsPerDip, filtering,
            new DeviceRectangle(0, 0, Math.Ceiling(view.ViewportWidth * devicePixelsPerDip),
                Math.Ceiling(view.ViewportHeight * devicePixelsPerDip)));
        for (var index = 0; index < layer.VisibleCount; index++)
        {
            token.ThrowIfCancellationRequested();
            var key = layer.Tiles[index];
            var bounds = level.GetTileBounds(key.Column, key.Row);
            if (!layer.TryGetTile(key, out var bitmap))
            {
                DrawStandIn(canvas, layer, bounds, extent, token);
            }
            else if (bitmap is not null)
            {
                DrawTile(canvas, bitmap, bounds, kind, canvas.Viewport);
            }
        }
    }

    /// <summary>Draws the stand-in of a missing visible tile, clipped to the tile's snapped rectangle.</summary>
    /// <param name="canvas">What the layer's tile draws share.</param>
    /// <param name="layer">The planned layer.</param>
    /// <param name="bounds">The missing tile's map bounds.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="token">Cancellation checked between tiles.</param>
    private static void DrawStandIn(TileCanvas canvas, MapTileStreamer.TiledLayer layer, MapRectangle bounds,
        MapRectangle extent, CancellationToken token)
    {
        var area = Intersection(bounds, extent);
        var standIn = area is { } visible ? layer.FindStandIn(visible) : null;
        layer.RecordMissing(standIn);
        if (standIn is not { } index || area is not { } covered ||
            Snap(bounds, 1, 1, canvas.View, canvas.DevicePixelsPerDip) is not { } missing ||
            canvas.Viewport.Intersect(missing) is not { } clip ||
            !MapTileStreamPlanner.TryGetTileRange(layer.Levels[index], covered, 0, out var first, out var last))
        {
            return;
        }

        var level = layer.Levels[index];
        var kind = Kind(level);
        for (long row = first.Row; row <= last.Row; row++)
        {
            for (long column = first.Column; column <= last.Column; column++)
            {
                token.ThrowIfCancellationRequested();
                if (layer.TryGetTile(new MapTileKey(index, (int)column, (int)row), out var bitmap) &&
                    bitmap is not null)
                {
                    DrawTile(canvas, bitmap, level.GetTileBounds((int)column, (int)row), kind, clip);
                }
            }
        }
    }

    /// <summary>Draws one tile on whole device pixels, clipped to a device rectangle, sampled by the one rule.</summary>
    /// <param name="canvas">What the layer's tile draws share.</param>
    /// <param name="bitmap">The tile's bitmap.</param>
    /// <param name="bounds">The tile's map bounds.</param>
    /// <param name="kind">Whether the tile's level is one tile or several.</param>
    /// <param name="clip">The device rectangle the tile may paint: the viewport, or a missing tile's rectangle within it.</param>
    private static void DrawTile(TileCanvas canvas, CanvasBitmap bitmap, MapRectangle bounds, MapRasterDrawKind kind,
        DeviceRectangle clip)
    {
        var size = bitmap.SizeInPixels;
        var width = (int)size.Width;
        var height = (int)size.Height;
        var devicePixelsPerDip = canvas.DevicePixelsPerDip;
        if (Snap(bounds, width, height, canvas.View, devicePixelsPerDip) is not { } placement ||
            clip.Intersect(placement) is not { } shown)
        {
            return;
        }

        // The clip keeps the snapped rectangle's mapping of the image, as MapRasterPlacement.Clip does.
        var sourcePerDeviceX = placement.SourceWidth / (placement.DeviceRight - placement.DeviceLeft);
        var sourcePerDeviceY = placement.SourceHeight / (placement.DeviceBottom - placement.DeviceTop);
        var interpolation = MapRasterSampling.Choose(width / bounds.Width, height / bounds.Height,
            canvas.View.Scale * devicePixelsPerDip, canvas.Filtering, kind);
        canvas.Drawing.DrawImage(bitmap,
            new Rect(shown.Left / devicePixelsPerDip, shown.Top / devicePixelsPerDip,
                (shown.Right - shown.Left) / devicePixelsPerDip, (shown.Bottom - shown.Top) / devicePixelsPerDip),
            new Rect(placement.SourceLeft + (shown.Left - placement.DeviceLeft) * sourcePerDeviceX,
                placement.SourceTop + (shown.Top - placement.DeviceTop) * sourcePerDeviceY,
                (shown.Right - shown.Left) * sourcePerDeviceX, (shown.Bottom - shown.Top) * sourcePerDeviceY), 1,
            ToNative(interpolation));
    }

    /// <summary>Gets the draw kind of a level's tiles: a level of one tile is drawn whole at every zoom.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The kind.</returns>
    private static MapRasterDrawKind Kind(MapTileLevel level)
    {
        return level.ColumnCount == 1 && level.RowCount == 1 ? MapRasterDrawKind.SingleTile : MapRasterDrawKind.Tile;
    }

    /// <summary>Finds the strictly positive overlap of two map rectangles.</summary>
    /// <param name="left">The first rectangle.</param>
    /// <param name="right">The second rectangle.</param>
    /// <returns>The overlap, or null when it has no area.</returns>
    private static MapRectangle? Intersection(MapRectangle left, MapRectangle right)
    {
        var x = Math.Max(left.X, right.X);
        var y = Math.Max(left.Y, right.Y);
        var width = Math.Min(left.Right, right.Right) - x;
        var height = Math.Min(left.Bottom, right.Bottom) - y;
        return width > 0 && height > 0 && x + width > x && y + height > y
            ? new MapRectangle(x, y, width, height)
            : null;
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

        /// <summary>Gets the map control's tile streamer, or null to draw no streamed tiles.</summary>
        internal MapTileStreamer? Tiles { get; init; }
    }

    /// <summary>What every tile draw of one layer shares.</summary>
    /// <param name="Drawing">The active drawing session.</param>
    /// <param name="View">The current map transform.</param>
    /// <param name="DevicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <param name="Filtering">Whether enlarged tiles are interpolated linearly.</param>
    /// <param name="Viewport">The viewport in device pixels.</param>
    private readonly record struct TileCanvas(
        CanvasDrawingSession Drawing,
        MapViewportState View,
        double DevicePixelsPerDip,
        bool Filtering,
        DeviceRectangle Viewport);

    /// <summary>An axis-aligned rectangle in device pixels, its edges on whole pixels.</summary>
    /// <param name="Left">The left edge.</param>
    /// <param name="Top">The top edge.</param>
    /// <param name="Right">The right edge.</param>
    /// <param name="Bottom">The bottom edge.</param>
    private readonly record struct DeviceRectangle(double Left, double Top, double Right, double Bottom)
    {
        /// <summary>Intersects this rectangle with a placement's device rectangle.</summary>
        /// <param name="placement">The placement.</param>
        /// <returns>The overlap, or null when it holds no pixel.</returns>
        internal DeviceRectangle? Intersect(MapRasterPlacement placement)
        {
            var left = Math.Max(Left, placement.DeviceLeft);
            var top = Math.Max(Top, placement.DeviceTop);
            var right = Math.Min(Right, placement.DeviceRight);
            var bottom = Math.Min(Bottom, placement.DeviceBottom);
            return right > left && bottom > top ? new DeviceRectangle(left, top, right, bottom) : null;
        }
    }
}
