// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Windows.Foundation;
using Windows.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Draws planned map markers, their label pills and hover or selection outlines in viewport DIPs.</summary>
/// <remarks>
///     The look is the World tab's (Bethesda Multitool <c>WorldMapOverviewRenderer</c>): a marker without art is a dot
///     of its category color at alpha 200 with a one-DIP white outline; a drawn footprint is a one-DIP rotated outline
///     in the category color, reddish when approximated, with a six-DIP center dot; a label is Segoe UI 10 in a dark
///     pill to the right of the marker, vertically centered on it. Hover and selection outlines follow the marker's
///     footprint when it has one, else a circle on layers that use footprints, else the marker's hit square. Text
///     layouts are cached per label for the renderer's lifetime, which ends with the document, device or canvas.
/// </remarks>
internal sealed class MapMarkerRenderer : IDisposable
{
    /// <summary>The radius in DIPs of the click dot drawn at the center of a footprint.</summary>
    internal const float FootprintCenterRadius = 6;

    /// <summary>The most cached label layouts before the cache is cleared.</summary>
    private const int MaximumCachedLabels = 2048;

    private static readonly Color ApproximateFootprintColor = Color.FromArgb(180, 255, 100, 100);
    private static readonly Color LabelPillColor = Color.FromArgb(200, 0, 0, 0);
    private static readonly Color LabelPillOutlineColor = Color.FromArgb(90, 255, 255, 255);
    private static readonly Color White = Color.FromArgb(255, 255, 255, 255);
    private readonly Dictionary<string, CanvasTextLayout> _labels = new(StringComparer.Ordinal);
    private CanvasTextFormat? _labelFormat;

    /// <summary>Releases the cached text layouts and format.</summary>
    public void Dispose()
    {
        foreach (var layout in _labels.Values)
        {
            layout.Dispose();
        }

        _labels.Clear();
        _labelFormat?.Dispose();
        _labelFormat = null;
    }

    /// <summary>Draws one planned marker and, when planned, its label.</summary>
    /// <param name="device">The canvas's current device, used for text layouts.</param>
    /// <param name="drawing">The active drawing session in viewport DIPs.</param>
    /// <param name="item">The planned marker.</param>
    /// <param name="labelColor">The straight-alpha label text color.</param>
    internal void Draw(CanvasDevice device, CanvasDrawingSession drawing, in MapMarkerDrawItem item,
        Vector4 labelColor)
    {
        var opacity = (float)item.Opacity;
        var center = new Vector2((float)item.Center.X, (float)item.Center.Y);
        Span<MapPoint> corners = stackalloc MapPoint[4];
        float halfWidth;
        if (item.DrawsFootprint && item.TryGetFootprintCorners(corners))
        {
            var outline = item.IsApproximateFootprint
                ? Fade(ApproximateFootprintColor, opacity)
                : ToColor(item.Color, opacity);
            for (var index = 0; index < 4; index++)
            {
                drawing.DrawLine(ToVector(corners[index]), ToVector(corners[(index + 1) & 3]), outline, 1);
            }

            drawing.FillCircle(center, FootprintCenterRadius, ToColor(item.Color, opacity));
            drawing.DrawCircle(center, FootprintCenterRadius, Fade(White, opacity), 1);
            halfWidth = Math.Max((float)item.Radius, FootprintCenterRadius);
        }
        else
        {
            var radius = (float)item.Radius;
            drawing.FillCircle(center, radius, ToColor(item.Color, opacity * 200 / 255f));
            drawing.DrawCircle(center, radius, Fade(White, opacity), 1);
            halfWidth = radius;
        }

        if (item.DrawsLabel)
        {
            DrawLabel(device, drawing, item.Marker.Label, center, halfWidth, labelColor, opacity);
        }
    }

    /// <summary>Outlines one marker for hover or selection.</summary>
    /// <param name="device">The canvas's current device, used for the rotated outline geometry.</param>
    /// <param name="drawing">The active drawing session in viewport DIPs.</param>
    /// <param name="item">The marker resolved at the current scale.</param>
    /// <param name="highlight">The outline colors, widths and fallback radius.</param>
    internal static void DrawHighlight(CanvasDevice device, CanvasDrawingSession drawing, in MapMarkerDrawItem item,
        Highlight highlight)
    {
        var center = new Vector2((float)item.Center.X, (float)item.Center.Y);
        Span<MapPoint> corners = stackalloc MapPoint[4];
        if (item.TryGetFootprintCorners(corners))
        {
            using var geometry = CanvasGeometry.CreatePolygon(device,
                [ToVector(corners[0]), ToVector(corners[1]), ToVector(corners[2]), ToVector(corners[3])]);
            if (highlight.UnderlayStroke > 0)
            {
                drawing.DrawGeometry(geometry, highlight.Underlay, highlight.UnderlayStroke);
            }

            drawing.DrawGeometry(geometry, highlight.Color, highlight.Stroke);
            return;
        }

        if (item.UsesFootprints)
        {
            if (highlight.UnderlayStroke > 0)
            {
                drawing.DrawCircle(center, highlight.FallbackRadius, highlight.Underlay, highlight.UnderlayStroke);
            }

            drawing.DrawCircle(center, highlight.FallbackRadius, highlight.Color, highlight.Stroke);
            return;
        }

        var half = item.HitRadius;
        var square = new Rect(item.Center.X - half, item.Center.Y - half, half * 2, half * 2);
        if (highlight.UnderlayStroke > 0)
        {
            drawing.DrawRectangle(square, highlight.Underlay, highlight.UnderlayStroke);
        }

        drawing.DrawRectangle(square, highlight.Color, highlight.Stroke);
    }

    /// <summary>Converts a validated normalized straight RGBA color to native channels, scaling its alpha.</summary>
    /// <param name="value">The normalized color.</param>
    /// <param name="opacity">The alpha multiplier between zero and one.</param>
    /// <returns>The native color.</returns>
    internal static Color ToColor(Vector4 value, float opacity = 1)
    {
        return Color.FromArgb((byte)MathF.Round(Math.Clamp(value.W * opacity, 0, 1) * 255),
            (byte)MathF.Round(value.X * 255), (byte)MathF.Round(value.Y * 255), (byte)MathF.Round(value.Z * 255));
    }

    /// <summary>Draws a label to the right of the marker art in a dark rounded pill, vertically centered on the marker.</summary>
    /// <param name="device">The device for the cached layout.</param>
    /// <param name="drawing">The drawing session.</param>
    /// <param name="text">The non-empty label.</param>
    /// <param name="center">The marker center.</param>
    /// <param name="halfWidth">The half width of the drawn marker art.</param>
    /// <param name="color">The text color.</param>
    /// <param name="opacity">The marker's opacity.</param>
    private void DrawLabel(CanvasDevice device, CanvasDrawingSession drawing, string text, Vector2 center,
        float halfWidth, Vector4 color, float opacity)
    {
        var layout = GetLayout(device, text);
        var bounds = layout.LayoutBounds;
        const float paddingX = 4;
        const float paddingY = 2;
        // The gap exceeds the horizontal padding, so the pill never touches the marker art.
        const float gap = paddingX + 4;
        var textLeft = center.X + halfWidth + gap;
        var textTop = center.Y - (float)(bounds.Top + bounds.Height / 2);
        var pill = new Rect(textLeft + bounds.Left - paddingX, textTop + bounds.Top - paddingY,
            bounds.Width + paddingX * 2, bounds.Height + paddingY * 2);
        drawing.FillRoundedRectangle(pill, 3, 3, Fade(LabelPillColor, opacity));
        drawing.DrawRoundedRectangle(pill, 3, 3, Fade(LabelPillOutlineColor, opacity), .5f);
        drawing.DrawTextLayout(layout, new Vector2(textLeft, textTop), ToColor(color, opacity));
    }

    /// <summary>Returns the cached single-line layout of a label, creating it on first use.</summary>
    /// <param name="device">The device.</param>
    /// <param name="text">The label.</param>
    /// <returns>The layout, owned by this renderer.</returns>
    private CanvasTextLayout GetLayout(CanvasDevice device, string text)
    {
        if (_labels.TryGetValue(text, out var layout))
        {
            return layout;
        }

        if (_labels.Count >= MaximumCachedLabels)
        {
            foreach (var cached in _labels.Values)
            {
                cached.Dispose();
            }

            _labels.Clear();
        }

        _labelFormat ??= new CanvasTextFormat
        {
            FontFamily = "Segoe UI", FontSize = 10, WordWrapping = CanvasWordWrapping.NoWrap
        };
        layout = new CanvasTextLayout(device, text, _labelFormat, 0, 0);
        _labels.Add(text, layout);
        return layout;
    }

    /// <summary>Scales a native color's alpha.</summary>
    /// <param name="color">The color.</param>
    /// <param name="opacity">The multiplier between zero and one.</param>
    /// <returns>The faded color.</returns>
    private static Color Fade(Color color, float opacity)
    {
        return Color.FromArgb((byte)MathF.Round(color.A * Math.Clamp(opacity, 0, 1)), color.R, color.G, color.B);
    }

    /// <summary>Converts a viewport point to a native vector.</summary>
    /// <param name="point">The point in DIPs.</param>
    /// <returns>The vector.</returns>
    private static Vector2 ToVector(MapPoint point)
    {
        return new Vector2((float)point.X, (float)point.Y);
    }

    /// <summary>The colors, widths and fallback radius of a hover or selection outline.</summary>
    /// <param name="Color">The outline color.</param>
    /// <param name="Stroke">The outline width in DIPs.</param>
    /// <param name="Underlay">The color drawn under the outline.</param>
    /// <param name="UnderlayStroke">The underlay width in DIPs; zero draws none.</param>
    /// <param name="FallbackRadius">The circle radius for markers without a footprint on footprint layers.</param>
    internal readonly record struct Highlight(
        Color Color,
        float Stroke,
        Color Underlay,
        float UnderlayStroke,
        float FallbackRadius);
}
