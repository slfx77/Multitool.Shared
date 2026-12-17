// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>A small application window in the light or the dark theme, or cut from one to the other.</summary>
internal static class ThemePicture
{
    private const double Width = 128;
    private const double Height = 76;

    /// <summary>The slant of the cut between the two halves: how far it moves sideways per pixel of height.</summary>
    private const double Slant = 0.466;

    private sealed record Tones(uint Paper, uint Bar, uint Side, uint Accent, uint Line, uint Sheet);

    private static readonly Tones Dark = new(0x202020, 0x272727, 0x171717, 0x69CAFB, 0x777777, 0x353535);
    private static readonly Tones Light = new(0xF0F0F0, 0xFCFCFC, 0xE4E4E4, 0x0066B4, 0x888888, 0xFFFFFF);

    internal static Grid Create(string mode)
    {
        bool split = mode is not ("Dark" or "Light");
        var tones = mode == "Dark" ? Dark : split ? Light with { Paper = 0xE4E4E4, Bar = 0xFFFFFF, Side = 0xEEEEEE, Accent = 0x0075AC, Line = 0x777777 } : Light;
        var canvas = new Canvas { Width = Width, Height = Height };
        void Box(double left, double top, double width, double height, uint color, double radius = 0)
        {
            var box = new Rectangle { Width = width, Height = height, Fill = Brush(color), RadiusX = radius, RadiusY = radius };
            Canvas.SetLeft(box, left);
            Canvas.SetTop(box, top);
            canvas.Children.Add(box);
        }
        void Cut(double left, double top, double width, double height, uint color, double at)
        {
            if (!split)
            {
                return;
            }
            double middle = left + width * at, half = height / 2 * Slant;
            canvas.Children.Add(new Polygon
            {
                Fill = Brush(color),
                Points = [new Point(middle + half, top), new Point(left + width, top), new Point(left + width, top + height), new Point(middle - half, top + height)]
            });
        }
        Box(0, 0, Width, Height, tones.Paper);
        Cut(0, 0, Width, Height, 0x262626, 0.5);
        Box(2, 2, 124, 10, tones.Bar);
        Cut(2, 2, 124, 10, 0x393939, 0.61);
        for (int i = 0; i < 3; i++)
        {
            Box(107 + 6 * i, 5, 3, 3, tones.Line);
        }
        Box(2, 12, 32, 62, tones.Side);
        for (int i = 0; i < 3; i++)
        {
            Box(8, 22 + 9 * i, 20, 2, tones.Line);
        }
        Box(3, 29, 2, 6, tones.Accent);
        Box(42, 21, 36, 3, tones.Line);
        for (int i = 0; i < 2; i++)
        {
            int top = 31 + 19 * i;
            Box(42, top, 78, 15, tones.Sheet, 2);
            Cut(42, top, 78, 15, 0x404040, 0.27);
            Box(100, top + 5, 15, 5, i == 0 ? tones.Accent : tones.Line, 2.5);
        }
        canvas.Clip = new RectangleGeometry { Rect = new Rect(0, 0, Width, Height) };
        // The hairline lies over the picture, so its corners stay round.
        var edge = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x77, 0x77, 0x77, 0x77))
        };
        return new Grid { Width = Width, Height = Height, CornerRadius = new CornerRadius(4), Children = { canvas, edge } };
    }

    private static SolidColorBrush Brush(uint color) => new(Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color));
}
