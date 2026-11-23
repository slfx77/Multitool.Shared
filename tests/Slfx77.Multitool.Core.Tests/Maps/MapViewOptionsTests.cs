// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Pins the two view profiles: <see cref="MapViewOptions.Default" /> to the shared preview's original constants (so
///     existing hosts see no change) and <see cref="MapViewOptions.WorldMap" /> to the World tab's.
/// </summary>
public sealed class MapViewOptionsTests
{
    /// <summary>
    ///     The default profile equals the constants the preview hard-coded before options existed: the viewport's scale
    ///     limits and 0.9 fit, 1.2 zoom per wheel detent and button, left or middle panning past three DIPs, 360 DIPs per
    ///     second on a 16 ms timer, the checkerboard, black-under-amber selection and a six-DIP tolerance.
    /// </summary>
    /// <remarks>Control: the wheel factor follows the detent count, so a per-event rule fails the 240 and 60 cases.</remarks>
    [Fact]
    public void DefaultReproducesTheOriginalPreviewConstants()
    {
        var options = MapViewOptions.Default;
        Assert.Equal(MapViewportState.MinScale, options.MinimumScale);
        Assert.Equal(MapViewportState.MaxScale, options.MaximumScale);
        Assert.Equal(.9, options.FitMargin);
        Assert.Equal(MapWheelZoomMode.PerDetent, options.WheelMode);
        Assert.Equal(1.2, options.WheelFactor);
        Assert.Equal(1.2, options.ButtonZoomFactor);
        Assert.Equal(MapPanButtons.Left | MapPanButtons.Middle, options.PanButtons);
        Assert.Equal(3, options.DragThreshold);
        Assert.Equal(360, options.KeyboardPanSpeed);
        Assert.Equal(TimeSpan.FromMilliseconds(16), options.KeyboardPanInterval);
        Assert.Equal(MapBackgroundMode.Checkerboard, options.Background);
        Assert.Equal(Color(255, 203, 77), options.SelectionColor);
        Assert.Equal(2, options.SelectionStroke);
        Assert.Equal(Color(0, 0, 0), options.SelectionUnderlayColor);
        Assert.Equal(4, options.SelectionUnderlayStroke);
        Assert.False(options.QueryOnHover);
        Assert.False(options.ShowLegendOverlay);
        Assert.Equal(6, options.HitTolerance);
        foreach (var delta in new[] { 120, 240, 60, -120, -360, 0 })
        {
            Assert.Equal(Math.Pow(1.2, delta / 120.0), options.ResolveWheelFactor(delta));
        }

        Assert.Equal(1.44, options.ResolveWheelFactor(240), 12);
        Assert.Equal(MapViewportState.MaxScale, options.ClampScale(1e9));
        Assert.Equal(MapViewportState.MinScale, options.ClampScale(1e-9));
        Assert.Equal(.5, options.ClampScale(.5));
        var fit = MapViewportState.Fit(new MapRectangle(0, 0, 100, 50), 400, 300);
        Assert.Equal(MapViewportState.Fit(new MapRectangle(0, 0, 100, 50), 400, 300, options.FitMargin).Scale,
            fit.Scale);
    }

    /// <summary>
    ///     The World tab profile: 1.15 per wheel event whatever its magnitude, zoom clamped to 0.001 to 50, any button
    ///     pans, 22 DIPs per 33 ms keyboard tick, a solid (20, 20, 25) canvas, a four-DIP cyan selection without an
    ///     underlay, a three-DIP yellow hover, hover queries and the legend overlay.
    /// </summary>
    /// <remarks>Control: a per-detent rule gives 1.15 cubed for a 360 delta, and the World tab zooms out on zero.</remarks>
    [Fact]
    public void WorldMapReproducesTheWorldTabConstants()
    {
        var options = MapViewOptions.WorldMap;
        Assert.Equal(.001, options.MinimumScale);
        Assert.Equal(50, options.MaximumScale);
        Assert.Equal(.9, options.FitMargin);
        Assert.Equal(MapWheelZoomMode.PerEvent, options.WheelMode);
        Assert.Equal(1.15, options.ResolveWheelFactor(120));
        Assert.Equal(1.15, options.ResolveWheelFactor(360));
        Assert.Equal(1 / 1.15, options.ResolveWheelFactor(-1));
        Assert.Equal(1 / 1.15, options.ResolveWheelFactor(0));
        Assert.Equal(MapPanButtons.Any, options.PanButtons);
        Assert.Equal(3, options.DragThreshold);
        Assert.Equal(22, options.KeyboardPanSpeed * .033, 9);
        Assert.Equal(TimeSpan.FromMilliseconds(33), options.KeyboardPanInterval);
        Assert.Equal(MapBackgroundMode.Solid, options.Background);
        Assert.Equal(Color(20, 20, 25), options.BackgroundColor);
        Assert.Equal(Color(0, 200, 255), options.SelectionColor);
        Assert.Equal(4, options.SelectionStroke);
        Assert.Equal(0, options.SelectionUnderlayStroke);
        Assert.Equal(14, options.SelectionFallbackRadius);
        Assert.Equal(Color(255, 255, 0), options.HoverColor);
        Assert.Equal(3, options.HoverStroke);
        Assert.Equal(12, options.HoverFallbackRadius);
        Assert.True(options.QueryOnHover);
        Assert.True(options.ShowLegendOverlay);
        Assert.Equal(50, options.ClampScale(100));
        Assert.Equal(.001, options.ClampScale(.0001));
    }

    /// <summary>Copies keep every other value and revalidate the changed ones.</summary>
    [Fact]
    public void CopiesKeepOtherValuesAndRevalidate()
    {
        var tinted = MapViewOptions.WorldMap with { MarkerLabelColor = Color(255, 180, 60) };
        Assert.Equal(Color(255, 180, 60), tinted.MarkerLabelColor);
        Assert.Equal(MapViewOptions.WorldMap with { MarkerLabelColor = Vector4.One }, MapViewOptions.WorldMap);
        Assert.NotEqual(MapViewOptions.WorldMap, tinted);
        Assert.Equal(1.15, tinted.WheelFactor);
        Assert.Throws<ArgumentOutOfRangeException>(() => MapViewOptions.Default with { HitTolerance = -1 });
        var inverted = MapViewOptions.Default with { MinimumScale = 10, MaximumScale = 1 };
        Assert.Throws<InvalidOperationException>(() => inverted.ClampScale(5));
    }

    /// <summary>Every member rejects values outside its documented range.</summary>
    [Fact]
    public void InvalidValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { FitMargin = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { FitMargin = 1.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { FitMargin = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { MinimumScale = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { MaximumScale = 1e7 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { WheelFactor = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { ButtonZoomFactor = .5 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewOptions { WheelMode = (MapWheelZoomMode)3 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { PanButtons = (MapPanButtons)8 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { DragThreshold = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { KeyboardPanSpeed = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewOptions { KeyboardPanInterval = TimeSpan.Zero });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewOptions { KeyboardPanInterval = TimeSpan.FromSeconds(2) });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewOptions { Background = (MapBackgroundMode)5 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapViewOptions { HoverColor = new Vector4(1.5f, 0, 0, 1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapViewOptions { SelectionStroke = -2 });
        Assert.Throws<ArgumentOutOfRangeException>(() => MapViewOptions.Default.ClampScale(double.NaN));
        Assert.Equal(MapPanButtons.None, new MapViewOptions { PanButtons = MapPanButtons.None }.PanButtons);
    }

    /// <summary>Converts 8-bit channels to the normalized opaque color the options store.</summary>
    /// <param name="red">The red channel.</param>
    /// <param name="green">The green channel.</param>
    /// <param name="blue">The blue channel.</param>
    /// <returns>The color.</returns>
    private static Vector4 Color(byte red, byte green, byte blue)
    {
        return new Vector4(red / 255f, green / 255f, blue / 255f, 1);
    }
}
