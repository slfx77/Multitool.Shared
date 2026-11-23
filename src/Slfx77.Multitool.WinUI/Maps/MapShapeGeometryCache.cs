// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Windows.Foundation;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>
///     Draws a layer's shapes in paint order: runs of strokes from path geometry built once per shape set, view scale,
///     device density and device, and every other shape through one path built each frame, exactly as before.
/// </summary>
/// <remarks>
///     <para>
///         Each layer's shape list is planned once (<see cref="MapShapeBatchPlan" />): a merged run becomes one batch and
///         a separate run one batch a shape. A batch's figures are built once as one <see cref="CanvasGeometry" /> in
///         DIPs around the center of its points' extent and drawn every frame by the per-frame path's own stroke call
///         under a translation to that center's screen position, so a frame builds no path (the per-frame path's cost was
///         building one: about 5,600 native calls a frame on the worst Arena level) and a pan only moves the geometry.
///         Stroke widths stay screen-fixed: the geometry belongs to one scale and is never drawn scaled. A REALIZED
///         stroke (<see cref="CanvasCachedGeometry" />) is not used: Direct2D antialiases it differently, and the world
///         viewer probe measured 15.6 to 22.9% of the thin-wall pixels more than 16 of 255 away from the per-frame draw
///         (2026-10-15).
///     </para>
///     <para>
///         Realization waits until a layer is drawn twice in a row at one key (scale, device pixels per DIP and device).
///         During a wheel zoom every frame keeps the per-frame path; a pan reuses the realization from its second frame
///         on. When a new key settles, the layer's realizations at the old key are released first.
///     </para>
///     <para>
///         A batch keeps the per-frame path, shape by shape, when its outline would reach farther than
///         <see cref="MapShapeBatchPlan.MaximumRealizedReach" /> device pixels from its origin (zoomed in that far,
///         culling leaves few shapes to draw), when realizing it would exceed <see cref="MaximumRealizedSegments" />
///         segments or <see cref="MaximumRealizations" /> geometries held by this cache, and whenever the session draws
///         with a transform or in pixel units of its own. Culling is per batch, by its points' extent padded as a single
///         shape's is, and per shape on the per-frame path. The cache belongs to one renderer and retires with it: with
///         the document, the device or the canvas.
///     </para>
/// </remarks>
internal sealed class MapShapeGeometryCache : IDisposable
{
    /// <summary>The most stroke segments cached at once across every layer of the renderer.</summary>
    /// <remarks>
    ///     Direct2D does not report a path geometry's size; the bound keeps the cache to a small multiple of the worst
    ///     Arena thin-wall list (6,538 segments). Beyond it, shapes keep the per-frame path.
    /// </remarks>
    internal const long MaximumRealizedSegments = 131_072;

    /// <summary>The most cached geometries held at once across every layer of the renderer.</summary>
    internal const int MaximumRealizations = 8_192;

    private readonly Dictionary<MapShape, Extent> _bounds = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<IReadOnlyList<MapShape>, LayerGeometry> _layers =
        new(ReferenceEqualityComparer.Instance);

    private int _mergedDraws;
    private int _perFrameDraws;
    private int _realizations;
    private long _realizedSegments;
    private int _separateDraws;

    /// <summary>Gets how the shapes drawn since <see cref="BeginFrame" /> were drawn.</summary>
    internal DrawCounts Counts => new(_mergedDraws, _separateDraws, _perFrameDraws);

    /// <summary>Releases every cached geometry and forgets every planned layer.</summary>
    public void Dispose()
    {
        foreach (var layer in _layers.Values)
        {
            Release(layer);
        }

        _layers.Clear();
        _bounds.Clear();
    }

    /// <summary>Starts counting a new frame's shape draws.</summary>
    internal void BeginFrame()
    {
        _mergedDraws = 0;
        _separateDraws = 0;
        _perFrameDraws = 0;
    }

    /// <summary>Draws one visible layer's shapes in paint order.</summary>
    /// <param name="device">The canvas's current device, which owns every realization drawn with it.</param>
    /// <param name="drawing">The active drawing session, in DIPs with no transform for cached batches.</param>
    /// <param name="shapes">The layer's immutable shapes; the list's identity keys its plan and realizations.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="token">Cancellation checked between batches and shapes and during geometry construction.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, IReadOnlyList<MapShape> shapes,
        MapViewportState view, MapRectangle extent, CancellationToken token)
    {
        if (shapes.Count == 0)
        {
            return;
        }

        var layer = GetLayer(shapes, token);
        var key = new RealizationKey(device, view.Scale, drawing.Dpi / 96d);
        var settled = Holds(layer.LastKey, key);
        layer.LastKey = key;
        if (settled && !Holds(layer.RealizedKey, key))
        {
            Release(layer);
            layer.RealizedKey = key;
        }

        var cached = Holds(layer.RealizedKey, key) && drawing.Units == CanvasUnits.Dips &&
                     drawing.Transform.IsIdentity;
        var pass = new DrawPass(device, drawing, shapes, view, extent, cached ? key : null, token);
        var runs = layer.Plan.Runs;
        for (var run = 0; run < runs.Count; run++)
        {
            token.ThrowIfCancellationRequested();
            if (layer.Batches[run] is { } batches)
            {
                foreach (var batch in batches)
                {
                    DrawBatch(pass, batch);
                }

                continue;
            }

            for (var index = runs[run].Start; index < runs[run].End; index++)
            {
                DrawShape(pass, index);
            }
        }
    }

    /// <summary>Checks whether a held key, if any, is the current key.</summary>
    /// <param name="held">The held key.</param>
    /// <param name="key">The current key.</param>
    /// <returns>True when both name the same device, scale and density.</returns>
    private static bool Holds(RealizationKey? held, RealizationKey key)
    {
        return held is { } value && value.Matches(key);
    }

    /// <summary>Draws one batch from its realization when the pass allows it, else its shapes one by one as before.</summary>
    /// <param name="pass">The frame's drawing context.</param>
    /// <param name="batch">The batch.</param>
    private void DrawBatch(DrawPass pass, Batch batch)
    {
        pass.Token.ThrowIfCancellationRequested();
        var view = pass.View;
        if (!Reaches(batch.Extent, batch.StrokeWidth * MapShapeBatchPlan.StrokeReachWidths, pass.Visible,
                view.Scale))
        {
            return;
        }

        if (pass.Key is { } key && GetRealization(pass.Device, pass.Shapes, batch, key, pass.Token) is { } realized)
        {
            var offset = new Vector2(
                (float)((batch.Extent.CenterX - view.Center.X) * view.Scale + view.ViewportWidth * .5),
                (float)((batch.Extent.CenterY - view.Center.Y) * view.Scale + view.ViewportHeight * .5));
            var previous = pass.Drawing.Transform;
            pass.Drawing.Transform = Matrix3x2.CreateTranslation(offset);
            pass.Drawing.DrawGeometry(realized, batch.Color, batch.StrokeWidth);
            pass.Drawing.Transform = previous;
            if (batch.Kind == MapShapeBatchPlan.RunKind.Merged)
            {
                _mergedDraws++;
            }
            else
            {
                _separateDraws++;
            }

            return;
        }

        foreach (var index in batch.Shapes)
        {
            DrawShape(pass, index);
        }
    }

    /// <summary>Culls and draws one shape through the per-frame path.</summary>
    /// <param name="pass">The frame's drawing context.</param>
    /// <param name="index">The shape's index in the layer.</param>
    private void DrawShape(DrawPass pass, int index)
    {
        pass.Token.ThrowIfCancellationRequested();
        var shape = pass.Shapes[index];
        if (!IsShapeVisible(shape, pass.Visible, pass.View.Scale, pass.Token))
        {
            return;
        }

        DrawPerFrame(pass.Device, pass.Drawing, shape, pass.View, pass.Token);
        _perFrameDraws++;
    }

    /// <summary>Returns a batch's realization at the pass's key, realizing it when the bounds allow.</summary>
    /// <param name="device">The device the realization is created on.</param>
    /// <param name="shapes">The layer's shapes.</param>
    /// <param name="batch">The batch.</param>
    /// <param name="key">The settled key the layer's realizations belong to.</param>
    /// <param name="token">Cancellation checked during geometry construction.</param>
    /// <returns>The realization, or null when the batch keeps the per-frame path.</returns>
    private CanvasGeometry? GetRealization(CanvasDevice device, IReadOnlyList<MapShape> shapes, Batch batch,
        RealizationKey key, CancellationToken token)
    {
        if (batch.Realization is { } held)
        {
            return held;
        }

        var pixelsPerUnit = key.Scale * key.PixelsPerDip;
        var strokePixels = batch.StrokeWidth * key.PixelsPerDip;
        if (_realizations >= MaximumRealizations || _realizedSegments + batch.SegmentCount > MaximumRealizedSegments ||
            !MapShapeBatchPlan.FitsRealization(batch.Extent.HalfWidth, batch.Extent.HalfHeight, pixelsPerUnit,
                strokePixels))
        {
            return null;
        }

        var realization = Realize(device, shapes, batch, key.Scale, token);
        batch.Realization = realization;
        _realizations++;
        _realizedSegments += batch.SegmentCount;
        return realization;
    }

    /// <summary>
    ///     Builds a batch's figures in DIPs relative to its extent's center, from the map's double coordinates, as the one
    ///     path geometry the per-frame path's stroke call draws (default stroke style: miter joins, flat caps).
    /// </summary>
    /// <param name="device">The device the geometry belongs to.</param>
    /// <param name="shapes">The layer's shapes.</param>
    /// <param name="batch">The batch.</param>
    /// <param name="dipsPerUnit">DIPs per map unit: the view scale the geometry belongs to.</param>
    /// <param name="token">Cancellation checked between shapes and within long ones.</param>
    /// <returns>The owned geometry.</returns>
    private static CanvasGeometry Realize(CanvasDevice device, IReadOnlyList<MapShape> shapes, Batch batch,
        double dipsPerUnit, CancellationToken token)
    {
        var originX = batch.Extent.CenterX;
        var originY = batch.Extent.CenterY;
        using var builder = new CanvasPathBuilder(device);
        foreach (var index in batch.Shapes)
        {
            token.ThrowIfCancellationRequested();
            var shape = shapes[index];
            var points = shape.Points;
            builder.BeginFigure(Local(points[0].X, originX, dipsPerUnit), Local(points[0].Y, originY, dipsPerUnit));
            for (var point = 1; point < points.Count; point++)
            {
                if ((point & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                builder.AddLine(Local(points[point].X, originX, dipsPerUnit),
                    Local(points[point].Y, originY, dipsPerUnit));
            }

            builder.EndFigure(shape.Kind == MapShapeKind.Polygon ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        }

        token.ThrowIfCancellationRequested();
        return CanvasGeometry.CreatePath(builder);
    }

    /// <summary>Converts one map coordinate to DIPs relative to a batch origin.</summary>
    /// <param name="coordinate">The map coordinate.</param>
    /// <param name="origin">The origin's coordinate on the same axis.</param>
    /// <param name="dipsPerUnit">DIPs per map unit.</param>
    /// <returns>The single-precision local coordinate.</returns>
    private static float Local(double coordinate, double origin, double dipsPerUnit)
    {
        return (float)((coordinate - origin) * dipsPerUnit);
    }

    /// <summary>Releases a layer's realizations and returns their budget.</summary>
    /// <param name="layer">The layer.</param>
    private void Release(LayerGeometry layer)
    {
        foreach (var batches in layer.Batches)
        {
            if (batches is null)
            {
                continue;
            }

            foreach (var batch in batches)
            {
                if (batch.Realization is not { } realization)
                {
                    continue;
                }

                realization.Dispose();
                batch.Realization = null;
                _realizations--;
                _realizedSegments -= batch.SegmentCount;
            }
        }

        layer.RealizedKey = null;
    }

    /// <summary>Returns a layer's plan and batches, planning them on first use.</summary>
    /// <param name="shapes">The layer's immutable shapes.</param>
    /// <param name="token">Cancellation checked while new shapes' extents are measured.</param>
    /// <returns>The layer's cached geometry state.</returns>
    private LayerGeometry GetLayer(IReadOnlyList<MapShape> shapes, CancellationToken token)
    {
        if (_layers.TryGetValue(shapes, out var existing))
        {
            return existing;
        }

        var styles = new MapShapeBatchPlan.ShapeStyle[shapes.Count];
        for (var index = 0; index < styles.Length; index++)
        {
            styles[index] = Style(shapes[index]);
        }

        var plan = MapShapeBatchPlan.Create(styles);
        var batches = new Batch[]?[plan.Runs.Count];
        for (var run = 0; run < batches.Length; run++)
        {
            batches[run] = CreateBatches(shapes, plan, plan.Runs[run], styles, token);
        }

        var layer = new LayerGeometry(plan, batches);
        _layers.Add(shapes, layer);
        return layer;
    }

    /// <summary>Groups a run's drawn shapes into batches: one for a merged run, one a shape for a separate run.</summary>
    /// <param name="shapes">The layer's shapes.</param>
    /// <param name="plan">The layer's plan.</param>
    /// <param name="run">The run.</param>
    /// <param name="styles">Each shape's planned style.</param>
    /// <param name="token">Cancellation checked while extents are measured.</param>
    /// <returns>The batches, or null for a per-frame run.</returns>
    private Batch[]? CreateBatches(IReadOnlyList<MapShape> shapes, MapShapeBatchPlan plan,
        MapShapeBatchPlan.Run run, MapShapeBatchPlan.ShapeStyle[] styles, CancellationToken token)
    {
        if (run.Kind == MapShapeBatchPlan.RunKind.PerFrame)
        {
            return null;
        }

        var role = run.Kind == MapShapeBatchPlan.RunKind.Merged
            ? MapShapeBatchPlan.ShapeRole.Merged
            : MapShapeBatchPlan.ShapeRole.Separate;
        var members = new List<int>(run.Count);
        for (var index = run.Start; index < run.End; index++)
        {
            if (plan.Roles[index] == role)
            {
                members.Add(index);
            }
        }

        if (run.Kind == MapShapeBatchPlan.RunKind.Merged)
        {
            return [CreateBatch(shapes, run.Kind, members.ToArray(), styles[members[0]], token)];
        }

        var batches = new Batch[members.Count];
        for (var member = 0; member < batches.Length; member++)
        {
            batches[member] = CreateBatch(shapes, run.Kind, [members[member]], styles[members[member]], token);
        }

        return batches;
    }

    /// <summary>Creates one batch over shapes of one stroke style.</summary>
    /// <param name="shapes">The layer's shapes.</param>
    /// <param name="kind">The run kind.</param>
    /// <param name="members">The member shapes' indices, in paint order, at least one.</param>
    /// <param name="style">The members' shared stroke style.</param>
    /// <param name="token">Cancellation checked while extents are measured.</param>
    /// <returns>The uncached batch.</returns>
    private Batch CreateBatch(IReadOnlyList<MapShape> shapes, MapShapeBatchPlan.RunKind kind, int[] members,
        MapShapeBatchPlan.ShapeStyle style, CancellationToken token)
    {
        var extent = Bounds(shapes[members[0]], token);
        long segments = 0;
        foreach (var index in members)
        {
            extent = extent.Union(Bounds(shapes[index], token));
            segments += Segments(shapes[index]);
        }

        return new Batch(kind, members, extent, ToColor(style.StrokeArgb), style.StrokeWidth, segments);
    }

    /// <summary>Reads one shape's style for the plan.</summary>
    /// <param name="shape">The shape.</param>
    /// <returns>The plain style values.</returns>
    private static MapShapeBatchPlan.ShapeStyle Style(MapShape shape)
    {
        return new MapShapeBatchPlan.ShapeStyle(shape.Kind is MapShapeKind.Polyline or MapShapeKind.Polygon,
            MapShapeBatchPlan.ToArgb(shape.Stroke), shape.StrokeWidth,
            shape.Fill is { } fill ? MapShapeBatchPlan.ToArgb(fill) : null, Segments(shape));
    }

    /// <summary>Counts the straight segments a shape's stroke draws.</summary>
    /// <param name="shape">The shape.</param>
    /// <returns>A polyline's points less one, a polygon's points, a rectangle's four; an ellipse has none.</returns>
    private static int Segments(MapShape shape)
    {
        return shape.Kind switch
        {
            MapShapeKind.Polyline => shape.Points.Count - 1,
            MapShapeKind.Polygon => shape.Points.Count,
            MapShapeKind.Rectangle => 4,
            _ => 0
        };
    }

    /// <summary>Draws a bounded vector primitive with coordinates converted relative to the camera.</summary>
    /// <param name="device">The borrowed geometry device.</param>
    /// <param name="drawing">The active drawing session.</param>
    /// <param name="shape">The validated primitive.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="token">Cancellation checked during potentially long path construction.</param>
    /// <remarks>The map's original shape drawing, unchanged: every shape a cached batch does not cover draws here.</remarks>
    private static void DrawPerFrame(CanvasDevice device, CanvasDrawingSession drawing, MapShape shape,
        MapViewportState view, CancellationToken token)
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
                if (shape.Fill is { } fill)
                {
                    drawing.FillRectangle(rect, ToColor(fill));
                }

                if (width > 0)
                {
                    drawing.DrawRectangle(rect, stroke, width);
                }
            }
            else
            {
                var center = new Vector2((float)(rect.X + rect.Width / 2), (float)(rect.Y + rect.Height / 2));
                if (shape.Fill is { } fill)
                {
                    drawing.FillEllipse(center, (float)rect.Width / 2, (float)rect.Height / 2, ToColor(fill));
                }

                if (width > 0)
                {
                    drawing.DrawEllipse(center, (float)rect.Width / 2, (float)rect.Height / 2, stroke, width);
                }
            }

            return;
        }

        using var builder = new CanvasPathBuilder(device);
        var start = view.ToScreen(shape.Points[0]);
        builder.BeginFigure((float)start.X, (float)start.Y);
        for (var index = 1; index < shape.Points.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var point = view.ToScreen(shape.Points[index]);
            builder.AddLine((float)point.X, (float)point.Y);
        }

        builder.EndFigure(shape.Kind == MapShapeKind.Polygon ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        using var geometry = CanvasGeometry.CreatePath(builder);
        if (shape.Fill is { } polygonFill)
        {
            drawing.FillGeometry(geometry, ToColor(polygonFill));
        }

        if (width > 0)
        {
            drawing.DrawGeometry(geometry, stroke, width);
        }
    }

    /// <summary>Rejects offscreen shapes before allocating native geometry, from cached immutable point extents.</summary>
    /// <param name="shape">The retained vector primitive.</param>
    /// <param name="viewport">Visible map coordinates.</param>
    /// <param name="scale">DIPs per map unit, used only to expand culling for screen-space strokes.</param>
    /// <param name="token">Cancellation checked while scanning a new shape's bounded points.</param>
    /// <returns>True when fill or stroke may contribute visible pixels.</returns>
    /// <remarks>The conservative ten-stroke-width margin includes the default miter reach and one DIP of antialiasing.</remarks>
    private bool IsShapeVisible(MapShape shape, MapRectangle viewport, double scale, CancellationToken token)
    {
        var hasStroke = shape.StrokeWidth > 0 && shape.Stroke.W > 0;
        if (!hasStroke && shape.Fill is not { W: > 0 })
        {
            return false;
        }

        var reach = hasStroke ? shape.StrokeWidth * MapShapeBatchPlan.StrokeReachWidths : 0;
        return Reaches(Bounds(shape, token), reach, viewport, scale);
    }

    /// <summary>Checks whether an extent, padded by a stroke's reach and one DIP of antialiasing, reaches the view.</summary>
    /// <param name="extent">The points' extent in map units.</param>
    /// <param name="strokeReach">How far the stroke reaches beyond the points, in DIPs; zero for none.</param>
    /// <param name="viewport">Visible map coordinates.</param>
    /// <param name="scale">DIPs per map unit.</param>
    /// <returns>True when the padded extent touches the visible area.</returns>
    private static bool Reaches(Extent extent, double strokeReach, MapRectangle viewport, double scale)
    {
        var padding = (strokeReach + 1) / scale;
        return extent.MaxX + padding >= viewport.X && extent.MinX - padding <= viewport.Right &&
               extent.MaxY + padding >= viewport.Y && extent.MinY - padding <= viewport.Bottom;
    }

    /// <summary>Returns a shape's cached point extent, measuring it on first use.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="token">Cancellation checked while a new shape's points are scanned.</param>
    /// <returns>The extent in map units.</returns>
    private Extent Bounds(MapShape shape, CancellationToken token)
    {
        if (_bounds.TryGetValue(shape, out var bounds))
        {
            return bounds;
        }

        var first = shape.Points[0];
        var (minX, minY, maxX, maxY) = (first.X, first.Y, first.X, first.Y);
        for (var index = 1; index < shape.Points.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var point = shape.Points[index];
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        token.ThrowIfCancellationRequested();
        bounds = new Extent(minX, minY, maxX, maxY);
        _bounds.Add(shape, bounds);
        return bounds;
    }

    /// <summary>Converts a validated normalized straight RGBA color to native byte channels.</summary>
    /// <param name="value">The normalized color.</param>
    /// <returns>The native color.</returns>
    private static Color ToColor(Vector4 value)
    {
        return ToColor(MapShapeBatchPlan.ToArgb(value));
    }

    /// <summary>Unpacks byte channels packed by <see cref="MapShapeBatchPlan.ToArgb" />.</summary>
    /// <param name="argb">The packed color.</param>
    /// <returns>The native color.</returns>
    private static Color ToColor(uint argb)
    {
        return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    }

    /// <summary>How the shapes of a frame were drawn.</summary>
    /// <param name="Merged">Merged batches drawn from cached geometry, one draw each.</param>
    /// <param name="Separate">Separate shapes drawn from cached geometry, one draw each.</param>
    /// <param name="PerFrame">Shapes drawn through the per-frame path, as before.</param>
    internal readonly record struct DrawCounts(int Merged, int Separate, int PerFrame);

    /// <summary>A shape's or a batch's point extent in map units.</summary>
    /// <param name="MinX">The smallest x.</param>
    /// <param name="MinY">The smallest y.</param>
    /// <param name="MaxX">The largest x.</param>
    /// <param name="MaxY">The largest y.</param>
    private readonly record struct Extent(double MinX, double MinY, double MaxX, double MaxY)
    {
        /// <summary>Gets the center's x, a batch's origin.</summary>
        internal double CenterX => MinX + (MaxX - MinX) * .5;

        /// <summary>Gets the center's y, a batch's origin.</summary>
        internal double CenterY => MinY + (MaxY - MinY) * .5;

        /// <summary>Gets half the width.</summary>
        internal double HalfWidth => (MaxX - MinX) * .5;

        /// <summary>Gets half the height.</summary>
        internal double HalfHeight => (MaxY - MinY) * .5;

        /// <summary>Returns the extent covering this one and another.</summary>
        /// <param name="other">The other extent.</param>
        /// <returns>The union.</returns>
        internal Extent Union(Extent other)
        {
            return new Extent(Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY), Math.Max(MaxX, other.MaxX),
                Math.Max(MaxY, other.MaxY));
        }
    }

    /// <summary>What realizations are valid for: the device, the view scale and the device pixels per DIP.</summary>
    /// <param name="Device">The device that owns the realizations.</param>
    /// <param name="Scale">The view scale in DIPs per map unit.</param>
    /// <param name="PixelsPerDip">The drawing session's DPI over 96.</param>
    private readonly record struct RealizationKey(CanvasDevice Device, double Scale, double PixelsPerDip)
    {
        /// <summary>Checks for the same device instance and exactly the same scale and density.</summary>
        /// <param name="other">The other key.</param>
        /// <returns>True when realizations made for one may be drawn for the other.</returns>
        internal bool Matches(RealizationKey other)
        {
            return ReferenceEquals(Device, other.Device) &&
                   BitConverter.DoubleToInt64Bits(Scale) == BitConverter.DoubleToInt64Bits(other.Scale) &&
                   BitConverter.DoubleToInt64Bits(PixelsPerDip) == BitConverter.DoubleToInt64Bits(other.PixelsPerDip);
        }
    }

    /// <summary>One frame's drawing context for a layer's shapes.</summary>
    /// <param name="Device">The canvas's current device.</param>
    /// <param name="Drawing">The active drawing session.</param>
    /// <param name="Shapes">The layer's shapes.</param>
    /// <param name="View">The current map transform.</param>
    /// <param name="Visible">The visible map area.</param>
    /// <param name="Key">The settled realization key, or null when every shape takes the per-frame path.</param>
    /// <param name="Token">Cancellation.</param>
    private readonly record struct DrawPass(
        CanvasDevice Device,
        CanvasDrawingSession Drawing,
        IReadOnlyList<MapShape> Shapes,
        MapViewportState View,
        MapRectangle Visible,
        RealizationKey? Key,
        CancellationToken Token);

    /// <summary>One layer's plan, batches and realization keys.</summary>
    /// <param name="plan">The layer's plan.</param>
    /// <param name="batches">Each run's batches, or null for a per-frame run.</param>
    private sealed class LayerGeometry(MapShapeBatchPlan plan, Batch[]?[] batches)
    {
        /// <summary>Gets the layer's plan.</summary>
        internal MapShapeBatchPlan Plan { get; } = plan;

        /// <summary>Gets each run's batches, or null for a per-frame run.</summary>
        internal Batch[]?[] Batches { get; } = batches;

        /// <summary>Gets or sets the key of the layer's previous draw.</summary>
        internal RealizationKey? LastKey { get; set; }

        /// <summary>Gets or sets the key the layer's realizations belong to, or null before one settles.</summary>
        internal RealizationKey? RealizedKey { get; set; }
    }

    /// <summary>Shapes of one stroke style drawn from one realization.</summary>
    /// <param name="kind">The run kind.</param>
    /// <param name="shapes">The member shapes' indices, in paint order.</param>
    /// <param name="extent">The members' point extent in map units.</param>
    /// <param name="color">The stroke color.</param>
    /// <param name="strokeWidth">The stroke width in DIPs.</param>
    /// <param name="segments">The straight segments the members' strokes draw.</param>
    private sealed class Batch(
        MapShapeBatchPlan.RunKind kind,
        int[] shapes,
        Extent extent,
        Color color,
        float strokeWidth,
        long segments)
    {
        /// <summary>Gets the run kind.</summary>
        internal MapShapeBatchPlan.RunKind Kind { get; } = kind;

        /// <summary>Gets the member shapes' indices, in paint order.</summary>
        internal int[] Shapes { get; } = shapes;

        /// <summary>Gets the members' point extent in map units; its center is the realization's origin.</summary>
        internal Extent Extent { get; } = extent;

        /// <summary>Gets the stroke color.</summary>
        internal Color Color { get; } = color;

        /// <summary>Gets the stroke width in DIPs.</summary>
        internal float StrokeWidth { get; } = strokeWidth;

        /// <summary>Gets the straight segments the members' strokes draw.</summary>
        internal long SegmentCount { get; } = segments;

        /// <summary>Gets or sets the path geometry at the layer's realized key, or null.</summary>
        internal CanvasGeometry? Realization { get; set; }
    }
}
