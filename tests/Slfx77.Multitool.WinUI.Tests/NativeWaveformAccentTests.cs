// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the waveform's colors, read as text from NativeWaveformDrawing.cs embedded into this assembly (it needs a
///     XAML host to run): the played layer's path is loaded from markup whose fill and stroke are the theme resource
///     AccentFillColorDefaultBrush (BMT review update 141: draw the played part in the accent color), so light, dark
///     and high contrast follow the theme; the unplayed layer and the marker keep the control's foreground. Near
///     misses: both layers on the foreground (the solid near-black block in light mode), and a stated accent color
///     that would not follow the theme.
/// </summary>
public sealed class NativeWaveformAccentTests
{
    private const string Resource = "PlaybackSource.NativeWaveformDrawing.cs";

    private static string Source()
    {
        using var stream = typeof(NativeWaveformAccentTests).Assembly.GetManifestResourceStream(Resource) ??
                           throw new InvalidOperationException("Missing embedded source " + Resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The played path's markup carries the accent theme resource for both fill and stroke.</summary>
    [Fact]
    public void ThePlayedLayerUsesTheAccentThemeBrush()
    {
        var source = Source();

        Assert.Contains("Fill=\\\"{ThemeResource AccentFillColorDefaultBrush}\\\"", source, StringComparison.Ordinal);
        Assert.Contains("Stroke=\\\"{ThemeResource AccentFillColorDefaultBrush}\\\"", source, StringComparison.Ordinal);
        Assert.Contains("XamlReader.Load(PlayedPathMarkup)", source, StringComparison.Ordinal);
        Assert.Contains("_played.Children.Add(CreatePath(points, true));", source, StringComparison.Ordinal);
    }

    /// <summary>The unplayed layer and the marker stay on the foreground; no color is stated in code.</summary>
    [Fact]
    public void TheUnplayedLayerAndMarkerKeepTheForeground()
    {
        var source = Source();

        Assert.Contains("_unplayed.Children.Add(CreatePath(points, false));", source, StringComparison.Ordinal);
        Assert.Contains("_marker.SetBinding(Border.BackgroundProperty, ForegroundBinding());", source,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Colors.", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Color.FromArgb", source, StringComparison.Ordinal);
    }
}
