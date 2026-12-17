// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Styles/NOTICE.md and Documents/Hex/NOTICE.md in WinUI for source provenance.

using System.Xml.Linq;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the hex view's two theme halves together: the brushes of Styles/HexViewStyles.xaml (read as text from the
///     embedded dictionary, never loaded as XAML) carry Core's HexViewColors in Dark and Light and the system colors in
///     High Contrast, and the palette is chosen as BMT chose it.
/// </summary>
public sealed class HexViewThemeRulesTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    /// <summary>Catches a brush recolored in the dictionary but not in HexViewColors, or the other way round.</summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void StatedBrushesCarryThePalettesColors(string theme)
    {
        var colors = theme == "Dark" ? HexViewColors.Dark : HexViewColors.Light;
        var brushes = Brushes(theme);

        foreach (var key in HexViewThemeRules.StatedBrushKeys)
        {
            Assert.True(brushes.TryGetValue(key, out var color), key + " is missing from " + theme);
            Assert.Equal(HexViewThemeRules.StatedColor(colors, key), WcagContrast.ParseXamlColor(color));
        }
    }

    /// <summary>Catches a High Contrast brush that keeps a fixed color instead of the system's.</summary>
    [Fact]
    public void HighContrastBrushesTakeTheSystemColors()
    {
        var brushes = Brushes("HighContrast");

        foreach (var key in HexViewThemeRules.StatedBrushKeys)
        {
            var expected = HexViewThemeRules.IsSurface(key)
                ? HexViewThemeRules.HighContrastSurfaceColorKey
                : HexViewThemeRules.HighContrastTextColorKey;
            Assert.Equal("{ThemeResource " + expected + "}", brushes[key]);
        }
    }

    /// <summary>Catches a brush defined in one theme only, which would fall back to another theme's color.</summary>
    [Fact]
    public void EveryThemeDefinesTheSameBrushes()
    {
        var dark = Brushes("Dark").Keys.Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(dark, Brushes("Light").Keys.Order(StringComparer.Ordinal));
        Assert.Equal(dark, Brushes("HighContrast").Keys.Order(StringComparer.Ordinal));
        Assert.Equal(
            HexViewThemeRules.StatedBrushKeys.Append(HexViewThemeRules.DividerBrushKey).Order(StringComparer.Ordinal),
            dark);
    }

    /// <summary>Catches a style the code-built parts read that the dictionary no longer defines.</summary>
    [Fact]
    public void EveryStyleTheViewReadsIsDefined()
    {
        var styles = Dictionary().Root!.Elements(Presentation + "Style")
            .Select(static style => (string?)style.Attribute(Xaml + "Key"))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var key in new[]
                 {
                     HexViewThemeRules.SurfaceBorderStyleKey, HexViewThemeRules.BarBorderStyleKey,
                     HexViewThemeRules.WellBorderStyleKey, HexViewThemeRules.OffsetTextStyleKey,
                     HexViewThemeRules.ByteTextStyleKey, HexViewThemeRules.AsciiTextStyleKey,
                     HexViewThemeRules.PositionTextStyleKey, HexViewThemeRules.StatusTextStyleKey,
                     HexViewThemeRules.LegendTextStyleKey, HexViewThemeRules.CaptionTextStyleKey,
                     HexViewThemeRules.ResultTextStyleKey, HexViewThemeRules.ZoomLabelTextStyleKey,
                     HexViewThemeRules.FieldIconStyleKey, HexViewThemeRules.ToggleIconStyleKey,
                     HexViewThemeRules.SearchFieldBorderStyleKey, HexViewThemeRules.DividerStyleKey,
                     HexViewThemeRules.SearchBoxStyleKey, HexViewThemeRules.FieldButtonStyleKey,
                     HexViewThemeRules.ToggleButtonStyleKey, HexViewThemeRules.TextPageStyleKey
                 })
        {
            Assert.Contains(key, styles);
        }
    }

    /// <summary>
    ///     Catches a High Contrast view drawn with the Dark or Light palette, or with partial system colors.
    /// </summary>
    [Fact]
    public void PaletteFollowsHighContrastThenTheViewsTheme()
    {
        var window = new ArgbColor(0xFF, 0, 0, 0);
        var text = new ArgbColor(0xFF, 0xFF, 0xFF, 0xFF);
        var hotlight = new ArgbColor(0xFF, 0x75, 0xE9, 0xFC);

        var system = HexViewThemeRules.PaletteFor(true, true, window, text, hotlight);

        Assert.Equal(window, system.Colors.Surface);
        Assert.Equal(text, system.Colors.ByteText);
        Assert.Equal(hotlight, system.Colors.Highlight);
        Assert.False(system.Colors.TintsText);
        Assert.Same(HexViewPalette.Light, HexViewThemeRules.PaletteFor(true, false, window, text, hotlight));
        Assert.Same(HexViewPalette.Dark, HexViewThemeRules.PaletteFor(false, false, window, text, hotlight));
        Assert.Same(HexViewPalette.Dark, HexViewThemeRules.PaletteFor(false, true, window, null, hotlight));
        Assert.Same(HexViewPalette.Light, HexViewThemeRules.PaletteFor(true, true, null, text, hotlight));
    }

    /// <summary>Catches a key outside the stated set being given a color.</summary>
    [Fact]
    public void UnknownBrushKeysAreRefused()
    {
        Assert.Throws<ArgumentException>(() =>
            HexViewThemeRules.StatedColor(HexViewColors.Dark, HexViewThemeRules.DividerBrushKey));
        Assert.Throws<ArgumentException>(() => HexViewThemeRules.IsSurface("MultitoolCardBorderBrush"));
    }

    /// <summary>The brushes of one theme dictionary, by key, with their Color attribute's text.</summary>
    private static Dictionary<string, string> Brushes(string theme)
    {
        var dictionary = Dictionary().Root!
            .Element(Presentation + "ResourceDictionary.ThemeDictionaries")!
            .Elements(Presentation + "ResourceDictionary")
            .Single(element => (string?)element.Attribute(Xaml + "Key") == theme);
        return dictionary.Elements(Presentation + "SolidColorBrush").ToDictionary(
            static brush => (string)brush.Attribute(Xaml + "Key")!,
            static brush => (string)brush.Attribute("Color")!,
            StringComparer.Ordinal);
    }

    /// <summary>The style dictionary, embedded into this test assembly from the WinUI project.</summary>
    private static XDocument Dictionary()
    {
        using var stream = typeof(HexViewThemeRulesTests).Assembly.GetManifestResourceStream("HexViewStyles.xaml") ??
                           throw new InvalidOperationException("HexViewStyles.xaml is not embedded.");
        return XDocument.Load(stream);
    }
}
