// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the waveform's colors and outline, read as text from NativeWaveformDrawing.cs embedded into this assembly
///     (it needs a XAML host to run): each channel's path is loaded from markup whose fill and outline are the theme
///     resource AccentFillColorDefaultBrush (owner, December 21: the accent color, the outline smoothed), so light,
///     dark and high contrast follow the theme; the marker keeps the control's foreground. Near misses: a shape on the
///     foreground or faded (the dull grey block), an outline of level column tops, separate bars, and a stated accent
///     color that would not follow the theme.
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

    /// <summary>Each channel is one shape filled and outlined with the accent theme resource at full strength.</summary>
    [Fact]
    public void TheShapeUsesTheAccentThemeBrush()
    {
        var source = Source();

        Assert.Contains("Fill=\\\"{ThemeResource AccentFillColorDefaultBrush}\\\"", source, StringComparison.Ordinal);
        Assert.Contains("Stroke=\\\"{ThemeResource AccentFillColorDefaultBrush}\\\"", source, StringComparison.Ordinal);
        Assert.Contains("XamlReader.Load(ShapePathMarkup)", source, StringComparison.Ordinal);
        Assert.Contains("_shapes.Children.Add(CreatePath(figure));", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Opacity", source, StringComparison.Ordinal);
    }

    /// <summary>The outline is the shared smooth curve through the peaks, drawn as curves and not as level tops.</summary>
    [Fact]
    public void TheOutlineIsTheSharedSmoothCurve()
    {
        var source = Source();

        Assert.Contains("AudioWaveformOutline.Slopes(positions, high, slopes);", source, StringComparison.Ordinal);
        Assert.Contains("AudioWaveformOutline.Slopes(positions, low, slopes);", source, StringComparison.Ordinal);
        Assert.Contains("new PolyBezierSegment { Points = points }", source, StringComparison.Ordinal);
        Assert.DoesNotContain("LineGeometry", source, StringComparison.Ordinal);
    }

    /// <summary>The marker stays on the foreground; no color is stated in code.</summary>
    [Fact]
    public void TheMarkerKeepsTheForegroundAndNoColorIsStated()
    {
        var source = Source();

        Assert.Contains("_marker.SetBinding(Border.BackgroundProperty, ForegroundBinding());", source,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Colors.", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Color.FromArgb", source, StringComparison.Ordinal);
    }
}
