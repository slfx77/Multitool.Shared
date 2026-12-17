// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;
using Windows.Foundation;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>The game's whole picture at 16:9, for what it draws over the screen: a message box, a notification, a load screen or a book.</summary>
public sealed partial class GameFrame : UserControl
{
    private readonly Sheet _sheet = new();

    /// <summary>Creates an empty frame.</summary>
    public GameFrame()
    {
        (MaxWidth, VerticalAlignment, HorizontalContentAlignment) = (960, VerticalAlignment.Top, HorizontalAlignment.Stretch);
        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(255, 11, 11, 11)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Child = _sheet
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }

    /// <summary>Removes everything from the frame.</summary>
    public void Clear() => _sheet.Clear();

    /// <summary>Fills the frame with a picture.</summary>
    public void AddPicture(ImageSource picture) => _sheet.Add(new Image { Source = picture, Stretch = Stretch.UniformToFill }, new Place(1, double.PositiveInfinity, 1, 0, 0, VerticalAlignment.Stretch));

    /// <summary>Puts an element in the middle.</summary>
    /// <param name="element">The element. Its height is at most 92% of the frame's.</param>
    /// <param name="share">Its width as a share of the frame's.</param>
    /// <param name="maximum">Its greatest width.</param>
    /// <param name="ratio">Its height as a multiple of its width, or zero for the height it asks for.</param>
    public void AddCentered(FrameworkElement element, double share, double maximum, double ratio = 0) =>
        _sheet.Add(element, new Place(share, maximum, .92, ratio, 0, VerticalAlignment.Center));

    /// <summary>Writes text at the frame's left side, 4% in, as the game does.</summary>
    /// <param name="colors">The game's colors.</param>
    /// <param name="text">What the game writes.</param>
    /// <param name="edge">Top or Bottom.</param>
    /// <param name="inset">The distance from that edge as a share of the frame's height.</param>
    /// <param name="share">The text's greatest width as a share of the frame's.</param>
    /// <param name="shaded">Whether a dark shade lies behind the text.</param>
    public void AddText(GameTextColors colors, string text, VerticalAlignment edge, double inset, double share, bool shaded = false)
    {
        ArgumentNullException.ThrowIfNull(colors);
        FrameworkElement line = new GameTextLines(colors).Text(text);
        if (shaded)
        {
            line = new Border { Background = new SolidColorBrush(Color.FromArgb(168, 0, 0, 0)), Padding = new Thickness(12, 10, 12, 10), Child = line };
        }
        _sheet.Add(line, new Place(share, double.PositiveInfinity, 1 - inset, 0, inset, edge));
    }

    /// <summary>Where an element stands: shares of the frame's size, so it keeps its place when the frame's size changes.</summary>
    private readonly record struct Place(double Share, double Maximum, double Height, double Ratio, double Inset, VerticalAlignment Edge);

    private sealed partial class Sheet : Panel
    {
        private const double Ratio = 9d / 16;
        private const double SideShare = .04;
        private readonly Dictionary<UIElement, Place> _places = [];

        internal void Clear()
        {
            Children.Clear();
            _places.Clear();
        }

        internal void Add(FrameworkElement element, Place place)
        {
            _places[element] = place;
            Children.Add(element);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var frame = new Size(availableSize.Width, availableSize.Width * Ratio);
            foreach (var child in Children)
            {
                child.Measure(Room(_places[child], frame));
            }
            return frame;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (var child in Children)
            {
                var place = _places[child];
                var room = Room(place, finalSize);
                double height = place.Ratio > 0 || place.Edge == VerticalAlignment.Stretch ? room.Height : Math.Min(room.Height, child.DesiredSize.Height);
                var bounds = place.Edge switch
                {
                    VerticalAlignment.Top => new Rect(finalSize.Width * SideShare, finalSize.Height * place.Inset, child.DesiredSize.Width, height),
                    VerticalAlignment.Bottom => new Rect(finalSize.Width * SideShare, (finalSize.Height * (1 - place.Inset)) - height, child.DesiredSize.Width, height),
                    _ => new Rect((finalSize.Width - room.Width) / 2, (finalSize.Height - height) / 2, room.Width, height)
                };
                child.Arrange(bounds);
            }
            return finalSize;
        }

        private static Size Room(Place place, Size frame)
        {
            double width = Math.Min(frame.Width * place.Share, place.Maximum), height = frame.Height * place.Height;
            return new Size(width, place.Ratio > 0 ? Math.Min(height, width * place.Ratio) : height);
        }
    }
}
