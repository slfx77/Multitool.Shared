// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Worlds;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>
///     The world viewer probe's shape-list stress source: a list of vector shapes, read from the plain-text file named on
///     the probe's command line or built synthetically, drawn beside a 2,048 x 2,048 checkerboard raster; the frame rate
///     of a scripted continuous pan at fit, with and without the shapes; the cost of drawing them, timed offscreen at
///     1080p through the map's own renderer; and the renderer's cached shape drawing compared pixel by pixel with the
///     drawing it replaced.
/// </summary>
/// <remarks>
///     <para>
///         File format, one record per line, fields separated by spaces or tabs, numbers in the invariant culture; blank
///         lines and lines starting with <c>#</c> are skipped. The first record is the map bounds: <c>x y width height</c>
///         in map units, optionally after the word <c>bounds</c> in any case, which the Arena thin-wall census writes.
///         Every later record is one shape: its <see cref="MapShapeKind" /> name (case is ignored), the stroke's
///         straight-alpha red, green, blue and alpha between 0 and 1, the stroke width in DIPs, then the point coordinates
///         as x y pairs in map units, for example <c>Polyline 1 0.75 0.3 1 2 0 0 128 0 128 128</c>. A malformed record
///         fails the entry's map load with its line number.
///     </para>
///     <para>
///         Without a file the list is synthetic and as large as the worst retail Arena level's thin walls (40852494.MIF:
///         1,479 shapes of 5,619 segments): 296 unfilled one-voxel squares and 1,183 staircase polylines of three or four
///         128-unit segments over a 100 x 100 grid of 128-unit voxels, in the thin-wall styles at 2 DIPs.
///     </para>
///     <para>
///         Through the control: after an untimed 2 s warm-up pan, which takes the checkerboard's upload and the
///         renderer's first pass over the shapes, the pan moves the view center around a circle of a tenth of the bounds'
///         shorter side once every 5 s for 10 s, one step per composition frame, at the fit scale, first with the shapes
///         and then without. The checks record frames per second, the 50th and 95th percentile frame intervals and the
///         composition period (the bare pan's median interval). Those intervals are what a user sees, but they come in
///         whole composition periods: the map draws on the UI thread within one, so a draw that still fits the period
///         adds nothing there, while the same draw drops frames on a faster display. They do not judge the frame budget.
///     </para>
///     <para>
///         Offscreen, the drawing itself is timed on its own device in a 1920 x 1080 target at 96 DPI, at the fit scale
///         there, along the same circle, through the map control's own renderer, <c>NativeMapRenderer</c>, which
///         Slfx77.Multitool.WinUI keeps internal and this probe reaches by reflection (<see cref="MapRendererHandle" />):
///         the stress entry's document drawn under the world map's options with every layer visible, and again with the
///         shapes layer hidden. Each frame ends with a one-pixel read back, so it waits for the GPU. Every view is drawn
///         once with the shapes and once without, the order swapping from view to view, after warm views of both; the
///         renderer builds the shapes' path geometry on its second frame at one scale, so every timed frame draws
///         what a pan draws. The added median frame time is the thin-wall frame gate: at most 8 ms for a list named on
///         the command line (the Arena census's lists); for the synthetic list it is recorded only. The receipt also
///         records how the renderer drew the shapes (merged batches, separate shapes, shapes on the per-frame path).
///     </para>
///     <para>
///         The same views are also timed through this probe's copy of the renderer's earlier drawing (the map's solid
///         background, the checkerboard placed as the renderer places a raster, and every visible shape culled and
///         stroked through one path geometry built per shape and frame), recorded only: the before figure, measured in
///         the same run. Keep that copy unchanged; it is the reference the pixels are compared with.
///     </para>
///     <para>
///         Pixels: the shapes alone are drawn at fit at 96 DPI (1920 x 1080 DIPs) and at 144 DPI (1280 x 720 DIPs), both
///         1920 x 1080 pixels, three ways: by a fresh renderer's first frame at that scale, which still takes the
///         per-frame path; by its second frame, from cached geometry; and by the copy. The first must equal the copy
///         exactly. The second may differ only at edge pixels where two shapes of one merged run overlap, which take the
///         union of their coverage instead of compounding it, at most a quarter of the contrast (64 of 255): no channel
///         more than <see cref="MaximumPixelDifference" /> of 255 off (64 plus 8 for tessellation), and at most
///         <see cref="MaximumDifferingShare" /> of the pixels either image draws more than <see cref="PixelNoise" /> off.
///         The control is the copy moved one device pixel right, which the rule must reject, so the rule can tell a
///         misplaced stroke from an edge; and the renderer's counts must show that its second frame drew every shape from
///         cached geometry and its first none.
///     </para>
/// </remarks>
internal static class WorldViewerProbeShapeStress
{
    /// <summary>The stress entry's identity.</summary>
    internal const string EntryId = "shapes";

    /// <summary>The shapes layer's identity.</summary>
    private const string ShapesLayerId = "shapes";

    /// <summary>The checkerboard raster's texels a side.</summary>
    private const int RasterTexels = 2048;

    /// <summary>The fewest frames a pan must show to count as measured.</summary>
    private const int MinimumFrames = 30;

    /// <summary>The synthetic list's shapes, as many as the worst retail Arena level's.</summary>
    private const int SyntheticShapes = 1479;

    /// <summary>The synthetic polylines with three segments; the rest have four, for 5,619 segments in all.</summary>
    private const int ThreeSegmentPolylines = 297;

    /// <summary>The synthetic grid's voxels a side.</summary>
    private const int SyntheticVoxels = 100;

    /// <summary>The synthetic grid's voxel size in map units.</summary>
    private const double VoxelSize = 128;

    /// <summary>The synthetic stroke width in DIPs.</summary>
    private const float SyntheticStrokeWidth = 2;

    /// <summary>The pan circle's radius as a fraction of the bounds' shorter side.</summary>
    private const double PanRadius = .1;

    /// <summary>The optional word that may open the bounds record, as the Arena thin-wall census writes it.</summary>
    private const string BoundsKeyword = "bounds";

    /// <summary>The offscreen target's width, a 1080p screen.</summary>
    private const int ScreenWidth = 1920;

    /// <summary>The offscreen target's height, a 1080p screen.</summary>
    private const int ScreenHeight = 1080;

    /// <summary>The offscreen views drawn before timing starts, each with and without the shapes.</summary>
    private const int WarmFrames = 10;

    /// <summary>The offscreen views timed, each with and without the shapes: one circle of the pan.</summary>
    private const int TimedFrames = 120;

    /// <summary>The most a named list's shapes may add to the median offscreen frame, in milliseconds.</summary>
    private const double FrameBudget = 8;

    /// <summary>The channel difference, of 255, above which a compared pixel counts as differing.</summary>
    private const int PixelNoise = 16;

    /// <summary>
    ///     The most any channel of the cached drawing may differ from the per-shape drawing, of 255: union instead of
    ///     compounded coverage moves an edge pixel by at most a quarter of the contrast, 64, plus 8 for tessellation.
    /// </summary>
    private const int MaximumPixelDifference = 72;

    /// <summary>The largest share of the pixels either image draws that may differ by more than <see cref="PixelNoise" />.</summary>
    private const double MaximumDifferingShare = .05;

    /// <summary>How long the untimed warm-up pan runs.</summary>
    private static readonly TimeSpan WarmUpDuration = TimeSpan.FromSeconds(2);

    /// <summary>How long each timed pan runs.</summary>
    private static readonly TimeSpan PanDuration = TimeSpan.FromSeconds(10);

    /// <summary>How long one circle of the pan takes.</summary>
    private static readonly TimeSpan PanPeriod = TimeSpan.FromSeconds(5);

    /// <summary>How long a pan may wait for composition frames beyond its duration before it reports what it saw.</summary>
    private static readonly TimeSpan PanGrace = TimeSpan.FromSeconds(20);

    /// <summary>The field separators of the file format.</summary>
    private static readonly char[] Separators = [' ', '\t'];

    /// <summary>The densities the pixels are compared at: 96 DPI, where a DIP is a pixel, and 144 DPI.</summary>
    private static readonly float[] ComparisonDpis = [96, 144];

    /// <summary>The thin-wall styles: doors amber, see-through walls light blue, edges and diagonals white at 0.9.</summary>
    private static readonly Vector4[] Styles =
        [new Vector4(1, .75f, .3f, 1), new Vector4(.45f, .8f, 1, 1), new Vector4(1, 1, 1, .9f)];

    /// <summary>Reads the named list, or builds the synthetic one.</summary>
    /// <param name="path">The plain-text shape list, or null for the synthetic list.</param>
    /// <returns>The list.</returns>
    /// <exception cref="InvalidDataException">The file is malformed or has no bounds record.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    internal static ShapeList Load(string? path)
    {
        return path is null ? Synthetic() : Read(path);
    }

    /// <summary>Builds the stress entry's layers: the checkerboard raster over the bounds, declared premultiplied, then the shapes.</summary>
    /// <param name="list">The shape list.</param>
    /// <returns>The layers.</returns>
    internal static MapLayer[] Layers(ShapeList list)
    {
        var image = new DecodedImage(RasterTexels, RasterTexels,
            WorldViewerProbeSampling.CheckerboardPixels(RasterTexels));
        var raster = new MapRaster(image, list.Bounds) { Alpha = MapRasterAlpha.Premultiplied };
        return
        [
            new MapLayer("checkerboard", "Checkerboard", [raster], []),
            new MapLayer(ShapesLayerId, "Shapes (" + list.Origin + ")", [], list.Shapes)
        ];
    }

    /// <summary>
    ///     Opens the stress entry, frames it, pans at fit with the shapes and without them, then times the drawing
    ///     offscreen at 1080p fit through the renderer and through the copy of its earlier drawing, and compares their
    ///     pixels at 96 and 144 DPI.
    /// </summary>
    /// <param name="host">The probe's world viewer host.</param>
    /// <param name="trace">The receipt.</param>
    /// <param name="namedList">
    ///     Whether the list was named on the command line, which makes its offscreen frame cost a gate instead of a
    ///     record.
    /// </param>
    /// <returns>The stage.</returns>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace, bool namedList)
    {
        var opened = await host.SelectEntryAsync(EntryId);
        var map = host.Map;
        var laidOut = await WorldViewerProbeWindow.WaitUntilAsync(() => map.ViewState is not null);
        var document = host.MapPresentation?.Document;
        var layer = document?.Layers.FirstOrDefault(static candidate =>
            string.Equals(candidate.Id, ShapesLayerId, StringComparison.Ordinal));
        if (!opened || !laidOut || document is null || layer is null)
        {
            var status = WorldViewerProbeWindow.Find<TextBlock>(host, "World.Status")?.Text;
            trace.Check("shape-stress-entry-opens", false,
                Invariant($"opened={opened}; laidOut={laidOut}; entry={host.CurrentEntry?.Id}; status={status}"));
            return;
        }

        trace.Check("shape-stress-entry-opens", true,
            Invariant($"{layer.Label}: {layer.Shapes.Count} shapes, {layer.Shapes.Sum(Segments)} segments"));
        map.FrameArea(document.Bounds);
        var fit = map.ViewState?.Scale ?? 1;
        _ = await PanAsync(map, document.Bounds, fit, WarmUpDuration);
        var drawn = await PanAsync(map, document.Bounds, fit, PanDuration);
        map.SetLayerVisibility(ShapesLayerId, false);
        var bare = await PanAsync(map, document.Bounds, fit, PanDuration);
        map.SetLayerVisibility(ShapesLayerId, true);
        trace.Check("shape-stress-pan-with-shapes", drawn.Frames >= MinimumFrames, Describe(drawn, fit));
        trace.Check("shape-stress-pan-without-shapes", bare.Frames >= MinimumFrames, Describe(bare, fit));
        trace.Check("shape-stress-added-frame-time", drawn.Frames >= MinimumFrames && bare.Frames >= MinimumFrames,
            Invariant(
                $"added p50={drawn.Median - bare.Median:0.00} ms; added p95={drawn.Slow - bare.Slow:0.00} ms; composition period={bare.Median:0.00} ms (the bare pan's p50; intervals come in whole periods, so a draw that fits one adds nothing here); the frame budget is judged by shape-stress-offscreen-frame-cost"));
        MapDocument stressDocument = document;
        MapLayer shapesLayer = layer;
        var offscreen = await Task.Run(() => TimeOffscreen(stressDocument, shapesLayer));
        var added = offscreen.Drawn.Median - offscreen.Bare.Median;
        trace.Check("shape-stress-offscreen-frame-cost", !namedList || added <= FrameBudget,
            Invariant(
                $"through the map renderer: with shapes p50={offscreen.Drawn.Median:0.00} ms p95={offscreen.Drawn.Slow:0.00} ms; without p50={offscreen.Bare.Median:0.00} ms p95={offscreen.Bare.Slow:0.00} ms; added p50={added:0.00} ms p95={offscreen.Drawn.Slow - offscreen.Bare.Slow:0.00} ms; shapes drawn as {offscreen.Counts}; budget={FrameBudget} ms at {ScreenWidth}x{ScreenHeight} fit, {offscreen.Scale:0.######} pixels a unit, raster {offscreen.Mode}; frames={offscreen.Drawn.Frames} each; {(namedList ? "gated: the named list" : "recorded only: the synthetic list")}"));
        var referenceAdded = offscreen.ReferenceDrawn.Median - offscreen.ReferenceBare.Median;
        trace.Check("shape-stress-offscreen-reference-cost", offscreen.ReferenceDrawn.Frames == TimedFrames,
            Invariant(
                $"the renderer's earlier drawing (this probe's copy: one path geometry per shape and frame), recorded only: with shapes p50={offscreen.ReferenceDrawn.Median:0.00} ms p95={offscreen.ReferenceDrawn.Slow:0.00} ms; without p50={offscreen.ReferenceBare.Median:0.00} ms p95={offscreen.ReferenceBare.Slow:0.00} ms; added p50={referenceAdded:0.00} ms p95={offscreen.ReferenceDrawn.Slow - offscreen.ReferenceBare.Slow:0.00} ms; frames={offscreen.ReferenceDrawn.Frames} each, interleaved with the renderer's"));
        foreach (var dpi in ComparisonDpis)
        {
            var comparison = await Task.Run(() => ComparePixels(stressDocument, shapesLayer, dpi));
            trace.Check(Invariant($"shape-stress-offscreen-pixels-{dpi:0}dpi"), comparison.Passed,
                comparison.DescribeComparison());
        }
    }

    /// <summary>Counts a shape's straight segments: a polyline's point count less one, a polygon's point count, a rectangle's four.</summary>
    /// <param name="shape">The shape.</param>
    /// <returns>The segments; an ellipse has none.</returns>
    private static long Segments(MapShape shape)
    {
        return shape.Kind switch
        {
            MapShapeKind.Polyline => shape.Points.Count - 1,
            MapShapeKind.Polygon => shape.Points.Count,
            MapShapeKind.Rectangle => 4,
            _ => 0
        };
    }

    /// <summary>Pans the view around the bounds' center for a while, recording every composition frame.</summary>
    /// <param name="map">The map.</param>
    /// <param name="bounds">The map bounds.</param>
    /// <param name="scale">The fit scale, kept throughout.</param>
    /// <param name="duration">How long the pan runs.</param>
    /// <returns>The frame statistics.</returns>
    private static async Task<PanTimes> PanAsync(MapPreviewControl map, MapRectangle bounds, double scale,
        TimeSpan duration)
    {
        var stamps = new List<long>(4096);
        var radius = Math.Min(bounds.Width, bounds.Height) * PanRadius;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = Stopwatch.GetTimestamp();
        EventHandler<object> onRendering = (_, _) =>
        {
            if (completion.Task.IsCompleted) return;
            var now = Stopwatch.GetTimestamp();
            stamps.Add(now);
            var elapsed = Stopwatch.GetElapsedTime(started, now);
            if (elapsed >= duration)
            {
                completion.TrySetResult();
                return;
            }

            var angle = 2 * Math.PI * elapsed.TotalSeconds / PanPeriod.TotalSeconds;
            map.TrySetView(new MapPoint(bounds.Center.X + radius * Math.Cos(angle),
                bounds.Center.Y + radius * Math.Sin(angle)), scale);
        };
        CompositionTarget.Rendering += onRendering;
        try
        {
            await Task.WhenAny(completion.Task, Task.Delay(duration + PanGrace));
        }
        finally
        {
            CompositionTarget.Rendering -= onRendering;
        }

        return PanTimes.From(stamps);
    }

    /// <summary>Formats one pan's statistics for a receipt line.</summary>
    /// <param name="times">The statistics.</param>
    /// <param name="scale">The fit scale.</param>
    /// <returns>The text.</returns>
    private static string Describe(PanTimes times, double scale)
    {
        return Invariant(
            $"frames={times.Frames}; fps={times.FramesPerSecond:0.0}; p50={times.Median:0.00} ms; p95={times.Slow:0.00} ms; scale={scale:0.######} DIPs a unit");
    }

    /// <summary>
    ///     Times the drawing offscreen at 1080p fit, view by view with the shapes and without them, through the map's
    ///     renderer and through the copy of its earlier drawing.
    /// </summary>
    /// <param name="document">The stress entry's document.</param>
    /// <param name="layer">Its shapes layer.</param>
    /// <returns>The timings.</returns>
    private static OffscreenTimes TimeOffscreen(MapDocument document, MapLayer layer)
    {
        var options = MapViewOptions.WorldMap;
        var bounds = document.Bounds;
        var scale = FitScale(bounds, ScreenWidth, ScreenHeight, options);
        var mode = MapRasterSampling.Choose(RasterTexels / bounds.Width, RasterTexels / bounds.Height, scale, false,
            MapRasterDrawKind.Placed);
        var layout = new OffscreenLayout(bounds, layer.Shapes, MeasureExtents(layer.Shapes), mode,
            ToColor(options.BackgroundColor));
        using var device = new CanvasDevice();
        using var checker = CanvasBitmap.CreateFromBytes(device,
            WorldViewerProbeSampling.CheckerboardPixels(RasterTexels), RasterTexels, RasterTexels,
            DirectXPixelFormat.R8G8B8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
        using var target = new CanvasRenderTarget(device, ScreenWidth, ScreenHeight, 96);
        using var renderer = new MapRendererHandle();
        var withShapes = MapRendererHandle.CreateFrame(LayerIds(document, null), options);
        var withoutShapes = MapRendererHandle.CreateFrame(LayerIds(document, ShapesLayerId), options);
        var drawn = new List<double>(TimedFrames);
        var bare = new List<double>(TimedFrames);
        var referenceDrawn = new List<double>(TimedFrames);
        var referenceBare = new List<double>(TimedFrames);
        var counts = default(ShapeCounts);
        for (var frame = 0; frame < WarmFrames + TimedFrames; frame++)
        {
            var view = OffscreenView(bounds, scale, frame);
            var shapesFirst = (frame & 1) == 0;
            var first = TimeRendererFrame(target, renderer, document, view, shapesFirst ? withShapes : withoutShapes);
            if (shapesFirst) counts = renderer.Counts;
            var second = TimeRendererFrame(target, renderer, document, view, shapesFirst ? withoutShapes : withShapes);
            if (!shapesFirst) counts = renderer.Counts;
            var referenceFirst = TimeReferenceFrame(target, checker, layout, view, shapesFirst);
            var referenceSecond = TimeReferenceFrame(target, checker, layout, view, !shapesFirst);
            if (frame < WarmFrames) continue;
            drawn.Add(shapesFirst ? first : second);
            bare.Add(shapesFirst ? second : first);
            referenceDrawn.Add(shapesFirst ? referenceFirst : referenceSecond);
            referenceBare.Add(shapesFirst ? referenceSecond : referenceFirst);
        }

        return new OffscreenTimes(new FrameTimesPair(FrameTimes.From(drawn), FrameTimes.From(bare)),
            new FrameTimesPair(FrameTimes.From(referenceDrawn), FrameTimes.From(referenceBare)), scale, mode, counts);
    }

    /// <summary>The scale a view of the bounds fits at under the options, clamped as the control clamps it.</summary>
    /// <param name="bounds">The map bounds.</param>
    /// <param name="width">The viewport width in DIPs.</param>
    /// <param name="height">The viewport height in DIPs.</param>
    /// <param name="options">The view options.</param>
    /// <returns>The scale in DIPs a map unit.</returns>
    private static double FitScale(MapRectangle bounds, double width, double height, MapViewOptions options)
    {
        return options.ClampScale(MapViewportState.Fit(bounds, width, height, options.FitMargin).Scale);
    }

    /// <summary>Collects the document's layer identities, less one.</summary>
    /// <param name="document">The document.</param>
    /// <param name="excluded">The identity to leave out, or null for none.</param>
    /// <returns>The visible layer set.</returns>
    private static HashSet<string> LayerIds(MapDocument document, string? excluded)
    {
        return document.Layers.Select(static candidate => candidate.Id)
            .Where(id => !string.Equals(id, excluded, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    ///     Draws the shapes alone at fit at one density three ways (the renderer's first frame at the scale, its second,
    ///     and the copy of the earlier drawing) plus the copy moved one device pixel right, and compares them.
    /// </summary>
    /// <param name="document">The stress entry's document.</param>
    /// <param name="layer">Its shapes layer.</param>
    /// <param name="dpi">The target's density; its size is always 1920 x 1080 pixels.</param>
    /// <returns>The comparison.</returns>
    private static PixelComparison ComparePixels(MapDocument document, MapLayer layer, float dpi)
    {
        var options = MapViewOptions.WorldMap;
        var bounds = document.Bounds;
        var width = ScreenWidth * 96d / dpi;
        var height = ScreenHeight * 96d / dpi;
        var view = new MapViewportState(bounds.Center, FitScale(bounds, width, height, options), width, height);
        var mode = MapRasterSampling.Choose(RasterTexels / bounds.Width, RasterTexels / bounds.Height,
            view.Scale * dpi / 96, false, MapRasterDrawKind.Placed);
        var layout = new OffscreenLayout(bounds, layer.Shapes, MeasureExtents(layer.Shapes), mode,
            ToColor(options.BackgroundColor));
        using var device = new CanvasDevice();
        using var target = new CanvasRenderTarget(device, (float)width, (float)height, dpi);
        using var renderer = new MapRendererHandle();
        var shapesOnly = MapRendererHandle.CreateFrame(new HashSet<string>(StringComparer.Ordinal) { ShapesLayerId },
            options);
        var perFrame = RendererPixels(target, renderer, document, view, shapesOnly);
        var perFrameCounts = renderer.Counts;
        var cached = RendererPixels(target, renderer, document, view, shapesOnly);
        var cachedCounts = renderer.Counts;
        var reference = ReferencePixels(target, layout, view);
        var moved = ReferencePixels(target, layout, view.Pan(96d / dpi, 0));
        var pixelWidth = (int)target.SizeInPixels.Width;
        var setup = Invariant(
            $"{dpi:0} DPI, {width:0}x{height:0} DIPs, {pixelWidth}x{target.SizeInPixels.Height} pixels, fit at {view.Scale:0.######} DIPs a unit");
        return new PixelComparison(setup,
            PixelDifference.Measure(perFrame, reference, layout.Background, pixelWidth),
            PixelDifference.Measure(cached, reference, layout.Background, pixelWidth),
            PixelDifference.Measure(moved, reference, layout.Background, pixelWidth), perFrameCounts, cachedCounts);
    }

    /// <summary>Draws one frame through the renderer and reads the whole target back.</summary>
    /// <param name="target">The target.</param>
    /// <param name="renderer">The renderer.</param>
    /// <param name="document">The document.</param>
    /// <param name="view">The view.</param>
    /// <param name="frame">The renderer frame (<see cref="MapRendererHandle.CreateFrame" />).</param>
    /// <returns>The target's B8G8R8A8 premultiplied pixels.</returns>
    private static byte[] RendererPixels(CanvasRenderTarget target, MapRendererHandle renderer, MapDocument document,
        MapViewportState view, object frame)
    {
        using (var drawing = target.CreateDrawingSession())
        {
            renderer.Draw(target.Device, drawing, document, view, frame);
        }

        return target.GetPixelBytes();
    }

    /// <summary>Draws the shapes alone through the copy of the earlier drawing and reads the whole target back.</summary>
    /// <param name="target">The target.</param>
    /// <param name="layout">The fixed inputs.</param>
    /// <param name="view">The view.</param>
    /// <returns>The target's B8G8R8A8 premultiplied pixels.</returns>
    private static byte[] ReferencePixels(CanvasRenderTarget target, OffscreenLayout layout, MapViewportState view)
    {
        using (var drawing = target.CreateDrawingSession())
        {
            drawing.Clear(layout.Background);
            DrawShapes(target.Device, drawing, layout, view);
        }

        return target.GetPixelBytes();
    }

    /// <summary>One offscreen frame's view: the fit scale, centered on the pan circle at the frame's angle.</summary>
    /// <param name="bounds">The map bounds.</param>
    /// <param name="scale">The fit scale.</param>
    /// <param name="frame">The frame number; <see cref="TimedFrames" /> frames make one circle.</param>
    /// <returns>The view.</returns>
    private static MapViewportState OffscreenView(MapRectangle bounds, double scale, int frame)
    {
        var radius = Math.Min(bounds.Width, bounds.Height) * PanRadius;
        var angle = 2 * Math.PI * frame / TimedFrames;
        return new MapViewportState(new MapPoint(bounds.Center.X + radius * Math.Cos(angle),
            bounds.Center.Y + radius * Math.Sin(angle)), scale, ScreenWidth, ScreenHeight);
    }

    /// <summary>
    ///     Draws one offscreen frame through the renderer and times it, waiting for the GPU by reading one pixel back.
    /// </summary>
    /// <param name="target">The 1080p target.</param>
    /// <param name="renderer">The renderer.</param>
    /// <param name="document">The stress entry's document.</param>
    /// <param name="view">The frame's view.</param>
    /// <param name="frame">The renderer frame: every layer, or every layer but the shapes.</param>
    /// <returns>The frame time in milliseconds.</returns>
    private static double TimeRendererFrame(CanvasRenderTarget target, MapRendererHandle renderer,
        MapDocument document, MapViewportState view, object frame)
    {
        var started = Stopwatch.GetTimestamp();
        using (var drawing = target.CreateDrawingSession())
        {
            renderer.Draw(target.Device, drawing, document, view, frame);
        }

        _ = target.GetPixelBytes(0, 0, 1, 1);
        return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

    /// <summary>
    ///     Draws one offscreen frame through the copy of the earlier drawing and times it, waiting for the GPU by reading
    ///     one pixel back.
    /// </summary>
    /// <param name="target">The 1080p target.</param>
    /// <param name="checker">The uploaded checkerboard.</param>
    /// <param name="layout">The frame's fixed inputs.</param>
    /// <param name="view">The frame's view.</param>
    /// <param name="withShapes">Whether the shapes are drawn over the checkerboard.</param>
    /// <returns>The frame time in milliseconds.</returns>
    private static double TimeReferenceFrame(CanvasRenderTarget target, CanvasBitmap checker, OffscreenLayout layout,
        MapViewportState view, bool withShapes)
    {
        var started = Stopwatch.GetTimestamp();
        using (var drawing = target.CreateDrawingSession())
        {
            drawing.Clear(layout.Background);
            DrawRaster(drawing, checker, layout, view);
            if (withShapes) DrawShapes(target.Device, drawing, layout, view);
        }

        _ = target.GetPixelBytes(0, 0, 1, 1);
        return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

    /// <summary>
    ///     Draws the checkerboard as the renderer places a raster, at 96 DPI where a DIP is a pixel: each edge rounded to
    ///     the nearest whole pixel, half up, then clipped to the target, with the source following the snapped rectangle.
    /// </summary>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="checker">The uploaded checkerboard.</param>
    /// <param name="layout">The frame's fixed inputs.</param>
    /// <param name="view">The frame's view.</param>
    private static void DrawRaster(CanvasDrawingSession drawing, CanvasBitmap checker, OffscreenLayout layout,
        MapViewportState view)
    {
        var near = view.ToScreen(new MapPoint(layout.Bounds.X, layout.Bounds.Y));
        var far = view.ToScreen(new MapPoint(layout.Bounds.Right, layout.Bounds.Bottom));
        var left = Math.Floor(near.X + .5);
        var top = Math.Floor(near.Y + .5);
        var right = Math.Floor(far.X + .5);
        var bottom = Math.Floor(far.Y + .5);
        var visibleLeft = Math.Max(left, 0);
        var visibleTop = Math.Max(top, 0);
        var visibleRight = Math.Min(right, ScreenWidth);
        var visibleBottom = Math.Min(bottom, ScreenHeight);
        if (visibleRight <= visibleLeft || visibleBottom <= visibleTop) return;
        var texelsPerPixelX = RasterTexels / (right - left);
        var texelsPerPixelY = RasterTexels / (bottom - top);
        drawing.DrawImage(checker,
            new Rect(visibleLeft, visibleTop, visibleRight - visibleLeft, visibleBottom - visibleTop),
            new Rect((visibleLeft - left) * texelsPerPixelX, (visibleTop - top) * texelsPerPixelY,
                (visibleRight - visibleLeft) * texelsPerPixelX, (visibleBottom - visibleTop) * texelsPerPixelY), 1,
            WorldViewerProbeSampling.Native(layout.Mode));
    }

    /// <summary>Strokes every shape the earlier renderer did not cull, in order: the reference drawing.</summary>
    /// <param name="device">The target's device, for the path geometries.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="layout">The frame's fixed inputs.</param>
    /// <param name="view">The frame's view.</param>
    private static void DrawShapes(CanvasDevice device, CanvasDrawingSession drawing, OffscreenLayout layout,
        MapViewportState view)
    {
        var topLeft = view.ToMap(new MapPoint(0, 0));
        var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
        for (var index = 0; index < layout.Shapes.Count; index++)
        {
            var shape = layout.Shapes[index];
            if (IsShapeVisible(shape, layout.Extents[index], topLeft, bottomRight, view.Scale))
                DrawShape(device, drawing, shape, view);
        }
    }

    /// <summary>
    ///     Culls a shape as the renderer does: with neither a visible stroke nor a visible fill it draws nothing, and
    ///     otherwise its cached extent, padded by ten stroke widths and one DIP, must reach the view.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <param name="extent">Its point extent.</param>
    /// <param name="topLeft">The view's top left corner in map units.</param>
    /// <param name="bottomRight">The view's bottom right corner in map units.</param>
    /// <param name="scale">The view scale in DIPs a map unit.</param>
    /// <returns>Whether the shape is drawn.</returns>
    private static bool IsShapeVisible(MapShape shape, ShapeExtent extent, MapPoint topLeft, MapPoint bottomRight,
        double scale)
    {
        var hasStroke = shape.StrokeWidth > 0 && shape.Stroke.W > 0;
        if (!hasStroke && shape.Fill is not { W: > 0 }) return false;
        var padding = ((hasStroke ? (double)shape.StrokeWidth * 10 : 0) + 1) / scale;
        return extent.MaxX + padding >= topLeft.X && extent.MinX - padding <= bottomRight.X &&
               extent.MaxY + padding >= topLeft.Y && extent.MinY - padding <= bottomRight.Y;
    }

    /// <summary>
    ///     Draws one shape as the earlier renderer did, and as its per-frame path still does: a rectangle or an ellipse
    ///     directly, any other kind as one path geometry built from its points on screen, closed for a polygon, then filled
    ///     and stroked at its width.
    /// </summary>
    /// <param name="device">The device the geometry is built on.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="shape">The shape.</param>
    /// <param name="view">The frame's view.</param>
    private static void DrawShape(CanvasDevice device, CanvasDrawingSession drawing, MapShape shape,
        MapViewportState view)
    {
        var stroke = ToColor(shape.Stroke);
        var width = shape.StrokeWidth;
        if (shape.Kind is MapShapeKind.Rectangle or MapShapeKind.Ellipse)
        {
            var first = view.ToScreen(shape.Points[0]);
            var last = view.ToScreen(shape.Points[1]);
            var rect = new Rect(Math.Min(first.X, last.X), Math.Min(first.Y, last.Y), Math.Abs(last.X - first.X),
                Math.Abs(last.Y - first.Y));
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
            var point = view.ToScreen(shape.Points[index]);
            builder.AddLine((float)point.X, (float)point.Y);
        }

        builder.EndFigure(shape.Kind == MapShapeKind.Polygon ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        using var geometry = CanvasGeometry.CreatePath(builder);
        if (shape.Fill is { } polygonFill) drawing.FillGeometry(geometry, ToColor(polygonFill));
        if (width > 0) drawing.DrawGeometry(geometry, stroke, width);
    }

    /// <summary>Measures every shape's point extent once, as the renderer caches it on its first draw.</summary>
    /// <param name="shapes">The shapes.</param>
    /// <returns>The extents, in the shapes' order.</returns>
    private static ShapeExtent[] MeasureExtents(IReadOnlyList<MapShape> shapes)
    {
        var extents = new ShapeExtent[shapes.Count];
        for (var index = 0; index < extents.Length; index++)
        {
            var points = shapes[index].Points;
            var (minX, minY, maxX, maxY) = (points[0].X, points[0].Y, points[0].X, points[0].Y);
            for (var point = 1; point < points.Count; point++)
            {
                minX = Math.Min(minX, points[point].X);
                minY = Math.Min(minY, points[point].Y);
                maxX = Math.Max(maxX, points[point].X);
                maxY = Math.Max(maxY, points[point].Y);
            }

            extents[index] = new ShapeExtent(minX, minY, maxX, maxY);
        }

        return extents;
    }

    /// <summary>Converts a straight-alpha normalized color to native byte channels, as the renderer does.</summary>
    /// <param name="value">The color.</param>
    /// <returns>The native color.</returns>
    private static Color ToColor(Vector4 value)
    {
        return Color.FromArgb((byte)MathF.Round(value.W * 255), (byte)MathF.Round(value.X * 255),
            (byte)MathF.Round(value.Y * 255), (byte)MathF.Round(value.Z * 255));
    }

    /// <summary>Builds the synthetic list.</summary>
    /// <returns>The list.</returns>
    private static ShapeList Synthetic()
    {
        var shapes = new MapShape[SyntheticShapes];
        var polylines = 0;
        for (var index = 0; index < shapes.Length; index++)
        {
            var column = index * 37 % 97;
            var row = index * 59 % 97;
            var stroke = Styles[index % Styles.Length];
            if (index % 5 == 0)
            {
                shapes[index] = VoxelOutline(column, row, stroke);
                continue;
            }

            shapes[index] = Staircase(column, row, polylines < ThreeSegmentPolylines ? 3 : 4, stroke);
            polylines++;
        }

        var side = SyntheticVoxels * VoxelSize;
        return new ShapeList(new MapRectangle(0, 0, side, side), shapes, "synthetic");
    }

    /// <summary>Outlines one voxel as an unfilled square.</summary>
    /// <param name="column">The voxel column.</param>
    /// <param name="row">The voxel row.</param>
    /// <param name="stroke">The stroke color.</param>
    /// <returns>The polygon.</returns>
    private static MapShape VoxelOutline(int column, int row, Vector4 stroke)
    {
        var x = column * VoxelSize;
        var y = row * VoxelSize;
        return new MapShape(MapShapeKind.Polygon,
            [new MapPoint(x, y), new MapPoint(x + VoxelSize, y), new MapPoint(x + VoxelSize, y + VoxelSize),
                new MapPoint(x, y + VoxelSize)], stroke, strokeWidth: SyntheticStrokeWidth);
    }

    /// <summary>Draws a staircase along voxel edges, alternating one voxel east and one voxel south.</summary>
    /// <param name="column">The starting voxel column.</param>
    /// <param name="row">The starting voxel row.</param>
    /// <param name="segments">The segments.</param>
    /// <param name="stroke">The stroke color.</param>
    /// <returns>The polyline.</returns>
    private static MapShape Staircase(int column, int row, int segments, Vector4 stroke)
    {
        var points = new MapPoint[segments + 1];
        var x = column * VoxelSize;
        var y = row * VoxelSize;
        points[0] = new MapPoint(x, y);
        for (var segment = 1; segment <= segments; segment++)
        {
            if ((segment & 1) == 1) x += VoxelSize;
            else y += VoxelSize;
            points[segment] = new MapPoint(x, y);
        }

        return new MapShape(MapShapeKind.Polyline, points, stroke, strokeWidth: SyntheticStrokeWidth);
    }

    /// <summary>Reads a plain-text shape list.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The list, named by the file's name.</returns>
    /// <exception cref="InvalidDataException">A record is malformed, or no bounds record precedes the shapes.</exception>
    private static ShapeList Read(string path)
    {
        MapRectangle? bounds = null;
        var shapes = new List<MapShape>();
        var number = 0;
        foreach (var line in File.ReadLines(path))
        {
            number++;
            var fields = line.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0 || fields[0].StartsWith('#')) continue;
            if (bounds is null) bounds = ReadBounds(fields, number);
            else shapes.Add(ReadShape(fields, number));
        }

        return bounds is { } area
            ? new ShapeList(area, shapes, Path.GetFileName(path))
            : throw new InvalidDataException("The shape list " + path + " has no bounds record.");
    }

    /// <summary>Parses the bounds record, with or without the word <c>bounds</c> before its four numbers.</summary>
    /// <param name="fields">The record's fields, at least one.</param>
    /// <param name="line">The line number, for messages.</param>
    /// <returns>The bounds.</returns>
    private static MapRectangle ReadBounds(string[] fields, int line)
    {
        var first = string.Equals(fields[0], BoundsKeyword, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if (fields.Length - first != 4)
            throw Malformed(line, "the bounds record needs x, y, width and height, optionally after the word bounds",
                null);
        try
        {
            return new MapRectangle(ReadNumber(fields[first], line), ReadNumber(fields[first + 1], line),
                ReadNumber(fields[first + 2], line), ReadNumber(fields[first + 3], line));
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw Malformed(line, "the bounds are not a positive finite rectangle", error);
        }
    }

    /// <summary>Parses one shape record.</summary>
    /// <param name="fields">The record's fields.</param>
    /// <param name="line">The line number, for messages.</param>
    /// <returns>The shape.</returns>
    private static MapShape ReadShape(string[] fields, int line)
    {
        if (fields.Length < 8 || (fields.Length - 6) % 2 != 0)
            throw Malformed(line, "a shape needs a kind, four color components, a stroke width and x y pairs", null);
        if (!Enum.TryParse<MapShapeKind>(fields[0], true, out var kind) || !Enum.IsDefined(kind))
            throw Malformed(line, "'" + fields[0] + "' is not a shape kind", null);
        var stroke = new Vector4((float)ReadNumber(fields[1], line), (float)ReadNumber(fields[2], line),
            (float)ReadNumber(fields[3], line), (float)ReadNumber(fields[4], line));
        var width = (float)ReadNumber(fields[5], line);
        var points = new MapPoint[(fields.Length - 6) / 2];
        for (var index = 0; index < points.Length; index++)
            points[index] = new MapPoint(ReadNumber(fields[6 + 2 * index], line),
                ReadNumber(fields[7 + 2 * index], line));
        try
        {
            return new MapShape(kind, points, stroke, strokeWidth: width);
        }
        catch (ArgumentException error)
        {
            throw Malformed(line, error.Message, error);
        }
    }

    /// <summary>Parses one finite number.</summary>
    /// <param name="text">The field.</param>
    /// <param name="line">The line number, for messages.</param>
    /// <returns>The number.</returns>
    private static double ReadNumber(string text, int line)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
               double.IsFinite(value)
            ? value
            : throw Malformed(line, "'" + text + "' is not a finite number", null);
    }

    /// <summary>Builds the error for a malformed record.</summary>
    /// <param name="line">The line number.</param>
    /// <param name="reason">What is wrong.</param>
    /// <param name="inner">The underlying error, if any.</param>
    /// <returns>The error.</returns>
    private static InvalidDataException Malformed(int line, string reason, Exception? inner)
    {
        return new InvalidDataException(Invariant($"Shape list line {line}: {reason}."), inner);
    }

    /// <summary>Formats text invariantly.</summary>
    /// <param name="text">The interpolated text.</param>
    /// <returns>The text.</returns>
    private static string Invariant(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A shape list and where it came from.</summary>
    /// <param name="Bounds">The map bounds.</param>
    /// <param name="Shapes">The shapes, in drawing order.</param>
    /// <param name="Origin">The file name, or "synthetic".</param>
    internal sealed record ShapeList(MapRectangle Bounds, IReadOnlyList<MapShape> Shapes, string Origin);

    /// <summary>What every offscreen frame draws.</summary>
    /// <param name="Bounds">The map bounds the checkerboard covers.</param>
    /// <param name="Shapes">The shapes, in drawing order.</param>
    /// <param name="Extents">Each shape's point extent, cached as the renderer caches it.</param>
    /// <param name="Mode">The checkerboard's mode by the sampling rule at the fit scale.</param>
    /// <param name="Background">The map's solid background.</param>
    private sealed record OffscreenLayout(
        MapRectangle Bounds,
        IReadOnlyList<MapShape> Shapes,
        ShapeExtent[] Extents,
        MapRasterInterpolation Mode,
        Color Background);

    /// <summary>A shape's point extent in map units.</summary>
    /// <param name="MinX">The smallest x.</param>
    /// <param name="MinY">The smallest y.</param>
    /// <param name="MaxX">The largest x.</param>
    /// <param name="MaxY">The largest y.</param>
    private readonly record struct ShapeExtent(double MinX, double MinY, double MaxX, double MaxY);

    /// <summary>The offscreen timing, with the shapes and without them, through the renderer and the copy.</summary>
    /// <param name="Renderer">The renderer's frames.</param>
    /// <param name="Reference">The copy's frames.</param>
    /// <param name="Scale">The fit scale on the 1080p target, in pixels a map unit.</param>
    /// <param name="Mode">The checkerboard's mode at that scale.</param>
    /// <param name="Counts">How the renderer drew the shapes in its last timed frame with them.</param>
    private readonly record struct OffscreenTimes(
        FrameTimesPair Renderer,
        FrameTimesPair Reference,
        double Scale,
        MapRasterInterpolation Mode,
        ShapeCounts Counts)
    {
        /// <summary>Gets the renderer's frames with the shapes.</summary>
        internal FrameTimes Drawn => Renderer.Drawn;

        /// <summary>Gets the renderer's frames without them.</summary>
        internal FrameTimes Bare => Renderer.Bare;

        /// <summary>Gets the copy's frames with the shapes.</summary>
        internal FrameTimes ReferenceDrawn => Reference.Drawn;

        /// <summary>Gets the copy's frames without them.</summary>
        internal FrameTimes ReferenceBare => Reference.Bare;
    }

    /// <summary>One drawing's frames with the shapes and without them.</summary>
    /// <param name="Drawn">The frames with the shapes.</param>
    /// <param name="Bare">The frames without them.</param>
    private readonly record struct FrameTimesPair(FrameTimes Drawn, FrameTimes Bare);

    /// <summary>How the renderer drew one frame's shapes.</summary>
    /// <param name="Merged">Merged batches drawn from cached geometry.</param>
    /// <param name="Separate">Separate shapes drawn from cached geometry.</param>
    /// <param name="PerFrame">Shapes drawn through a path built that frame.</param>
    private readonly record struct ShapeCounts(int Merged, int Separate, int PerFrame)
    {
        /// <summary>Gets the draws from cached geometry.</summary>
        internal int Cached => Merged + Separate;

        /// <summary>Formats the counts for a receipt line.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Invariant(
                $"{Merged} merged batches, {Separate} separate shapes, {PerFrame} shapes on the per-frame path");
        }
    }

    /// <summary>How one drawing's pixels differ from the reference drawing's.</summary>
    /// <param name="Drawn">The pixels either image draws: any channel off the background.</param>
    /// <param name="Differing">The pixels with a channel more than <see cref="PixelNoise" /> off.</param>
    /// <param name="Maximum">The largest channel difference, of 255.</param>
    /// <param name="WorstX">The column of the first pixel with the largest difference.</param>
    /// <param name="WorstY">The row of that pixel.</param>
    private readonly record struct PixelDifference(long Drawn, long Differing, int Maximum, int WorstX, int WorstY)
    {
        /// <summary>Gets the differing pixels' share of the drawn pixels.</summary>
        internal double Share => Drawn == 0 ? 0 : (double)Differing / Drawn;

        /// <summary>
        ///     Gets whether the difference is within the rule: no channel more than
        ///     <see cref="MaximumPixelDifference" /> off, and at most <see cref="MaximumDifferingShare" /> of the drawn
        ///     pixels more than <see cref="PixelNoise" /> off.
        /// </summary>
        internal bool Accepted => Maximum <= MaximumPixelDifference && Differing <= MaximumDifferingShare * Drawn;

        /// <summary>Compares two read-backs of one target.</summary>
        /// <param name="candidate">The candidate's B8G8R8A8 pixels.</param>
        /// <param name="reference">The reference's pixels, the same size.</param>
        /// <param name="background">The color both cleared to.</param>
        /// <param name="width">The target's width in pixels.</param>
        /// <returns>The difference.</returns>
        internal static PixelDifference Measure(byte[] candidate, byte[] reference, Color background, int width)
        {
            long drawn = 0;
            long differing = 0;
            var maximum = 0;
            var worst = 0;
            for (var offset = 0; offset + 3 < reference.Length; offset += 4)
            {
                if (!IsBackground(reference, offset, background) || !IsBackground(candidate, offset, background))
                    drawn++;
                var difference = 0;
                for (var channel = 0; channel < 4; channel++)
                {
                    difference = Math.Max(difference,
                        Math.Abs(candidate[offset + channel] - reference[offset + channel]));
                }

                if (difference > PixelNoise) differing++;
                if (difference <= maximum) continue;
                maximum = difference;
                worst = offset / 4;
            }

            return new PixelDifference(drawn, differing, maximum, worst % width, worst / width);
        }

        /// <summary>Formats the difference for a receipt line.</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return Invariant(
                $"max {Maximum} of 255 (first at {WorstX},{WorstY}), {Differing} of {Drawn} drawn pixels more than {PixelNoise} off ({Share * 100:0.00}%)");
        }

        /// <summary>Checks whether a pixel is the cleared background.</summary>
        /// <param name="pixels">B8G8R8A8 pixels.</param>
        /// <param name="offset">The pixel's byte offset.</param>
        /// <param name="background">The background color, opaque, so its premultiplied bytes are its own.</param>
        /// <returns>True when every channel equals the background's.</returns>
        private static bool IsBackground(byte[] pixels, int offset, Color background)
        {
            return pixels[offset] == background.B && pixels[offset + 1] == background.G &&
                   pixels[offset + 2] == background.R && pixels[offset + 3] == background.A;
        }
    }

    /// <summary>One density's pixel comparison.</summary>
    /// <param name="Setup">The density, sizes and scale, for the receipt.</param>
    /// <param name="PerFrame">The renderer's first frame at the scale against the copy.</param>
    /// <param name="Cached">The renderer's second frame against the copy.</param>
    /// <param name="Moved">The control: the copy moved one device pixel right against the copy.</param>
    /// <param name="PerFrameCounts">How the first frame drew the shapes.</param>
    /// <param name="CachedCounts">How the second frame drew them.</param>
    private readonly record struct PixelComparison(
        string Setup,
        PixelDifference PerFrame,
        PixelDifference Cached,
        PixelDifference Moved,
        ShapeCounts PerFrameCounts,
        ShapeCounts CachedCounts)
    {
        /// <summary>Gets whether the first frame took the per-frame path for every shape and equals the copy exactly.</summary>
        internal bool PerFrameExact =>
            PerFrame.Maximum == 0 && PerFrameCounts.Cached == 0 && PerFrameCounts.PerFrame > 0;

        /// <summary>Gets whether the second frame drew every shape from cached geometry within the rule.</summary>
        internal bool CachedWithinRule => Cached.Accepted && CachedCounts.PerFrame == 0 && CachedCounts.Cached > 0;

        /// <summary>Gets whether the comparison passed: both frames as required, and the control rejected.</summary>
        internal bool Passed => PerFrameExact && CachedWithinRule && !Moved.Accepted;

        /// <summary>Formats the comparison for a receipt line.</summary>
        /// <returns>The text.</returns>
        internal string DescribeComparison()
        {
            return Invariant(
                $"{Setup}; the renderer's first frame at the scale ({PerFrameCounts}) against this probe's per-shape copy: {PerFrame}; its second frame ({CachedCounts}) against the copy: {Cached}; control, the copy moved one device pixel right: {Moved}, {(Moved.Accepted ? "accepted, so the rule cannot tell a misplaced stroke from an edge" : "rejected")}; rule: the first frame equal to the copy with no shape from cached geometry, the second within {MaximumPixelDifference} of 255 on every channel with at most {MaximumDifferingShare * 100:0}% of drawn pixels more than {PixelNoise} off and every shape from cached geometry, and the control rejected");
        }
    }

    /// <summary>
    ///     The map control's own renderer, <c>NativeMapRenderer</c>, reached by reflection because Slfx77.Multitool.WinUI
    ///     keeps it internal: the offscreen stage times and compares exactly the drawing that ships.
    /// </summary>
    /// <remarks>
    ///     Only fixed production members are named: the renderer's parameterless constructor, its internal
    ///     <c>Draw(CanvasDevice, CanvasDrawingSession, MapDocument, MapViewportState, Frame, CancellationToken)</c> and
    ///     <c>ShapeCounts</c>, and the nested <c>Frame</c> struct's <c>VisibleLayers</c> and <c>Options</c>; every other
    ///     frame member keeps its default (no categories filter, disabled markers hidden, no grid, no filtering, nothing
    ///     selected or hovered). A renamed member fails the stage with its name. Exceptions from the renderer pass through
    ///     unwrapped.
    /// </remarks>
    private sealed class MapRendererHandle : IDisposable
    {
        private const string RendererName = "Slfx77.Multitool.WinUI.Maps.NativeMapRenderer";

#pragma warning disable S3011 // Fixed production type and internal members; no input controls the reflection.
        private const BindingFlags InternalInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly Type RendererType =
            typeof(MapPreviewControl).Assembly.GetType(RendererName, true) ?? throw new TypeLoadException(RendererName);

        private static readonly Type FrameType = RendererType.GetNestedType("Frame", BindingFlags.NonPublic) ??
                                                 throw new MissingMemberException(RendererName, "Frame");

        private static readonly MethodInfo DrawMethod = RendererType.GetMethod("Draw", InternalInstance, null,
                                                            [
                                                                typeof(CanvasDevice), typeof(CanvasDrawingSession),
                                                                typeof(MapDocument), typeof(MapViewportState),
                                                                FrameType, typeof(CancellationToken)
                                                            ], null) ??
                                                        throw new MissingMethodException(RendererName, "Draw");

        private static readonly PropertyInfo CountsProperty =
            RendererType.GetProperty("ShapeCounts", InternalInstance) ??
            throw new MissingMemberException(RendererName, "ShapeCounts");

        private static readonly PropertyInfo VisibleLayersProperty =
            FrameType.GetProperty("VisibleLayers", InternalInstance) ??
            throw new MissingMemberException(RendererName + ".Frame", "VisibleLayers");

        private static readonly PropertyInfo OptionsProperty = FrameType.GetProperty("Options", InternalInstance) ??
                                                               throw new MissingMemberException(
                                                                   RendererName + ".Frame", "Options");

        private readonly IDisposable _renderer = Activator.CreateInstance(RendererType, true) as IDisposable ??
                                                 throw new MissingMethodException(RendererName, ".ctor");
#pragma warning restore S3011

        /// <summary>Gets how the renderer drew the shapes of its last frame.</summary>
        internal ShapeCounts Counts
        {
            get
            {
                var counts = CountsProperty.GetValue(_renderer) ??
                             throw new MissingMemberException(RendererName, "ShapeCounts");
                return new ShapeCounts(ReadCount(counts, "Merged"), ReadCount(counts, "Separate"), ReadCount(counts, "PerFrame"));
            }
        }

        /// <summary>Releases the renderer's images and cached geometry.</summary>
        public void Dispose()
        {
            _renderer.Dispose();
        }

        /// <summary>Builds a renderer frame showing some layers under some options.</summary>
        /// <param name="visibleLayers">The visible layer identities.</param>
        /// <param name="options">The view options.</param>
        /// <returns>The boxed frame, reusable for any number of draws.</returns>
        internal static object CreateFrame(IReadOnlySet<string> visibleLayers, MapViewOptions options)
        {
            var frame = Activator.CreateInstance(FrameType) ??
                        throw new MissingMethodException(RendererName + ".Frame", ".ctor");
            VisibleLayersProperty.SetValue(frame, visibleLayers);
            OptionsProperty.SetValue(frame, options);
            return frame;
        }

        /// <summary>Draws one frame of a document through the renderer.</summary>
        /// <param name="device">The target's device.</param>
        /// <param name="drawing">The target's drawing session.</param>
        /// <param name="document">The document.</param>
        /// <param name="view">The view.</param>
        /// <param name="frame">A frame from <see cref="CreateFrame" />.</param>
        internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, MapDocument document,
            MapViewportState view, object frame)
        {
            _ = DrawMethod.Invoke(_renderer, BindingFlags.DoNotWrapExceptions, null,
                [device, drawing, document, view, frame, CancellationToken.None], CultureInfo.InvariantCulture);
        }

        /// <summary>Reads one count from the renderer's boxed counts.</summary>
        /// <param name="counts">The boxed counts.</param>
        /// <param name="name">The count's property name.</param>
        /// <returns>The count.</returns>
        private static int ReadCount(object counts, string name)
        {
            return counts.GetType().GetProperty(name)?.GetValue(counts) is int value
                ? value
                : throw new MissingMemberException(counts.GetType().FullName, name);
        }
    }

    /// <summary>One variant's offscreen frame times.</summary>
    /// <param name="Median">The 50th percentile in milliseconds.</param>
    /// <param name="Slow">The 95th percentile in milliseconds.</param>
    /// <param name="Frames">The frames timed.</param>
    private readonly record struct FrameTimes(double Median, double Slow, int Frames)
    {
        /// <summary>Summarizes frame times, sorting them in place.</summary>
        /// <param name="times">The frame times in milliseconds; at least one.</param>
        /// <returns>The statistics.</returns>
        internal static FrameTimes From(List<double> times)
        {
            times.Sort();
            return new FrameTimes(WorldViewerProbeSampling.Percentile(times, .5),
                WorldViewerProbeSampling.Percentile(times, .95), times.Count);
        }
    }

    /// <summary>One pan's composition frames.</summary>
    /// <param name="Frames">The frames seen.</param>
    /// <param name="FramesPerSecond">The frames per second over the pan.</param>
    /// <param name="Median">The 50th percentile frame interval in milliseconds.</param>
    /// <param name="Slow">The 95th percentile frame interval in milliseconds.</param>
    private readonly record struct PanTimes(int Frames, double FramesPerSecond, double Median, double Slow)
    {
        /// <summary>Summarizes the frame timestamps.</summary>
        /// <param name="stamps">The timestamps in <see cref="Stopwatch" /> ticks, in order.</param>
        /// <returns>The statistics; zeros when fewer than two frames were seen.</returns>
        internal static PanTimes From(List<long> stamps)
        {
            if (stamps.Count < 2) return new PanTimes(stamps.Count, 0, 0, 0);
            var intervals = new List<double>(stamps.Count - 1);
            for (var index = 1; index < stamps.Count; index++)
                intervals.Add(Stopwatch.GetElapsedTime(stamps[index - 1], stamps[index]).TotalMilliseconds);
            var seconds = Stopwatch.GetElapsedTime(stamps[0], stamps[^1]).TotalSeconds;
            intervals.Sort();
            return new PanTimes(stamps.Count, intervals.Count / seconds,
                WorldViewerProbeSampling.Percentile(intervals, .5), WorldViewerProbeSampling.Percentile(intervals, .95));
        }
    }
}
