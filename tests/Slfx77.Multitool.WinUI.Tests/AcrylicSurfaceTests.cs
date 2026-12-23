// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins that the window's acrylic backdrop shows on most surfaces (owner, December 21: "most if not all usages
///     of acrylic have disappeared. It's supposed to be applied on most surfaces"), read as text from AwtTheme.xaml
///     embedded into this assembly. The window sets one desktop acrylic backdrop; what the theme paints over it
///     decides how much is left. The window-wide brush adds no tint in the dark and light themes, and the rail,
///     header, panes and canvas are tints of at most 56 percent. Near misses: the window-wide tint of 71 percent that
///     hid the acrylic under every surface, and an opaque rail, pane or canvas color. In high contrast every
///     surface is the system's window color, with no material.
/// </summary>
public sealed class AcrylicSurfaceTests
{
    private static readonly string[] Surfaces = ["ExploreRailBrush", "ExploreHeaderBrush", "ExplorePaneBrush", "ExploreCanvasBrush"];

    private static string Theme(string name)
    {
        const string resource = "AwtTheme.xaml";
        using var stream = typeof(AcrylicSurfaceTests).Assembly.GetManifestResourceStream(resource) ??
                           throw new InvalidOperationException("Missing embedded source " + resource);
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        var start = source.IndexOf($"<ResourceDictionary x:Key=\"{name}\">", StringComparison.Ordinal);
        Assert.True(start >= 0, name + " theme dictionary");
        var end = source.IndexOf("</ResourceDictionary>", start, StringComparison.Ordinal);
        return source[start..end];
    }

    private static string Color(string theme, string key)
    {
        var match = Regex.Match(theme, $"x:Key=\"{key}\" Color=\"([^\"]+)\"");
        Assert.True(match.Success, key);
        return match.Groups[1].Value;
    }

    private static int Alpha(string color)
    {
        Assert.True(color.Length == 9 && color[0] == '#', color + " states its alpha");
        return int.Parse(color.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    /// <summary>The brush over the whole window leaves the acrylic as it is.</summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void TheWindowAddsNoTint(string theme) =>
        Assert.Equal(0, Alpha(Color(Theme(theme), "ExploreWindowTintBrush")));

    /// <summary>Rail, header, panes and canvas are tints, never opaque colors.</summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void TheLargeSurfacesLetTheAcrylicThrough(string theme)
    {
        var colors = Theme(theme);
        foreach (var surface in Surfaces)
        {
            Assert.InRange(Alpha(Color(colors, surface)), 1, 0x90);
        }
    }

    /// <summary>High contrast has no material: every surface is the system's window color.</summary>
    [Fact]
    public void HighContrastUsesTheSystemWindowColor()
    {
        var colors = Theme("HighContrast");
        foreach (var surface in Surfaces.Append("ExploreWindowTintBrush"))
        {
            Assert.Equal("{ThemeResource SystemColorWindowColor}", Color(colors, surface));
        }
    }
}
