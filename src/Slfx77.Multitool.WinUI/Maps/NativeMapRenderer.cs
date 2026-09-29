using System.Numerics;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Draws admitted portable raster and vector layers through one borrowed Win2D device.</summary>
/// <remarks>
///     Map documents bound pixel and geometry counts. Cached GPU images expire with the document,
///     device or mounted canvas. Producers retain immutable decoded pixels for that entire lifetime.
/// </remarks>
internal sealed class NativeMapRenderer : IDisposable
{
    private readonly Dictionary<MapRaster, CanvasBitmap> _images = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<MapShape, (double MinX, double MinY, double MaxX, double MaxY)> _shapeBounds =
        new(ReferenceEqualityComparer.Instance);

    /// <summary>Releases device images before their canvas or source binding retires.</summary>
    public void Dispose()
    {
        foreach (var image in _images.Values) image.Dispose();
        _images.Clear();
        _shapeBounds.Clear();
    }

    /// <summary>Draws visible layers in document order, clipping raster submissions to the viewport.</summary>
    /// <param name="device">The current canvas's borrowed device.</param>
    /// <param name="drawing">The current canvas-owned drawing session.</param>
    /// <param name="document">The immutable source presentation.</param>
    /// <param name="view">The current coordinate transform in DIPs.</param>
    /// <param name="visible">The exact visible layer IDs.</param>
    /// <param name="filtering">Whether raster interpolation is enabled.</param>
    /// <param name="selection">Optional current selected bounds.</param>
    /// <param name="token">The source lifetime, checked before native uploads and between layers.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, MapDocument document,
        MapViewportState view, IReadOnlySet<string> visible, bool filtering, MapRectangle? selection,
        CancellationToken token)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        var extent = new MapRectangle(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        DrawCheckerboard(drawing, view.ViewportWidth, view.ViewportHeight);
        foreach (var layer in document.Layers)
        {
            token.ThrowIfCancellationRequested();
            if (!visible.Contains(layer.Id)) continue;
            foreach (var raster in layer.Rasters)
            {
                token.ThrowIfCancellationRequested();
                if (!TryClip(raster.Bounds, extent, out var clipped)) continue;
                var bitmap = GetBitmap(device, raster, token);
                var source = new Rect((clipped.X - raster.Bounds.X) * raster.Image.Width / raster.Bounds.Width,
                    (clipped.Y - raster.Bounds.Y) * raster.Image.Height / raster.Bounds.Height,
                    clipped.Width * raster.Image.Width / raster.Bounds.Width,
                    clipped.Height * raster.Image.Height / raster.Bounds.Height);
                drawing.DrawImage(bitmap, ScreenRect(clipped, view), source, 1,
                    filtering ? CanvasImageInterpolation.Linear : CanvasImageInterpolation.NearestNeighbor);
            }

            foreach (var shape in layer.Shapes)
            {
                token.ThrowIfCancellationRequested();
                if (!IsShapeVisible(shape, extent, view.Scale, token)) continue;
                DrawShape(device, drawing, shape, view, token);
            }
        }

        if (selection is { } bounds && bounds.Intersects(extent))
        {
            var rectangle = ScreenRect(bounds, view);
            drawing.DrawRectangle(rectangle, Color.FromArgb(255, 0, 0, 0), 4);
            drawing.DrawRectangle(rectangle, Color.FromArgb(255, 255, 203, 77), 2);
        }
    }

    /// <summary>Creates one cached native bitmap from the shared premultiplied BGRA conversion.</summary>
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
        // Direct2D does not admit straight alpha for RGBA/BGRA CanvasBitmap formats. Use the same
        // conversion as the native image controls, retaining the producer's straight-alpha pixels.
        // Only this one image-sized temporary is allocated; document admission bounds it to 256 MiB.
        var bytes = PixelBuffers.PremultiplyRgba(raster.Image.Pixels.Span, token);
        token.ThrowIfCancellationRequested();
        var bitmap = CanvasBitmap.CreateFromBytes(device, bytes, raster.Image.Width, raster.Image.Height,
            DirectXPixelFormat.B8G8R8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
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
    /// <param name="clipped">Positive overlap, or the default value when there are no drawable pixels.</param>
    /// <returns>True only for positive overlap on both axes.</returns>
    private static bool TryClip(MapRectangle left, MapRectangle right, out MapRectangle clipped)
    {
        var x = Math.Max(left.X, right.X);
        var y = Math.Max(left.Y, right.Y);
        var farX = Math.Min(left.Right, right.Right);
        var farY = Math.Min(left.Bottom, right.Bottom);
        clipped = default;
        if (farX <= x || farY <= y) return false;
        clipped = new MapRectangle(x, y, farX - x, farY - y);
        return true;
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
}
