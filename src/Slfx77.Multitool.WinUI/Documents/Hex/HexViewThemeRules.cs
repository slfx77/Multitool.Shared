// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The pure rules of the hex view's theme: the resource keys of <c>Styles/HexViewStyles.xaml</c>, the stated color
///     each theme brush carries in Dark and Light, and which <see cref="HexViewPalette" /> draws the code-built parts
///     for a theme.
/// </summary>
/// <remarks>
///     <para>
///         Two halves draw the view and must agree. The markup half is the style dictionary: its brushes are theme
///         resources, so the columns, bars, captions and icons follow Light, Dark and High Contrast by themselves. The
///         code half is the palette: the legend's swatches, the region colors and search match of the hex column, and
///         the minimap's bands and viewport frame. Each stated brush of the dictionary carries the palette's color for
///         its role (<see cref="StatedColor" />), which HexViewThemeRulesTests checks against the dictionary itself,
///         so a color changed in one half and not the other fails a test. This replaces BMT's
///         HexViewThemeSourceContractTests, which compared App.xaml with its own palette.
///     </para>
///     <para>
///         This file depends only on the base class library and Core, so it is linked into the WinUI test project.
///         Every member is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexViewThemeRules
{
    /// <summary>The surface under the legend, the hex area, the minimap panel and the search field.</summary>
    public const string SurfaceBrushKey = "MultitoolHexSurfaceBrush";

    /// <summary>The search bar and the position line.</summary>
    public const string BarBrushKey = "MultitoolHexBarBrush";

    /// <summary>The minimap's container around its strip.</summary>
    public const string WellBrushKey = "MultitoolHexWellBrush";

    /// <summary>
    ///     The thin divider inside the search field; decorative, so it has no stated color or contrast floor.
    /// </summary>
    public const string DividerBrushKey = "MultitoolHexDividerBrush";

    /// <summary>A hex byte no region colors.</summary>
    public const string ByteForegroundBrushKey = "MultitoolHexByteForegroundBrush";

    /// <summary>The offset column.</summary>
    public const string OffsetForegroundBrushKey = "MultitoolHexOffsetForegroundBrush";

    /// <summary>The ASCII column.</summary>
    public const string AsciiForegroundBrushKey = "MultitoolHexAsciiForegroundBrush";

    /// <summary>The minimap caption, the search result count and the search toggle's icon.</summary>
    public const string SecondaryForegroundBrushKey = "MultitoolHexSecondaryForegroundBrush";

    /// <summary>The zoom slider's two labels.</summary>
    public const string TertiaryForegroundBrushKey = "MultitoolHexTertiaryForegroundBrush";

    /// <summary>The previous and next icons inside the search field.</summary>
    public const string IconForegroundBrushKey = "MultitoolHexIconForegroundBrush";

    /// <summary>The position line, the status line and the legend's text.</summary>
    public const string PositionForegroundBrushKey = "MultitoolHexPositionForegroundBrush";

    /// <summary>Border: the surface card of the legend, the hex area and the minimap panel (corner radius 4).</summary>
    public const string SurfaceBorderStyleKey = "MultitoolHexSurfaceBorderStyle";

    /// <summary>Border: the bar of the search panel and the position line (corner radius 4).</summary>
    public const string BarBorderStyleKey = "MultitoolHexBarBorderStyle";

    /// <summary>Border: the minimap's well around its scroll viewer (margin 4, corner radius 4).</summary>
    public const string WellBorderStyleKey = "MultitoolHexWellBorderStyle";

    /// <summary>TextBlock: the offset column (Consolas 12, 14.4 px rows, not selectable).</summary>
    public const string OffsetTextStyleKey = "MultitoolHexOffsetTextStyle";

    /// <summary>TextBlock: the hex column (Consolas 12, 14.4 px rows, selectable).</summary>
    public const string ByteTextStyleKey = "MultitoolHexByteTextStyle";

    /// <summary>TextBlock: the ASCII column (Consolas 12, 14.4 px rows, selectable).</summary>
    public const string AsciiTextStyleKey = "MultitoolHexAsciiTextStyle";

    /// <summary>TextBlock: the position line (Consolas 10, selectable).</summary>
    public const string PositionTextStyleKey = "MultitoolHexPositionTextStyle";

    /// <summary>TextBlock: the status line (12, wrapping, selectable).</summary>
    public const string StatusTextStyleKey = "MultitoolHexStatusTextStyle";

    /// <summary>TextBlock: a legend label (10).</summary>
    public const string LegendTextStyleKey = "MultitoolHexLegendTextStyle";

    /// <summary>TextBlock: the minimap's caption (10, secondary, centered).</summary>
    public const string CaptionTextStyleKey = "MultitoolHexCaptionTextStyle";

    /// <summary>TextBlock: the search result count (12, secondary).</summary>
    public const string ResultTextStyleKey = "MultitoolHexResultTextStyle";

    /// <summary>TextBlock: the zoom slider's labels (9, tertiary).</summary>
    public const string ZoomLabelTextStyleKey = "MultitoolHexZoomLabelTextStyle";

    /// <summary>FontIcon: the previous and next icons inside the search field (11).</summary>
    public const string FieldIconStyleKey = "MultitoolHexFieldIconStyle";

    /// <summary>FontIcon: the search toggle's icon on the legend bar (14, secondary).</summary>
    public const string ToggleIconStyleKey = "MultitoolHexToggleIconStyle";

    /// <summary>Border: the search field around the query box and its previous and next buttons.</summary>
    public const string SearchFieldBorderStyleKey = "MultitoolHexSearchFieldBorderStyle";

    /// <summary>Border: the one-pixel divider inside the search field.</summary>
    public const string DividerStyleKey = "MultitoolHexDividerStyle";

    /// <summary>TextBox: the borderless query box inside the search field.</summary>
    public const string SearchBoxStyleKey = "MultitoolHexSearchBoxStyle";

    /// <summary>Button: the borderless 28 by 28 previous and next buttons inside the search field.</summary>
    public const string FieldButtonStyleKey = "MultitoolHexFieldButtonStyle";

    /// <summary>Button: the borderless search toggle on the legend bar.</summary>
    public const string ToggleButtonStyleKey = "MultitoolHexToggleButtonStyle";

    /// <summary>TextBox: the read-only, no-wrap monospace page of Text mode.</summary>
    public const string TextPageStyleKey = "MultitoolHexTextPageStyle";

    /// <summary>The system color resource every surface brush takes under High Contrast.</summary>
    public const string HighContrastSurfaceColorKey = "SystemColorWindowColor";

    /// <summary>The system color resource every text and icon brush takes under High Contrast.</summary>
    public const string HighContrastTextColorKey = "SystemColorWindowTextColor";

    /// <summary>The system color resource of a search match under High Contrast.</summary>
    public const string HighContrastHighlightColorKey = "SystemColorHotlightColor";

    /// <summary>Every brush whose Dark and Light colors are the palette's stated colors, in dictionary order.</summary>
    public static IReadOnlyList<string> StatedBrushKeys { get; } =
    [
        SurfaceBrushKey,
        BarBrushKey,
        WellBrushKey,
        ByteForegroundBrushKey,
        OffsetForegroundBrushKey,
        AsciiForegroundBrushKey,
        SecondaryForegroundBrushKey,
        TertiaryForegroundBrushKey,
        IconForegroundBrushKey,
        PositionForegroundBrushKey
    ];

    /// <summary>Whether a stated brush is a surface, which takes the window color under High Contrast.</summary>
    /// <param name="brushKey">One of <see cref="StatedBrushKeys" />.</param>
    /// <returns>True for the surface, the bar and the well; false for every text and icon brush.</returns>
    /// <exception cref="ArgumentException">The key is not a stated brush.</exception>
    public static bool IsSurface(string brushKey)
    {
        _ = StatedColor(HexViewColors.Dark, brushKey);
        return brushKey is SurfaceBrushKey or BarBrushKey or WellBrushKey;
    }

    /// <summary>The palette's color a stated brush carries in a theme.</summary>
    /// <param name="colors">
    ///     The theme's stated colors, <see cref="HexViewColors.Dark" /> or <see cref="HexViewColors.Light" />.
    /// </param>
    /// <param name="brushKey">One of <see cref="StatedBrushKeys" />.</param>
    /// <returns>The color the dictionary must give the brush in that theme.</returns>
    /// <exception cref="ArgumentNullException">The colors or the key are null.</exception>
    /// <exception cref="ArgumentException">The key is not a stated brush.</exception>
    public static ArgbColor StatedColor(HexViewColors colors, string brushKey)
    {
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentNullException.ThrowIfNull(brushKey);
        return brushKey switch
        {
            SurfaceBrushKey => colors.Surface,
            BarBrushKey => colors.Bar,
            WellBrushKey => colors.Well,
            ByteForegroundBrushKey => colors.ByteText,
            OffsetForegroundBrushKey => colors.OffsetText,
            AsciiForegroundBrushKey => colors.AsciiText,
            SecondaryForegroundBrushKey => colors.SecondaryText,
            TertiaryForegroundBrushKey => colors.TertiaryText,
            IconForegroundBrushKey => colors.Icon,
            PositionForegroundBrushKey => colors.PositionText,
            _ => throw new ArgumentException("Not a stated hex view brush: " + brushKey, nameof(brushKey))
        };
    }

    /// <summary>
    ///     The palette for a view's theme, as BMT's HexViewTheme.For chose it: under High Contrast the system's window,
    ///     window text and hotlight colors when all three are known, otherwise the view's own Light or Dark theme.
    /// </summary>
    /// <param name="light">Whether the view's ActualTheme is Light; false for Dark.</param>
    /// <param name="highContrast">Whether High Contrast is on.</param>
    /// <param name="window">SystemColorWindowColor, or null when the application's resources lack it.</param>
    /// <param name="windowText">SystemColorWindowTextColor, or null when it is missing.</param>
    /// <param name="hotlight">SystemColorHotlightColor, or null when it is missing.</param>
    /// <returns>
    ///     A new <see cref="HexViewPalette.ForSystemColors" /> palette under High Contrast, otherwise the shared
    ///     <see cref="HexViewPalette.Light" /> or <see cref="HexViewPalette.Dark" /> instance.
    /// </returns>
    public static HexViewPalette PaletteFor(bool light, bool highContrast, ArgbColor? window, ArgbColor? windowText,
        ArgbColor? hotlight)
    {
        if (highContrast && window is { } surface && windowText is { } text && hotlight is { } match)
        {
            return HexViewPalette.ForSystemColors(surface, text, match);
        }

        return light ? HexViewPalette.Light : HexViewPalette.Dark;
    }
}
