// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Worlds;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>
///     The world viewer probe's sampling check: the numeric measurement that chooses the map's shrink modes, run
///     offscreen on Direct2D itself; the frame cost of both shrink modes on the largest raster a document admits; and
///     the rule seen through the map control on the sampling entry's checkerboard.
/// </summary>
/// <remarks>
///     <para>
///         Measurement: a one-texel 0/255 checkerboard (an ordered 50% dither, the worst case for aliasing) of
///         <see cref="CheckerTexels" /> texels a side is drawn into an offscreen render target at 96 DPI, so a DIP is a
///         pixel, shrunk 1.4x, 1.9x, 3x and 6x at 16 sub-pixel destination offsets (0, 1/4, 1/2 and 3/4 of a pixel on each
///         axis) with Linear, MultiSampleLinear, Anisotropic and HighQualityCubic. Every output pixel at least
///         <see cref="EdgeMargin" /> pixels inside the destination is compared with the exact box average of its own
///         footprint, the pixel square mapped back through the draw's source and destination rectangles: 127.5 where the
///         footprint spans an even number of texels on an axis, and within 23.4 of it at 1.4x and 14.2 at 3x. A mode
///         passes a factor when no pixel is more than <see cref="Bound" /> off. The near-shrink mode is the first of the
///         four, in that order (cheapest first), that passes at 1.4x and 1.9x; the far-shrink mode for whole rasters the
///         first of Anisotropic and HighQualityCubic that passes at 3x and 6x. When none passes, the best one is the
///         selection: the far-shrink check then fails, and the near-shrink check passes only within
///         <see cref="AcceptedNearShrinkWorst" />, the deviation the owner accepted on October 16, 2026 for
///         HighQualityCubic at 1.4x, and fails beyond it.
///     </para>
///     <para>
///         Frame cost: an 8,192 x 8,192 raster (256 MiB, the largest a document admits), uploaded as the renderer
///         uploads a premultiplied raster, is drawn into a 1920 x 1080 target shrunk 1.4x and 1.9x with the selected
///         near-shrink mode and 3x and 6x with the selected far-shrink mode while it pans by whole pixels, clipped to the
///         target as the renderer clips it, and with NearestNeighbor at each factor. Each frame waits for the GPU by
///         reading one pixel back, so both modes carry the same wait and their difference is the mode's cost. Each
///         check passes when the median frame adds at most 8 ms.
///     </para>
///     <para>
///         Through the control: the sampling entry is opened, enlarged to 8 device pixels a texel with Filtering off
///         (every pixel exactly a texel's 0 or 255; the renderer's rule before this check, the checkbox alone, gives the
///         same) and on (interpolated, the control), and shrunk 1.9x with Filtering off (every pixel within 25 of 127.5,
///         which point sampling misses by 127.5 and one bilinear tap by more than 100 at every sub-pixel offset) and on
///         (the same pixels: shrinking ignores the checkbox, where the checkbox alone switches between point sampling
///         and Linear).
///     </para>
/// </remarks>
internal static class WorldViewerProbeSampling
{
    /// <summary>The sampling entry's identity.</summary>
    internal const string EntryId = "sampling";

    /// <summary>The largest deviation a mode may leave, in 8-bit levels, from a pixel's footprint box average.</summary>
    internal const double Bound = 24;

    /// <summary>
    ///     The near-shrink deviation the owner accepted on October 16, 2026, in 8-bit levels: no mode passes 1.4x, and
    ///     HighQualityCubic, the nearest, measured 28.92 off on October 15. A later measurement past it fails the check again.
    /// </summary>
    internal const double AcceptedNearShrinkWorst = 29;

    /// <summary>The checkerboard's texels a side in the offscreen measurement.</summary>
    private const int CheckerTexels = 384;

    /// <summary>The sub-pixel destination offsets per axis, 16 offsets in all.</summary>
    private const int PhasesPerAxis = 4;

    /// <summary>The output pixels left out at each edge of a destination, beyond any filter's reach into the edge.</summary>
    private const int EdgeMargin = 3;

    /// <summary>The sampling entry's checkerboard texels a side, over the whole probe world (16 units a texel).</summary>
    private const int MapTexels = 512;

    /// <summary>The largest raster a map document admits, in pixels a side.</summary>
    private const int LargestRaster = 8192;

    /// <summary>The timing target's width, a 1080p screen.</summary>
    private const int ScreenWidth = 1920;

    /// <summary>The timing target's height, a 1080p screen.</summary>
    private const int ScreenHeight = 1080;

    /// <summary>The frames drawn before timing starts.</summary>
    private const int WarmFrames = 10;

    /// <summary>The frames timed per factor and mode.</summary>
    private const int TimedFrames = 120;

    /// <summary>The whole pixels the timed raster moves each frame.</summary>
    private const int PanStep = 7;

    /// <summary>The most a median frame may grow, in milliseconds, under the far-shrink mode.</summary>
    private const double FrameBudget = 8;

    /// <summary>Device pixels a texel in the control's enlarged view.</summary>
    private const double EnlargedPixelsPerTexel = 8;

    /// <summary>The control's shrunk view, texels a device pixel: the near-shrink check's 1.9x.</summary>
    /// <remarks>
    ///     There every footprint's box average lies within 0.35 of 127.5, while one bilinear tap, which lands within 0.05
    ///     of a texel center on some pixel of every ten, is more than 100 off: the view tells the rule from design v2's
    ///     Linear, which at 1.5x can stay within 32.
    /// </remarks>
    private const double ShrunkTexelsPerPixel = 1.9;

    /// <summary>The largest distance from 127.5 a smoothed pixel may show in the control's shrunk view.</summary>
    /// <remarks>The check's bound plus the 0.35 the box average itself may lie from 127.5 at 1.9x.</remarks>
    private const double SmoothedBound = Bound + 1;

    /// <summary>The levels within which a pixel counts as a texel's own 0 or 255.</summary>
    private const int HardTolerance = 8;

    /// <summary>The device pixels a side of the block read back from the control.</summary>
    private const int BlockSize = 96;

    /// <summary>The candidate modes in check order, cheapest first.</summary>
    private static readonly MapRasterInterpolation[] NearOrder =
    [
        MapRasterInterpolation.Linear, MapRasterInterpolation.MultiSampleLinear, MapRasterInterpolation.Anisotropic,
        MapRasterInterpolation.HighQualityCubic
    ];

    /// <summary>The far-shrink candidates for whole rasters, in check order.</summary>
    private static readonly MapRasterInterpolation[] FarOrder =
        [MapRasterInterpolation.Anisotropic, MapRasterInterpolation.HighQualityCubic];

    /// <summary>The shrink factors of the near-shrink check.</summary>
    private static readonly double[] NearScales = [1.4, 1.9];

    /// <summary>The shrink factors of the far-shrink check and the frame timing.</summary>
    private static readonly double[] FarScales = [3, 6];

    /// <summary>Builds the sampling entry's layers: a one-texel checkerboard over the probe world, declared opaque.</summary>
    /// <returns>The layers.</returns>
    internal static MapLayer[] Layers()
    {
        var image = new DecodedImage(MapTexels, MapTexels, CheckerboardPixels(MapTexels));
        var bounds = new MapRectangle(0, 0, WorldViewerProbeSource.WorldSize, WorldViewerProbeSource.WorldSize);
        var raster = new MapRaster(image, bounds) { Alpha = MapRasterAlpha.Opaque };
        return [new MapLayer("checkerboard", "Checkerboard", [raster], [])];
    }

    /// <summary>
    ///     Builds a one-texel 0/255 checkerboard of opaque RGBA pixels: texel (x, y) is white when x + y is odd. Its bytes
    ///     are the same straight and premultiplied.
    /// </summary>
    /// <param name="texels">The texels a side, at least two.</param>
    /// <returns>The pixels.</returns>
    internal static byte[] CheckerboardPixels(int texels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(texels, 2);
        var stride = texels * 4;
        var pixels = GC.AllocateUninitializedArray<byte>(checked(stride * texels));
        for (var x = 0; x < texels; x++)
        {
            var even = (byte)((x & 1) * 255);
            pixels.AsSpan(x * 4, 3).Fill(even);
            pixels[x * 4 + 3] = byte.MaxValue;
            pixels.AsSpan(stride + x * 4, 3).Fill((byte)(byte.MaxValue - even));
            pixels[stride + x * 4 + 3] = byte.MaxValue;
        }

        for (var y = 2; y < texels; y++)
            pixels.AsSpan((y & 1) * stride, stride).CopyTo(pixels.AsSpan(y * stride, stride));
        return pixels;
    }

    /// <summary>Takes a nearest-rank percentile of sorted values.</summary>
    /// <param name="sorted">Ascending values; at least one.</param>
    /// <param name="fraction">The percentile as a fraction, greater than zero and at most one.</param>
    /// <returns>The value.</returns>
    internal static double Percentile(List<double> sorted, double fraction)
    {
        return sorted[Math.Clamp((int)Math.Ceiling(fraction * sorted.Count) - 1, 0, sorted.Count - 1)];
    }

    /// <summary>Runs the measurement and the frame timing off the UI thread, then the checks through the control.</summary>
    /// <param name="host">The probe's world viewer host.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The stage.</returns>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace)
    {
        var (near, far) = await CheckOffscreenAsync(trace);
        await CheckFrameCostAsync(trace, near, far);
        await CheckControlAsync(host, trace);
    }

    /// <summary>Checks the bounded offscreen sampling table without creating a control or running frame timings.</summary>
    /// <param name="trace">The existing probe receipt.</param>
    /// <returns>The selected near and far shrink modes after the measurement's native resources retire.</returns>
    internal static async Task<(MapRasterInterpolation Near, MapRasterInterpolation Far)> CheckOffscreenAsync(
        WorldViewerProbeTrace trace)
    {
        var table = await Task.Run(MeasureTable);
        foreach (var row in table)
            trace.Check(Invariant($"sampling-check-{Name(row.Mode)}-{row.Scale}x"), true,
                Invariant($"worst={row.Worst:0.00}; bound={Bound}; pixels={row.Pixels}; passes={row.Worst <= Bound}"));
        var near = SelectMode(table, NearOrder, NearScales);
        trace.Check("near-shrink-mode-is-pinned",
            near.Mode == MapRasterSampling.NearShrink && (near.Passes || near.Worst <= AcceptedNearShrinkWorst),
            Invariant(
                $"selected={near.Mode}; worst={near.Worst:0.00}; passes={near.Passes}; accepted={AcceptedNearShrinkWorst}; pinned={MapRasterSampling.NearShrink}"));
        var far = SelectMode(table, FarOrder, FarScales);
        trace.Check("far-shrink-mode-is-pinned", far.Passes && far.Mode == MapRasterSampling.FarShrink,
            Invariant(
                $"selected={far.Mode}; worst={far.Worst:0.00}; passes={far.Passes}; pinned={MapRasterSampling.FarShrink}"));
        return (near.Mode, far.Mode);
    }

    /// <summary>Times the largest raster under the selected shrink modes against NearestNeighbor.</summary>
    /// <param name="trace">The receipt.</param>
    /// <param name="near">The selected near-shrink mode, timed at the near factors.</param>
    /// <param name="far">The selected far-shrink mode, timed at the far factors.</param>
    /// <returns>The stage.</returns>
    private static async Task CheckFrameCostAsync(WorldViewerProbeTrace trace, MapRasterInterpolation near,
        MapRasterInterpolation far)
    {
        var timings = await Task.Run(() => TimeLargestRaster(near, far));
        if (timings.Count == 0)
        {
            trace.Skip("shrink-frame-cost", "The device's largest bitmap is below 8,192 pixels a side.");
            return;
        }

        foreach (var (nearest, chosen, mode, stage) in timings)
        {
            var added = chosen.Median - nearest.Median;
            trace.Check(Invariant($"{stage}-shrink-frame-cost-{chosen.Scale}x"), added <= FrameBudget,
                Invariant(
                    $"{Name(mode)} p50={chosen.Median:0.00} ms p95={chosen.Slow:0.00} ms; nearest p50={nearest.Median:0.00} ms p95={nearest.Slow:0.00} ms; added={added:0.00} ms; budget={FrameBudget} ms at {ScreenWidth}x{ScreenHeight}; frames={chosen.Frames}"));
        }
    }

    /// <summary>Opens the sampling entry and reads the rule back from the map canvas, enlarged and shrunk, both ways.</summary>
    /// <param name="host">The probe's world viewer host.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The stage.</returns>
    private static async Task CheckControlAsync(WorldViewerHost host, WorldViewerProbeTrace trace)
    {
        var opened = await host.SelectEntryAsync(EntryId);
        var map = host.Map;
        var laidOut = await WorldViewerProbeWindow.WaitUntilAsync(() => map.ViewState is not null);
        var canvas = WorldViewerProbeWindow.Find<FrameworkElement>(map, "Map.Viewport");
        var filtering = WorldViewerProbeWindow.Find<CheckBox>(map, "Map.Filtering");
        if (!opened || !laidOut || canvas?.XamlRoot is not { RasterizationScale: > 0 } root || filtering is null)
        {
            trace.Check("sampling-entry-opens", false,
                Invariant($"opened={opened}; laidOut={laidOut}; canvas={canvas is not null}; filtering={filtering is not null}"));
            return;
        }

        var scale = root.RasterizationScale;
        trace.Check("sampling-entry-opens", true,
            Invariant($"rasterizationScale={scale}; canvas={canvas.ActualWidth}x{canvas.ActualHeight} DIPs"));
        if (filtering.IsChecked == true) WorldViewerProbeWindow.Toggle(filtering);
        var unfiltered = filtering.IsChecked == false;
        // Off every texel edge (16 units a texel), so no device pixel center sits on one.
        var center = new MapPoint(WorldViewerProbeSource.WorldSize / 2 + 5, WorldViewerProbeSource.WorldSize / 2 + 3);
        var texelsPerUnit = MapTexels / WorldViewerProbeSource.WorldSize;
        var enlarged = texelsPerUnit * EnlargedPixelsPerTexel / scale;
        var shrunk = texelsPerUnit / ShrunkTexelsPerPixel / scale;
        map.TrySetView(center, enlarged);
        var hard = await ReadBlockAsync(canvas);
        map.TrySetView(center, shrunk);
        var smooth = await ReadBlockAsync(canvas);
        WorldViewerProbeWindow.Toggle(filtering);
        var filtered = filtering.IsChecked == true;
        var smoothFiltered = await ReadBlockAsync(canvas);
        map.TrySetView(center, enlarged);
        var hardFiltered = await ReadBlockAsync(canvas);
        if (filtering.IsChecked == true) WorldViewerProbeWindow.Toggle(filtering);

        trace.Check("enlarged-raster-keeps-hard-texels",
            unfiltered && hard.Values.Length > 0 && Intermediate(hard) == 0 && hard.Values.Contains((byte)0) &&
            hard.Values.Contains(byte.MaxValue), Describe(hard));
        trace.Check("filtering-interpolates-an-enlarged-raster", filtered && Intermediate(hardFiltered) > 0,
            Describe(hardFiltered));
        trace.Check("shrunk-raster-is-smoothed-with-filtering-off",
            unfiltered && smooth.Values.Length > 0 && Distance(smooth) <= SmoothedBound, Describe(smooth));
        trace.Check("shrunk-raster-ignores-the-filtering-checkbox",
            filtered && smooth.Values.Length > 0 && smooth.Values.AsSpan().SequenceEqual(smoothFiltered.Values),
            Invariant($"off: {Describe(smooth)}; on: {Describe(smoothFiltered)}; {Differences(smooth, smoothFiltered)}"));
    }

    /// <summary>Draws the checkerboard at every candidate mode and shrink factor.</summary>
    /// <returns>The table, mode by mode.</returns>
    private static List<Measurement> MeasureTable()
    {
        using var device = new CanvasDevice();
        using var checker = CanvasBitmap.CreateFromBytes(device, CheckerboardPixels(CheckerTexels), CheckerTexels,
            CheckerTexels, DirectXPixelFormat.R8G8B8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
        var table = new List<Measurement>(NearOrder.Length * (NearScales.Length + FarScales.Length));
        foreach (var mode in NearOrder)
        {
            foreach (var scale in NearScales.Concat(FarScales))
            {
                table.Add(Measure(device, checker, mode, scale));
            }
        }
        return table;
    }

    /// <summary>Draws the checkerboard at one mode and factor at every offset and finds the worst pixel.</summary>
    /// <param name="device">The offscreen device.</param>
    /// <param name="checker">The checkerboard.</param>
    /// <param name="mode">The mode.</param>
    /// <param name="scale">The shrink factor.</param>
    /// <returns>The table cell.</returns>
    private static Measurement Measure(CanvasDevice device, CanvasBitmap checker, MapRasterInterpolation mode,
        double scale)
    {
        var size = CheckerTexels / scale;
        var extent = (int)Math.Ceiling(size) + 2;
        using var target = new CanvasRenderTarget(device, extent, extent, 96);
        var worst = 0d;
        var pixels = 0L;
        for (var phase = 0; phase < PhasesPerAxis * PhasesPerAxis; phase++)
        {
            var column = phase % PhasesPerAxis;
            var row = phase / PhasesPerAxis;
            var left = column / (double)PhasesPerAxis;
            var top = row / (double)PhasesPerAxis;
            using (var drawing = target.CreateDrawingSession())
            {
                drawing.Clear(Colors.Transparent);
                drawing.DrawImage(checker, new Rect(left, top, size, size), new Rect(0, 0, CheckerTexels, CheckerTexels),
                    1, Native(mode));
            }

            var (phaseWorst, compared) = Compare(target.GetPixelBytes(), extent, left, top, scale);
            worst = Math.Max(worst, phaseWorst);
            pixels += compared;
        }

        return new Measurement(mode, scale, worst, pixels);
    }

    /// <summary>Compares every inner output pixel with the box average of its footprint.</summary>
    /// <param name="output">The target's B8G8R8A8 pixels, rows of <paramref name="extent" /> pixels.</param>
    /// <param name="extent">The target's pixels a side.</param>
    /// <param name="left">The destination's left edge in pixels.</param>
    /// <param name="top">The destination's top edge in pixels.</param>
    /// <param name="scale">The shrink factor: texels a pixel.</param>
    /// <returns>The worst deviation in 8-bit levels and the pixels compared.</returns>
    private static (double Worst, long Pixels) Compare(byte[] output, int extent, double left, double top, double scale)
    {
        var size = CheckerTexels / scale;
        var firstColumn = (int)Math.Ceiling(left) + EdgeMargin;
        var endColumn = (int)Math.Floor(left + size) - EdgeMargin;
        var firstRow = (int)Math.Ceiling(top) + EdgeMargin;
        var endRow = (int)Math.Floor(top + size) - EdgeMargin;
        var columns = Footprints(firstColumn, endColumn, left, scale);
        var rows = Footprints(firstRow, endRow, top, scale);
        var worst = 0d;
        for (var row = firstRow; row < endRow; row++)
        {
            for (var column = firstColumn; column < endColumn; column++)
            {
                var (oddX, evenX) = columns[column - firstColumn];
                var (oddY, evenY) = rows[row - firstRow];
                var expected = 255 * (oddX * evenY + evenX * oddY) / (scale * scale);
                var actual = output[(row * extent + column) * 4 + 1];
                worst = Math.Max(worst, Math.Abs(actual - expected));
            }
        }

        return (worst, (long)Math.Max(0, endColumn - firstColumn) * Math.Max(0, endRow - firstRow));
    }

    /// <summary>Splits each pixel's footprint along one axis into its overlap with odd and with even texels.</summary>
    /// <param name="first">The first pixel.</param>
    /// <param name="end">The pixel after the last.</param>
    /// <param name="origin">The destination's edge on this axis, in pixels.</param>
    /// <param name="scale">Texels a pixel.</param>
    /// <returns>The overlaps, in texels, pixel by pixel.</returns>
    private static (double Odd, double Even)[] Footprints(int first, int end, double origin, double scale)
    {
        var footprints = new (double Odd, double Even)[Math.Max(0, end - first)];
        for (var pixel = first; pixel < end; pixel++)
        {
            var from = (pixel - origin) * scale;
            var to = (pixel + 1 - origin) * scale;
            var odd = 0d;
            var even = 0d;
            for (var texel = (int)Math.Floor(from); texel < to; texel++)
            {
                var overlap = Math.Min(to, texel + 1) - Math.Max(from, texel);
                if ((texel & 1) == 1) odd += overlap;
                else even += overlap;
            }

            footprints[pixel - first] = (odd, even);
        }

        return footprints;
    }

    /// <summary>Picks the first candidate whose worst cell over the factors is within the bound, else the best one.</summary>
    /// <param name="table">The measured table.</param>
    /// <param name="order">The candidates in check order.</param>
    /// <param name="scales">The factors the candidate must pass.</param>
    /// <returns>The selection.</returns>
    private static Selection SelectMode(List<Measurement> table, MapRasterInterpolation[] order, double[] scales)
    {
        var best = order[0];
        var bestWorst = double.PositiveInfinity;
        foreach (var mode in order)
        {
            var worst = table.Where(row => row.Mode == mode && scales.Contains(row.Scale)).Max(static row => row.Worst);
            if (worst <= Bound) return new Selection(mode, worst, true);
            if (worst >= bestWorst) continue;
            best = mode;
            bestWorst = worst;
        }

        return new Selection(best, bestWorst, false);
    }

    /// <summary>
    ///     Uploads the largest raster and times it panned at every near and far factor, with NearestNeighbor and the
    ///     selection for that factor.
    /// </summary>
    /// <param name="near">The selected near-shrink mode.</param>
    /// <param name="far">The selected far-shrink mode.</param>
    /// <returns>
    ///     The timings per factor, NearestNeighbor first, with the mode timed and its stage ("near" or "far"); none when
    ///     the device cannot hold the raster.
    /// </returns>
    private static List<(FrameTiming Nearest, FrameTiming Chosen, MapRasterInterpolation Mode, string Stage)>
        TimeLargestRaster(MapRasterInterpolation near, MapRasterInterpolation far)
    {
        using var device = new CanvasDevice();
        if (device.MaximumBitmapSizeInPixels < LargestRaster) return [];
        using var source = CanvasBitmap.CreateFromBytes(device, CheckerboardPixels(LargestRaster), LargestRaster,
            LargestRaster, DirectXPixelFormat.R8G8B8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
        using var target = new CanvasRenderTarget(device, ScreenWidth, ScreenHeight, 96);
        var timings =
            new List<(FrameTiming Nearest, FrameTiming Chosen, MapRasterInterpolation Mode, string Stage)>(
                NearScales.Length + FarScales.Length);
        foreach (var scale in NearScales)
        {
            timings.Add((TimePan(target, source, scale, MapRasterInterpolation.NearestNeighbor),
                TimePan(target, source, scale, near), near, "near"));
        }

        foreach (var scale in FarScales)
        {
            timings.Add((TimePan(target, source, scale, MapRasterInterpolation.NearestNeighbor),
                TimePan(target, source, scale, far), far, "far"));
        }

        return timings;
    }

    /// <summary>Times one factor and mode, waiting for the GPU after every frame.</summary>
    /// <param name="target">The 1080p target.</param>
    /// <param name="source">The largest raster.</param>
    /// <param name="scale">The shrink factor.</param>
    /// <param name="mode">The mode.</param>
    /// <returns>The timing.</returns>
    private static FrameTiming TimePan(CanvasRenderTarget target, CanvasBitmap source, double scale,
        MapRasterInterpolation mode)
    {
        var size = LargestRaster / scale;
        var times = new List<double>(TimedFrames);
        for (var frame = 0; frame < WarmFrames + TimedFrames; frame++)
        {
            var started = Stopwatch.GetTimestamp();
            using (var drawing = target.CreateDrawingSession())
            {
                drawing.Clear(Colors.Black);
                var left = Offset(frame, size, ScreenWidth);
                var top = Offset(frame, size, ScreenHeight);
                var right = Math.Min(left + size, ScreenWidth);
                var bottom = Math.Min(top + size, ScreenHeight);
                var visibleLeft = Math.Max(left, 0);
                var visibleTop = Math.Max(top, 0);
                drawing.DrawImage(source,
                    new Rect(visibleLeft, visibleTop, right - visibleLeft, bottom - visibleTop),
                    new Rect((visibleLeft - left) * scale, (visibleTop - top) * scale, (right - visibleLeft) * scale,
                        (bottom - visibleTop) * scale), 1, Native(mode));
            }

            _ = target.GetPixelBytes(0, 0, 1, 1);
            if (frame >= WarmFrames) times.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }

        times.Sort();
        return new FrameTiming(scale, Percentile(times, .5), Percentile(times, .95), times.Count);
    }

    /// <summary>Moves the raster by whole pixels each frame, back and forth across the screen axis.</summary>
    /// <param name="frame">The frame number.</param>
    /// <param name="size">The raster's size on screen in pixels.</param>
    /// <param name="screen">The screen axis in pixels.</param>
    /// <returns>The raster's edge on screen.</returns>
    private static double Offset(int frame, double size, int screen)
    {
        var travel = (int)Math.Abs(size - screen) + 1;
        var shift = frame * PanStep % travel;
        return size > screen ? -shift : shift;
    }

    /// <summary>Reads the central block of the map canvas after the next frames, as gray levels (the green channel).</summary>
    /// <param name="canvas">The map canvas.</param>
    /// <returns>The block.</returns>
    private static async Task<Block> ReadBlockAsync(FrameworkElement canvas)
    {
        await Task.Delay(250);
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(canvas);
        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        var width = Math.Min(BlockSize, bitmap.PixelWidth);
        var height = Math.Min(BlockSize, bitmap.PixelHeight);
        var left = (bitmap.PixelWidth - width) / 2;
        var top = (bitmap.PixelHeight - height) / 2;
        var values = new byte[width * height];
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                values[row * width + column] = pixels[((top + row) * bitmap.PixelWidth + left + column) * 4 + 1];
            }
        }
        return new Block(values, bitmap.PixelWidth, bitmap.PixelHeight);
    }

    /// <summary>Counts the pixels that are neither a texel's 0 nor its 255.</summary>
    /// <param name="block">The block.</param>
    /// <returns>The count.</returns>
    private static int Intermediate(Block block)
    {
        return block.Values.Count(static value => value is > HardTolerance and < byte.MaxValue - HardTolerance);
    }

    /// <summary>Finds the largest distance of a pixel from the checkerboard's mean, 127.5.</summary>
    /// <param name="block">The block.</param>
    /// <returns>The distance, or infinity for an empty block.</returns>
    private static double Distance(Block block)
    {
        return block.Values.Length == 0
            ? double.PositiveInfinity
            : block.Values.Max(static value => Math.Abs(value - 127.5));
    }

    /// <summary>Counts the pixels two blocks of one size differ at, and the largest difference.</summary>
    /// <param name="first">The first block.</param>
    /// <param name="second">The second block.</param>
    /// <returns>The text for a receipt line.</returns>
    private static string Differences(Block first, Block second)
    {
        if (first.Values.Length != second.Values.Length)
            return Invariant($"sizes differ: {first.Values.Length} and {second.Values.Length} pixels");
        var differing = 0;
        var largest = 0;
        for (var index = 0; index < first.Values.Length; index++)
        {
            var difference = Math.Abs(first.Values[index] - second.Values[index]);
            if (difference == 0) continue;
            differing++;
            largest = Math.Max(largest, difference);
        }

        return Invariant($"differing={differing}; largest={largest}");
    }

    /// <summary>Formats a block's statistics for a receipt line.</summary>
    /// <param name="block">The block.</param>
    /// <returns>The text.</returns>
    private static string Describe(Block block)
    {
        return block.Values.Length == 0
            ? "no pixels"
            : Invariant(
                $"pixels={block.Values.Length}; capture={block.CaptureWidth}x{block.CaptureHeight}; min={block.Values.Min()}; max={block.Values.Max()}; intermediate={Intermediate(block)}; farthest={Distance(block):0.0}");
    }

    /// <summary>Converts a portable interpolation mode to the Win2D mode of the same name.</summary>
    /// <param name="mode">The portable mode.</param>
    /// <returns>The native mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is undefined.</exception>
    internal static CanvasImageInterpolation Native(MapRasterInterpolation mode)
    {
        return mode switch
        {
            MapRasterInterpolation.NearestNeighbor => CanvasImageInterpolation.NearestNeighbor,
            MapRasterInterpolation.Linear => CanvasImageInterpolation.Linear,
            MapRasterInterpolation.MultiSampleLinear => CanvasImageInterpolation.MultiSampleLinear,
            MapRasterInterpolation.Anisotropic => CanvasImageInterpolation.Anisotropic,
            MapRasterInterpolation.HighQualityCubic => CanvasImageInterpolation.HighQualityCubic,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }

    /// <summary>Names a mode in check names: lower case, words joined by hyphens.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    private static string Name(MapRasterInterpolation mode)
    {
        return mode switch
        {
            MapRasterInterpolation.NearestNeighbor => "nearest-neighbor",
            MapRasterInterpolation.Linear => "linear",
            MapRasterInterpolation.MultiSampleLinear => "multi-sample-linear",
            MapRasterInterpolation.Anisotropic => "anisotropic",
            MapRasterInterpolation.HighQualityCubic => "high-quality-cubic",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }

    /// <summary>Formats receipt text invariantly.</summary>
    /// <param name="text">The interpolated text.</param>
    /// <returns>The text.</returns>
    private static string Invariant(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>One cell of the measured table.</summary>
    /// <param name="Mode">The candidate mode.</param>
    /// <param name="Scale">The shrink factor.</param>
    /// <param name="Worst">The worst pixel's distance from its footprint's box average, in 8-bit levels.</param>
    /// <param name="Pixels">The pixels compared over the 16 offsets.</param>
    private readonly record struct Measurement(MapRasterInterpolation Mode, double Scale, double Worst, long Pixels);

    /// <summary>The mode a check selects.</summary>
    /// <param name="Mode">The selected mode.</param>
    /// <param name="Worst">Its worst cell over the check's factors.</param>
    /// <param name="Passes">Whether it is within the bound; false when no candidate is.</param>
    private readonly record struct Selection(MapRasterInterpolation Mode, double Worst, bool Passes);

    /// <summary>The frame times of one factor and mode.</summary>
    /// <param name="Scale">The shrink factor.</param>
    /// <param name="Median">The 50th percentile in milliseconds.</param>
    /// <param name="Slow">The 95th percentile in milliseconds.</param>
    /// <param name="Frames">The frames timed.</param>
    private readonly record struct FrameTiming(double Scale, double Median, double Slow, int Frames);

    /// <summary>A block of gray levels read back from the map canvas.</summary>
    /// <param name="Values">The levels, row by row.</param>
    /// <param name="CaptureWidth">The capture's width in pixels.</param>
    /// <param name="CaptureHeight">The capture's height in pixels.</param>
    private readonly record struct Block(byte[] Values, int CaptureWidth, int CaptureHeight);
}
