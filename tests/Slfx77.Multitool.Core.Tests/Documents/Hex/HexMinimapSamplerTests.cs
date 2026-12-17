// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The minimap's math: bands that see a region of any width (the point-sampling fix), equal colors merged, Gap and
///     Emphasis bands, the canvas size for a zoom, the viewport frame (at least 12 px, centered, kept inside), the zoom
///     scroll that keeps the frame centered, pointer rows, and a drag that keeps its grab offset. Lengths and heights
///     are powers of two or their multiples, so every expected position is exact and worked out by hand; the region
///     colors are ones the Dark palette keeps unchanged against its track, surface and well.
/// </summary>
public sealed class HexMinimapSamplerTests
{
    private const long TenMebibytes = 10_485_760;
    private static readonly ArgbColor Yellow = Color("#FFE119");
    private static readonly ArgbColor Cyan = Color("#42D4F4");
    private static readonly ArgbColor DarkTrack = Color("#323232");

    /// <summary>
    ///     The point-sampling fix: a one-byte region inside a pixel row that stands for 10 MiB still gets its band,
    ///     though the row's first byte, the offset BMT sampled, is outside it.
    /// </summary>
    [Fact]
    public void AOneByteRegionInsideATenMebibytePixelRowGetsABand()
    {
        const long length = 64 * TenMebibytes;
        var tiny = new HexRegion((5 * TenMebibytes) + 123, (5 * TenMebibytes) + 124, "tiny", Yellow);
        var regions = HexRegionSet.Create([tiny], []);

        var bands = HexMinimapSampler.Sample(regions, HexViewPalette.Dark, length, 64);

        HexMinimapBand[] expected =
        [
            new(0, 5, DarkTrack, null, 0, 5 * TenMebibytes),
            new(5, 1, Yellow, tiny, 5 * TenMebibytes, 6 * TenMebibytes),
            new(6, 58, DarkTrack, null, 6 * TenMebibytes, length)
        ];
        Assert.Equal(expected, bands);
        Assert.Null(regions.Find(5 * TenMebibytes));
    }

    /// <summary>
    ///     Neighboring pixel rows of the same color merge into one band, even across two regions; the band keeps its
    ///     first row's region. A different color starts a new band, and uncovered rows are the track.
    /// </summary>
    [Fact]
    public void EqualColorsMergeIntoOneBand()
    {
        var first = new HexRegion(0, 32, "first", Yellow);
        var second = new HexRegion(32, 64, "second", Yellow);
        var third = new HexRegion(64, 96, "third", Cyan);
        var regions = HexRegionSet.Create([first, second, third], []);

        var bands = HexMinimapSampler.Sample(regions, HexViewPalette.Dark, 128, 8);

        HexMinimapBand[] expected =
        [
            new(0, 4, Yellow, first, 0, 64),
            new(4, 2, Cyan, third, 64, 96),
            new(6, 2, DarkTrack, null, 96, 128)
        ];
        Assert.Equal(expected, bands);
    }

    /// <summary>A Gap band is the track, so it merges with nothing of another color, and an Emphasis band is the ink.</summary>
    /// <param name="dark">True for the Dark palette, false for Light.</param>
    /// <param name="track">The theme's track.</param>
    /// <param name="ink">The theme's ink.</param>
    [Theory]
    [InlineData(true, "#323232", "#FFFFFF")]
    [InlineData(false, "#E8E8E8", "#000000")]
    public void GapBandsAreTheTrackAndEmphasisBandsTheInk(bool dark, string track, string ink)
    {
        var gap = new HexRegion(0, 64, "gap", Color("#808080"), HexRegionKind.Gap);
        var signatures = new HexRegion(64, 96, "signatures", Yellow, HexRegionKind.Emphasis);
        var regions = HexRegionSet.Create([gap, signatures], []);

        var bands = HexMinimapSampler.Sample(regions, dark ? HexViewPalette.Dark : HexViewPalette.Light, 128, 8);

        HexMinimapBand[] expected =
        [
            new(0, 4, Color(track), gap, 0, 64),
            new(4, 2, Color(ink), signatures, 64, 96),
            new(6, 2, Color(track), null, 96, 128)
        ];
        Assert.Equal(expected, bands);
    }

    /// <summary>With no regions the strip is one track band down to a fractional canvas bottom.</summary>
    [Fact]
    public void NoRegionsGiveOneTrackBand()
    {
        var bands = HexMinimapSampler.Sample(HexRegionSet.Empty, HexViewPalette.Dark, 1000, 10.5);

        Assert.Equal(new HexMinimapBand(0, 10.5, DarkTrack, null, 0, 1000), Assert.Single(bands));
    }

    /// <summary>When the canvas is taller than the source, each pixel row samples the byte under it.</summary>
    [Fact]
    public void ASourceShorterThanTheCanvasSamplesOneBytePerRow()
    {
        var region = new HexRegion(1, 2, "one byte", Yellow);
        var regions = HexRegionSet.Create([region], []);

        var bands = HexMinimapSampler.Sample(regions, HexViewPalette.Dark, 4, 8);

        HexMinimapBand[] expected =
        [
            new(0, 2, DarkTrack, null, 0, 1),
            new(2, 2, Yellow, region, 1, 2),
            new(4, 4, DarkTrack, null, 2, 4)
        ];
        Assert.Equal(expected, bands);
    }

    /// <summary>An empty source or canvas has no bands; null arguments and negative lengths are refused.</summary>
    [Fact]
    public void EmptySourcesAndCanvasesHaveNoBands()
    {
        Assert.Empty(HexMinimapSampler.Sample(HexRegionSet.Empty, HexViewPalette.Dark, 0, 100));
        Assert.Empty(HexMinimapSampler.Sample(HexRegionSet.Empty, HexViewPalette.Dark, 100, 0));
        Assert.Empty(HexMinimapSampler.Sample(HexRegionSet.Empty, HexViewPalette.Dark, 100, double.NaN));
        Assert.Throws<ArgumentNullException>(() => HexMinimapSampler.Sample(null!, HexViewPalette.Dark, 1, 1));
        Assert.Throws<ArgumentNullException>(() => HexMinimapSampler.Sample(HexRegionSet.Empty, null!, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexMinimapSampler.Sample(HexRegionSet.Empty, HexViewPalette.Dark, -1, 1));
    }

    /// <summary>The region under the pointer follows the bands' rule, clamped to the canvas, for a band's tooltip.</summary>
    [Fact]
    public void RegionAtFindsTheRegionOfThePointersPixelRow()
    {
        var first = new HexRegion(0, 32, "first", Yellow);
        var second = new HexRegion(32, 64, "second", Yellow);
        var third = new HexRegion(64, 96, "third", Cyan);
        var regions = HexRegionSet.Create([first, second, third], []);

        Assert.Same(first, HexMinimapSampler.RegionAt(regions, 128, 8, -3));
        Assert.Same(second, HexMinimapSampler.RegionAt(regions, 128, 8, 2.5));
        Assert.Same(third, HexMinimapSampler.RegionAt(regions, 128, 8, 4));
        Assert.Null(HexMinimapSampler.RegionAt(regions, 128, 8, 7.9));
        Assert.Null(HexMinimapSampler.RegionAt(regions, 128, 8, 100));
        Assert.Null(HexMinimapSampler.RegionAt(regions, 128, 8, double.NaN));
        Assert.Null(HexMinimapSampler.RegionAt(regions, 0, 8, 1));
    }

    /// <summary>The canvas is the container's height times the zoom, clamped to 1 through 10, and at least 20 px wide.</summary>
    [Fact]
    public void TheCanvasFollowsTheZoom()
    {
        Assert.Equal(100, HexMinimapSampler.CanvasHeight(100, 1));
        Assert.Equal(1000, HexMinimapSampler.CanvasHeight(100, 10));
        Assert.Equal(1000, HexMinimapSampler.CanvasHeight(100, 25));
        Assert.Equal(100, HexMinimapSampler.CanvasHeight(100, 0.5));
        Assert.Equal(250, HexMinimapSampler.CanvasHeight(100, 2.5));
        Assert.Equal(0, HexMinimapSampler.CanvasHeight(0, 5));
        Assert.Equal(0, HexMinimapSampler.CanvasHeight(-4, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexMinimapSampler.CanvasHeight(100, double.NaN));
        Assert.Equal(20, HexMinimapSampler.CanvasWidth(8));
        Assert.Equal(120, HexMinimapSampler.CanvasWidth(120));
        Assert.Equal(20, HexMinimapSampler.CanvasWidth(double.NaN));
    }

    /// <summary>
    ///     Over a large source the frame is 12 px tall and centered on the visible rows; near the ends it stays inside
    ///     the canvas.
    /// </summary>
    [Fact]
    public void TheViewportIsAtLeastTwelvePixelsAndCentered()
    {
        const long length = 1_048_576;

        Assert.Equal(new HexMinimapViewport(2, 250, 96, 12), HexMinimapSampler.Viewport(length, 32_760, 16, 100, 512));
        Assert.Equal(new HexMinimapViewport(2, 0, 96, 12), HexMinimapSampler.Viewport(length, 0, 16, 100, 512));
        Assert.Equal(new HexMinimapViewport(2, 500, 96, 12), HexMinimapSampler.Viewport(length, 65_520, 16, 100, 512));
    }

    /// <summary>Over a small source the frame is the visible rows' share of the canvas, centered on them.</summary>
    [Fact]
    public void TheViewportIsTheVisibleRowsShareOfTheCanvas()
    {
        Assert.Equal(new HexMinimapViewport(2, 512, 26, 16), HexMinimapSampler.Viewport(16_384, 512, 16, 30, 1024));
        Assert.Equal(new HexMinimapViewport(2, 512, 10, 16), HexMinimapSampler.Viewport(16_384, 512, 16, 8, 1024));
    }

    /// <summary>No frame for an empty source or a canvas shorter than the frame; negative inputs are refused.</summary>
    [Fact]
    public void NoViewportWithoutASourceOrALaidOutCanvas()
    {
        Assert.Null(HexMinimapSampler.Viewport(0, 0, 16, 100, 512));
        Assert.Null(HexMinimapSampler.Viewport(1_048_576, 0, 16, 100, 10));
        Assert.Null(HexMinimapSampler.Viewport(1_048_576, 0, 16, 100, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexMinimapSampler.Viewport(-1, 0, 16, 100, 512));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexMinimapSampler.Viewport(16, -1, 16, 100, 512));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexMinimapSampler.Viewport(16, 0, -1, 100, 512));
    }

    /// <summary>
    ///     A zoomed minimap scrolls so the frame's center is the scroll viewer's center, kept inside the canvas; an
    ///     unzoomed one, or one whose canvas fits, does not scroll.
    /// </summary>
    [Fact]
    public void TheZoomScrollKeepsTheViewportCentered()
    {
        var middle = new HexMinimapViewport(2, 512, 26, 16);

        Assert.Equal(392, HexMinimapSampler.ZoomScrollOffset(middle, 1024, 256, 4));
        Assert.Equal(0, HexMinimapSampler.ZoomScrollOffset(new HexMinimapViewport(2, 0, 26, 12), 1024, 256, 4));
        Assert.Equal(768, HexMinimapSampler.ZoomScrollOffset(new HexMinimapViewport(2, 1012, 26, 12), 1024, 256, 4));
        Assert.Null(HexMinimapSampler.ZoomScrollOffset(middle, 1024, 256, 1));
        Assert.Null(HexMinimapSampler.ZoomScrollOffset(middle, 1024, 1024, 4));
        Assert.Null(HexMinimapSampler.ZoomScrollOffset(middle, 1024, 0, 4));
    }

    /// <summary>
    ///     A pointer height maps to the top row that centers the visible rows there, kept within the scrollable rows,
    ///     with long row counts.
    /// </summary>
    [Fact]
    public void ThePointerMapsToTheTopRowCenteredThere()
    {
        Assert.Equal(512, HexMinimapSampler.RowAt(520, 1024, 1024, 16));
        Assert.Equal(0, HexMinimapSampler.RowAt(-50, 1024, 1024, 16));
        Assert.Equal(1008, HexMinimapSampler.RowAt(5000, 1024, 1024, 16));
        Assert.Equal((1L << 35) - 8, HexMinimapSampler.RowAt(512, 1024, 1L << 36, 16));
        Assert.Null(HexMinimapSampler.RowAt(10, 1024, 0, 16));
        Assert.Null(HexMinimapSampler.RowAt(10, 0, 1024, 16));
        Assert.Null(HexMinimapSampler.RowAt(double.NaN, 1024, 1024, 16));
    }

    /// <summary>
    ///     A drag that starts on the frame keeps the grab offset: pressing does not move the view, and moving the
    ///     pointer 100 px moves the frame 100 px. A press off the frame centers it on the pointer.
    /// </summary>
    [Fact]
    public void ADragKeepsItsGrabOffset()
    {
        var frame = HexMinimapSampler.Viewport(16_384, 512, 16, 30, 1024);

        var grab = HexMinimapSampler.GrabOffset(515, frame);

        Assert.Equal(-5, grab);
        Assert.Equal(512, HexMinimapSampler.RowAt(515 - grab, 1024, 1024, 16));
        Assert.Equal(612, HexMinimapSampler.RowAt(615 - grab, 1024, 1024, 16));
        Assert.Equal(507, HexMinimapSampler.RowAt(515, 1024, 1024, 16));
        Assert.Equal(-8, HexMinimapSampler.GrabOffset(512, frame));
        Assert.Equal(8, HexMinimapSampler.GrabOffset(528, frame));
        Assert.Equal(0, HexMinimapSampler.GrabOffset(300, frame));
        Assert.Equal(0, HexMinimapSampler.GrabOffset(515, null));
    }

    /// <summary>A color from its XAML text.</summary>
    private static ArgbColor Color(string text) => WcagContrast.ParseXamlColor(text);
}
