// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The colors the hex view states for one theme: the legend, the offset, hex and ASCII columns, the search bar,
///     the position line and the minimap. <see cref="Dark" /> and <see cref="Light" /> are BMT Raw View's stated
///     colors; <see cref="HexViewPalette.ForSystemColors" /> builds the High Contrast set.
/// </summary>
public sealed record HexViewColors
{
    /// <summary>The dark theme's stated colors.</summary>
    public static HexViewColors Dark { get; } = new()
    {
        Surface = WcagContrast.ParseXamlColor("#1E1E1E"),
        Bar = WcagContrast.ParseXamlColor("#252526"),
        Well = WcagContrast.ParseXamlColor("#2D2D2D"),
        Track = WcagContrast.ParseXamlColor("#323232"),
        Ink = WcagContrast.ParseXamlColor("#FFFFFF"),
        ByteText = WcagContrast.ParseXamlColor("#D4D4D4"),
        OffsetText = WcagContrast.ParseXamlColor("#569CD6"),
        AsciiText = WcagContrast.ParseXamlColor("#868686"),
        SecondaryText = WcagContrast.ParseXamlColor("#8C8C8C"),
        TertiaryText = WcagContrast.ParseXamlColor("#868686"),
        Icon = WcagContrast.ParseXamlColor("#AAAAAA"),
        PositionText = WcagContrast.ParseXamlColor("#CCCCCC"),
        Highlight = WcagContrast.ParseXamlColor("#FF8C00"),
        ViewportFill = WcagContrast.ParseXamlColor("#40FFFFFF"),
        SearchOpenFill = WcagContrast.ParseXamlColor("#40888888")
    };

    /// <summary>The light theme's stated colors.</summary>
    public static HexViewColors Light { get; } = new()
    {
        Surface = WcagContrast.ParseXamlColor("#F3F3F3"),
        Bar = WcagContrast.ParseXamlColor("#E8E8E8"),
        Well = WcagContrast.ParseXamlColor("#DCDCDC"),
        Track = WcagContrast.ParseXamlColor("#E8E8E8"),
        Ink = WcagContrast.ParseXamlColor("#000000"),
        ByteText = WcagContrast.ParseXamlColor("#333333"),
        OffsetText = WcagContrast.ParseXamlColor("#0066CC"),
        AsciiText = WcagContrast.ParseXamlColor("#606060"),
        SecondaryText = WcagContrast.ParseXamlColor("#666666"),
        TertiaryText = WcagContrast.ParseXamlColor("#6E6E6E"),
        Icon = WcagContrast.ParseXamlColor("#555555"),
        PositionText = WcagContrast.ParseXamlColor("#333333"),
        Highlight = WcagContrast.ParseXamlColor("#FF8C00"),
        ViewportFill = WcagContrast.ParseXamlColor("#40000000"),
        SearchOpenFill = WcagContrast.ParseXamlColor("#40888888")
    };

    /// <summary>The background of the legend, the hex area, the search field and the minimap panel.</summary>
    public required ArgbColor Surface { get; init; }

    /// <summary>The background of the search bar and the position line.</summary>
    public required ArgbColor Bar { get; init; }

    /// <summary>The minimap's container, seen beside and under the drawn strip.</summary>
    public required ArgbColor Well { get; init; }

    /// <summary>The minimap strip where no region is: bytes no region covers, and gap regions.</summary>
    public required ArgbColor Track { get; init; }

    /// <summary>
    ///     The theme's strongest text color. A region color is moved toward it until it keeps its floor, and it is
    ///     the color of an emphasis region and of the viewport frame's outer line.
    /// </summary>
    public required ArgbColor Ink { get; init; }

    /// <summary>A hex byte no region colors.</summary>
    public required ArgbColor ByteText { get; init; }

    /// <summary>The offset column.</summary>
    public required ArgbColor OffsetText { get; init; }

    /// <summary>The ASCII column, and the bytes of a gap region.</summary>
    public required ArgbColor AsciiText { get; init; }

    /// <summary>The minimap's caption, the search result count and the search button's icon.</summary>
    public required ArgbColor SecondaryText { get; init; }

    /// <summary>The two labels of the minimap's zoom slider.</summary>
    public required ArgbColor TertiaryText { get; init; }

    /// <summary>The previous and next icons of the search field.</summary>
    public required ArgbColor Icon { get; init; }

    /// <summary>The position line, the legend's text and the edge of a swatch that needs one.</summary>
    public required ArgbColor PositionText { get; init; }

    /// <summary>The base color of a search match's bytes, fitted to the surface as a region color is.</summary>
    public required ArgbColor Highlight { get; init; }

    /// <summary>The translucent fill of the minimap's viewport frame; none under High Contrast.</summary>
    public ArgbColor? ViewportFill { get; init; }

    /// <summary>The translucent fill under the search button while the bar is open; none under High Contrast.</summary>
    public ArgbColor? SearchOpenFill { get; init; }

    /// <summary>Whether a region colors its bytes. Under High Contrast every byte is the system's text color.</summary>
    public bool TintsText { get; init; } = true;
}
