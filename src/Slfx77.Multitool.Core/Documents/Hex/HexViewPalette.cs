// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The hex view's color table: its stated colors for one theme (<see cref="HexViewColors" />) and the rule that
///     gives every region base color its text color and its mark color in that theme. A host gives each region one
///     base color for every theme; the palette moves that base toward the theme's <see cref="HexViewColors.Ink" />
///     only as far as WCAG AA asks: 4.5 to 1 for the bytes on the surface, 3 to 1 for a minimap band against the
///     track, the surface and the well, and for a legend swatch against the surface. A base that already keeps its
///     floor is drawn unchanged. Gap and Emphasis regions are not fitted: a gap is the track and the muted ASCII text,
///     an emphasis region is the ink.
/// </summary>
/// <remarks>
///     Fitted colors are kept per base color in two bounded RAM caches (<see cref="MaximumCachedColors" /> each). A
///     palette may be used from any thread.
/// </remarks>
public sealed class HexViewPalette
{
    /// <summary>WCAG AA for text (1.4.3).</summary>
    public const double TextFloor = 4.5;

    /// <summary>WCAG AA for a non-text mark (1.4.11).</summary>
    public const double MarkFloor = 3.0;

    /// <summary>The most fitted colors each cache keeps before it starts over.</summary>
    internal const int MaximumCachedColors = 256;

    private readonly ConcurrentDictionary<ArgbColor, ArgbColor> _markColors = new();
    private readonly ConcurrentDictionary<ArgbColor, ArgbColor> _textColors = new();

    /// <summary>Builds the palette of a set of stated colors.</summary>
    /// <param name="colors">The theme's stated colors; the surface must be opaque.</param>
    /// <exception cref="ArgumentNullException">The colors are null.</exception>
    public HexViewPalette(HexViewColors colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        Colors = colors;
        HighlightText = Fit(colors.Highlight, colors.Ink, TextFloor, colors.Surface);
    }

    /// <summary>The dark theme's palette.</summary>
    public static HexViewPalette Dark { get; } = new(HexViewColors.Dark);

    /// <summary>The light theme's palette.</summary>
    public static HexViewPalette Light { get; } = new(HexViewColors.Light);

    /// <summary>The stated colors this palette was built from.</summary>
    public HexViewColors Colors { get; }

    /// <summary>The bytes of a search match: the stated highlight, fitted to 4.5 to 1 on the surface.</summary>
    public ArgbColor HighlightText { get; }

    /// <summary>The outer line of the minimap's viewport frame.</summary>
    public ArgbColor ViewportEdge => Colors.Ink;

    /// <summary>
    ///     The inner line of the viewport frame: the surface color. Over a band of the outer line's own color (a white
    ///     band under the white line) the inner line still shows the frame.
    /// </summary>
    public ArgbColor ViewportInnerEdge => Colors.Surface;

    /// <summary>The edge of a legend swatch whose own fill is too near the surface.</summary>
    public ArgbColor SwatchEdge => Colors.PositionText;

    /// <summary>The number of fitted colors the two caches hold now.</summary>
    internal int CachedColorCount => _textColors.Count + _markColors.Count;

    /// <summary>
    ///     The palette under High Contrast, from the system's colors: every surface is the window color and every
    ///     text the window text color, no region colors its bytes, a search match is the hotlight color (the system's
    ///     pair with the window color for text that stands out), and nothing is translucent. The minimap's bands and
    ///     the legend's swatches keep their hues, each moved toward the window text color until it keeps 3 to 1
    ///     against the window color.
    /// </summary>
    /// <param name="window">SystemColorWindowColor.</param>
    /// <param name="windowText">SystemColorWindowTextColor.</param>
    /// <param name="hotlight">SystemColorHotlightColor.</param>
    /// <returns>A palette whose colors are all opaque.</returns>
    public static HexViewPalette ForSystemColors(ArgbColor window, ArgbColor windowText, ArgbColor hotlight)
    {
        var surface = window with { A = 0xFF };
        var text = windowText with { A = 0xFF };
        return new HexViewPalette(new HexViewColors
        {
            Surface = surface,
            Bar = surface,
            Well = surface,
            Track = surface,
            Ink = text,
            ByteText = text,
            OffsetText = text,
            AsciiText = text,
            SecondaryText = text,
            TertiaryText = text,
            Icon = text,
            PositionText = text,
            Highlight = hotlight with { A = 0xFF },
            TintsText = false
        });
    }

    /// <summary>
    ///     <paramref name="color" /> moved toward <paramref name="ink" /> in 255 even steps of each channel, as far
    ///     as the first step whose color keeps <paramref name="floor" /> against every color of
    ///     <paramref name="against" />: unchanged when it already does, the ink itself when no step does.
    /// </summary>
    /// <param name="color">The base color; its alpha is not read.</param>
    /// <param name="ink">The color to move toward.</param>
    /// <param name="floor">The contrast ratio to keep.</param>
    /// <param name="against">The opaque colors it is drawn on or beside.</param>
    /// <returns>The fitted opaque color.</returns>
    public static ArgbColor Fit(ArgbColor color, ArgbColor ink, double floor, params ReadOnlySpan<ArgbColor> against)
    {
        for (var step = 0; step < 255; step++)
        {
            var candidate = new ArgbColor(0xFF, Toward(color.R, ink.R, step), Toward(color.G, ink.G, step),
                Toward(color.B, ink.B, step));
            if (KeepsFloor(candidate, floor, against))
            {
                return candidate;
            }
        }

        return ink with { A = 0xFF };
    }

    /// <summary>
    ///     The color of a region's hex bytes: for Data the base fitted to 4.5 to 1 on the surface, for Gap the muted
    ///     ASCII text color, for Emphasis the ink, and the plain byte color for every kind where regions do not color
    ///     text (High Contrast).
    /// </summary>
    /// <param name="baseColor">The region's base color.</param>
    /// <param name="kind">The region's kind.</param>
    /// <returns>An opaque text color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a defined value.</exception>
    public ArgbColor RegionText(ArgbColor baseColor, HexRegionKind kind = HexRegionKind.Data) => kind switch
    {
        HexRegionKind.Data or HexRegionKind.Gap or HexRegionKind.Emphasis when !Colors.TintsText => Colors.ByteText,
        HexRegionKind.Data => Fitted(_textColors, baseColor, true),
        HexRegionKind.Gap => Colors.AsciiText,
        HexRegionKind.Emphasis => Colors.Ink,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown region kind.")
    };

    /// <summary>The soft text color of a region's bytes in the full document view: less than half the region's own color.</summary>
    /// <param name="baseColor">The region's color.</param>
    /// <param name="kind">The region's kind.</param>
    /// <returns>The region's mark color mixed with the ink.</returns>
    public ArgbColor RegionTint(ArgbColor baseColor, HexRegionKind kind = HexRegionKind.Data)
    {
        const double share = 0.46;
        var mark = RegionMark(baseColor, kind);
        return new ArgbColor(0xFF, Mix(mark.R, Colors.Ink.R), Mix(mark.G, Colors.Ink.G), Mix(mark.B, Colors.Ink.B));

        static byte Mix(byte color, byte ink) => (byte)Math.Round((color * share) + (ink * (1 - share)));
    }

    /// <summary>
    ///     The color of a region's minimap band and legend swatch: for Data the base fitted to 3 to 1 against the
    ///     track, the surface and the well; for Gap the track itself; for Emphasis the ink.
    /// </summary>
    /// <param name="baseColor">The region's base color.</param>
    /// <param name="kind">The region's kind.</param>
    /// <returns>An opaque mark color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a defined value.</exception>
    public ArgbColor RegionMark(ArgbColor baseColor, HexRegionKind kind = HexRegionKind.Data) => kind switch
    {
        HexRegionKind.Data => Fitted(_markColors, baseColor, false),
        HexRegionKind.Gap => Colors.Track,
        HexRegionKind.Emphasis => Colors.Ink,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown region kind.")
    };

    /// <summary>
    ///     Whether a region's legend swatch needs an edge (<see cref="SwatchEdge" />): its fill does not keep 3 to 1
    ///     on the surface. With the stated colors that is the gap, whose fill is the track.
    /// </summary>
    /// <param name="baseColor">The region's base color.</param>
    /// <param name="kind">The region's kind.</param>
    /// <returns>Whether to draw the edge.</returns>
    public bool SwatchNeedsEdge(ArgbColor baseColor, HexRegionKind kind = HexRegionKind.Data) =>
        WcagContrast.Ratio(RegionMark(baseColor, kind), Colors.Surface) < MarkFloor;

    /// <summary>The line of the viewport frame that stands out more over a color of the minimap strip.</summary>
    /// <param name="under">The band or track color under the frame.</param>
    /// <returns><see cref="ViewportEdge" /> or <see cref="ViewportInnerEdge" />.</returns>
    public ArgbColor ViewportEdgeOver(ArgbColor under) =>
        WcagContrast.Ratio(ViewportEdge, under) >= WcagContrast.Ratio(ViewportInnerEdge, under)
            ? ViewportEdge
            : ViewportInnerEdge;

    /// <summary>
    ///     Every pair the view draws from this palette. Text (4.5): the plain bytes, the offset and ASCII columns,
    ///     the minimap's caption, the search result count on the bar, the zoom labels, the position line on the bar,
    ///     the legend's text, a search match, and each region's bytes. Non-text (3): the search field's icons, the
    ///     search button's icon (also over its open fill), and for each region its swatch (or the swatch's edge), the
    ///     viewport frame over its band, and its band against the track and against the well (a gap's band is the
    ///     track, so it has neither).
    /// </summary>
    /// <param name="regions">The regions to check, named by their labels, such as a legend.</param>
    /// <returns>11 pairs, 12 with a search open fill, then 3 per region and 2 more per region that is not a gap.</returns>
    /// <exception cref="ArgumentNullException">The regions are null.</exception>
    /// <exception cref="ArgumentException">An entry or its label is null.</exception>
    public IReadOnlyList<HexViewPair> Pairs(IEnumerable<HexLegendEntry> regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        var pairs = new List<HexViewPair>
        {
            new("byte text", Colors.ByteText, Colors.Surface, TextFloor),
            new("offset column", Colors.OffsetText, Colors.Surface, TextFloor),
            new("ASCII column", Colors.AsciiText, Colors.Surface, TextFloor),
            new("minimap caption", Colors.SecondaryText, Colors.Surface, TextFloor),
            new("search result count", Colors.SecondaryText, Colors.Bar, TextFloor),
            new("zoom labels", Colors.TertiaryText, Colors.Surface, TextFloor),
            new("position line", Colors.PositionText, Colors.Bar, TextFloor),
            new("legend text", Colors.PositionText, Colors.Surface, TextFloor),
            new("search match", HighlightText, Colors.Surface, TextFloor),
            new("search field icons", Colors.Icon, Colors.Surface, MarkFloor),
            new("search button icon", Colors.SecondaryText, Colors.Surface, MarkFloor)
        };
        if (Colors.SearchOpenFill is { } openFill)
        {
            pairs.Add(new HexViewPair("search button icon on its open fill", Colors.SecondaryText,
                WcagContrast.Over(openFill, Colors.Surface), MarkFloor));
        }

        foreach (var region in regions)
        {
            if (region?.Label is null)
            {
                throw new ArgumentException("Every region must be present and have a label.", nameof(regions));
            }

            var name = region.Label;
            var mark = RegionMark(region.BaseColor, region.Kind);
            pairs.Add(new HexViewPair(name + " bytes", RegionText(region.BaseColor, region.Kind), Colors.Surface,
                TextFloor));
            pairs.Add(SwatchNeedsEdge(region.BaseColor, region.Kind)
                ? new HexViewPair(name + " swatch edge", SwatchEdge, Colors.Surface, MarkFloor)
                : new HexViewPair(name + " swatch", mark, Colors.Surface, MarkFloor));
            pairs.Add(new HexViewPair("viewport frame over " + name, ViewportEdgeOver(mark), mark, MarkFloor));
            if (region.Kind != HexRegionKind.Gap)
            {
                pairs.Add(new HexViewPair(name + " band on the track", mark, Colors.Track, MarkFloor));
                pairs.Add(new HexViewPair(name + " band beside the well", mark, Colors.Well, MarkFloor));
            }
        }

        return pairs;
    }

    /// <summary>Whether a color keeps a floor against every given color.</summary>
    /// <param name="candidate">The color to check.</param>
    /// <param name="floor">The contrast ratio to keep.</param>
    /// <param name="against">The colors it is drawn on or beside.</param>
    /// <returns>True when no ratio is below the floor.</returns>
    private static bool KeepsFloor(ArgbColor candidate, double floor, ReadOnlySpan<ArgbColor> against)
    {
        foreach (var surface in against)
        {
            if (WcagContrast.Ratio(candidate, surface) < floor)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One channel moved toward the ink by a number of 255ths of the distance.</summary>
    /// <param name="from">The base channel.</param>
    /// <param name="to">The ink channel.</param>
    /// <param name="step">How many 255ths to move.</param>
    /// <returns>The moved channel, rounded half to even.</returns>
    private static byte Toward(byte from, byte to, int step) =>
        (byte)Math.Round(from + ((to - from) * step / 255.0), MidpointRounding.ToEven);

    /// <summary>A Data region's fitted text or mark color, from the bounded cache when it holds one.</summary>
    /// <param name="cache">The text or the mark cache.</param>
    /// <param name="baseColor">The region's base color.</param>
    /// <param name="text">True for the text color (4.5 on the surface), false for the mark color.</param>
    /// <returns>The fitted color.</returns>
    private ArgbColor Fitted(ConcurrentDictionary<ArgbColor, ArgbColor> cache, ArgbColor baseColor, bool text)
    {
        if (cache.TryGetValue(baseColor, out var fitted))
        {
            return fitted;
        }

        fitted = text
            ? Fit(baseColor, Colors.Ink, TextFloor, Colors.Surface)
            : Fit(baseColor, Colors.Ink, MarkFloor, Colors.Track, Colors.Surface, Colors.Well);
        if (cache.Count >= MaximumCachedColors)
        {
            // The cache starts over instead of growing; a host rarely gives more than a few dozen base colors.
            cache.Clear();
        }

        cache[baseColor] = fitted;
        return fitted;
    }
}
