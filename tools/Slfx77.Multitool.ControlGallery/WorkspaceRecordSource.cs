// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Pictures cut from the concept's sheets.</summary>
internal static class SheetPicture
{
    /// <summary>A part of a sheet at a scale.</summary>
    internal static Canvas Cut(string path, double sheetWidth, Rect part, double scale)
    {
        var sheet = new Image { Source = new BitmapImage(new Uri(path)), Width = sheetWidth * scale, Stretch = Stretch.Uniform };
        Canvas.SetLeft(sheet, -part.X * scale);
        Canvas.SetTop(sheet, -part.Y * scale);
        var size = new Size(part.Width * scale, part.Height * scale);
        return new Canvas
        {
            Width = size.Width, Height = size.Height, Clip = new RectangleGeometry { Rect = new Rect(new Point(), size) }, Children = { sheet }
        };
    }

    /// <summary>A picture in a frame with its caption, as under a record's texture row.</summary>
    internal static StackPanel Framed(UIElement picture, string caption) => new()
    {
        Spacing = 4,
        Children =
        {
            new Border { Child = picture, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left }
                .Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreStageBrush"),
            new TextBlock { Text = caption, Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] }
        }
    };
}
