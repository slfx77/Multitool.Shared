// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Diagrams;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Diagrams;

/// <summary>Boxes and the lines between them, to scroll, zoom and choose from.</summary>
/// <remarks>Every diagram keeps its own place, zoom and chosen node while the view lives.</remarks>
public sealed partial class DiagramView : UserControl
{
    private const double Least = .1, Most = 4, Step = .1, FocusEdge = 42;
    private const int LinkLayer = 1, NodeLayer = 2, FrameLayer = 100_000;

    private readonly LocalizationController _localization;
    private readonly string _automationPrefix;
    private readonly Canvas _canvas = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly ScrollViewer _scroll;
    private const uint ChosenOnColors = 0x045C8AFF;
    private readonly Border _frame = new() { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(5), IsHitTestVisible = false };
    private readonly Dictionary<string, (string? Selected, double Zoom, double X, double Y)> _places = [];
    private DiagramDocument? _diagram;
    private string? _id;
    private Point? _drag;
    private (double X, double Y) _dragFrom;

    /// <summary>Creates an empty view.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public DiagramView(LocalizationController localization, string automationPrefix = "Diagram")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _automationPrefix = automationPrefix;
        _frame.Paint(Border.BorderBrushProperty, "ExploreAccentBrush");
        // A press between the boxes moves the diagram.
        _canvas.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _canvas.PointerPressed += Press;
        _canvas.PointerMoved += Drag;
        _canvas.PointerReleased += (_, args) => _canvas.ReleasePointerCapture(args.Pointer);
        _canvas.PointerCaptureLost += (_, _) => _drag = null;
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            ZoomMode = ZoomMode.Enabled,
            MinZoomFactor = (float)Least,
            MaxZoomFactor = (float)Most,
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top
        };
        _scroll.ViewChanged += (_, _) => ZoomChanged?.Invoke(this, EventArgs.Empty);
        localization.BindShared(_scroll, AutomationProperties.NameProperty, "Diagram.Name");
        AutomationProperties.SetAutomationId(_scroll, automationPrefix + ".Canvas");
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _scroll;
    }

    /// <summary>Draws the inside of a node in place of the view, for example a table its author laid out. It returns null for the usual look.</summary>
    public Func<DiagramNode, FrameworkElement?>? NodeContent { get; set; }

    /// <summary>Whether the author's colors are shown. <see cref="Redraw" /> applies a change.</summary>
    public bool ShowsOriginalColors { get; set; }

    /// <summary>The smallest scale a diagram opens at; a smaller diagram opens as wide as the view, at most at its own size.</summary>
    public double OpeningZoom { get; init; } = .6;

    /// <summary>The scale; 1 is the diagram's own size.</summary>
    public double Zoom => _scroll.ZoomFactor;

    /// <summary>The open diagram, or null.</summary>
    public DiagramDocument? Diagram => _diagram;

    /// <summary>The chosen node, or null.</summary>
    public DiagramNode? Selected { get; private set; }

    /// <summary>Raised when the person chooses a node.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Raised when the scale or the place changed.</summary>
    public event EventHandler? ZoomChanged;

    /// <summary>Opens a diagram.</summary>
    /// <param name="id">The diagram's stable identity, under which its place is kept.</param>
    /// <param name="diagram">The diagram.</param>
    /// <param name="selected">The node to choose when the diagram opens for the first time, or null for the first one that isn't an area.</param>
    public void Show(string id, DiagramDocument diagram, string? selected = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(diagram);
        Keep();
        (_id, _diagram) = (id, diagram);
        bool known = _places.TryGetValue(id, out var place);
        Draw(known ? place.Selected : selected);
        AfterLayout(() =>
        {
            if (_id != id)
            {
                return;
            }
            if (known)
            {
                _scroll.ChangeView(place.X, place.Y, (float)place.Zoom, true);
            }
            else
            {
                Open();
            }
        });
    }

    /// <summary>Empties the view.</summary>
    public void Clear()
    {
        Keep();
        (_id, _diagram, Selected) = (null, null, null);
        _canvas.Children.Clear();
        (_canvas.Width, _canvas.Height) = (0, 0);
    }

    /// <summary>Draws the diagram again at the same place, after <see cref="ShowsOriginalColors" /> or <see cref="NodeContent" /> changed.</summary>
    public void Redraw()
    {
        if (_diagram is not null)
        {
            Draw(Selected?.Id);
        }
    }

    /// <summary>Carries out one of a <see cref="ZoomBar" />'s commands.</summary>
    public void Apply(MapZoom zoom)
    {
        if (_diagram is null)
        {
            return;
        }
        if (zoom == MapZoom.Fit)
        {
            _scroll.ChangeView(0, 0, (float)Fit(_diagram.Width, _diagram.Height, 0, 1), true);
        }
        else
        {
            ScaleTo(zoom switch { MapZoom.Out => Zoom - Step, MapZoom.In => Zoom + Step, _ => 1 });
        }
    }

    /// <summary>Shows the chosen node as large as the view allows.</summary>
    public void FocusSelected()
    {
        if (Selected is not { } node)
        {
            return;
        }
        Center(node, Fit(node.Width, node.Height, FocusEdge, 2));
    }

    /// <summary>Chooses a node and brings it to the middle.</summary>
    /// <returns>False when the diagram has no such node.</returns>
    public bool ShowNode(string id)
    {
        if (_diagram?.Nodes.FirstOrDefault(node => node.Id == id) is not { } node)
        {
            return false;
        }
        Choose(node);
        Center(node, Zoom);
        return true;
    }

    private void Keep()
    {
        if (_id is { } id)
        {
            _places[id] = (Selected?.Id, Zoom, _scroll.HorizontalOffset, _scroll.VerticalOffset);
        }
    }

    private void Open()
    {
        if (_diagram is not { } diagram)
        {
            return;
        }
        double zoom = Math.Clamp(_scroll.ViewportWidth / diagram.Width, OpeningZoom, Math.Max(1, OpeningZoom));
        double x = 0, y = 0;
        if (Selected is { } node)
        {
            if ((node.X + node.Width) * zoom > _scroll.ViewportWidth)
            {
                x = (node.X + node.Width / 2) * zoom - _scroll.ViewportWidth / 2;
            }
            if ((node.Y + node.Height) * zoom > _scroll.ViewportHeight)
            {
                y = node.Y * zoom - FocusEdge;
            }
        }
        _scroll.ChangeView(Math.Max(0, x), Math.Max(0, y), (float)zoom, true);
    }

    // The scroll viewer takes a place only once the canvas has its new size.
    private void AfterLayout(Action action)
    {
        if (_scroll.ViewportWidth > 0)
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => action());
            return;
        }
        _scroll.SizeChanged += Once;

        void Once(object sender, SizeChangedEventArgs args)
        {
            _scroll.SizeChanged -= Once;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => action());
        }
    }

    private double Fit(double width, double height, double edge, double most) =>
        Math.Clamp(Math.Min((_scroll.ViewportWidth - edge) / Math.Max(1, width), (_scroll.ViewportHeight - edge) / Math.Max(1, height)), Least, most);

    private void ScaleTo(double zoom)
    {
        zoom = Math.Clamp(zoom, Least, Most);
        // The middle of the view stays where it is.
        double x = (_scroll.HorizontalOffset + _scroll.ViewportWidth / 2) / Zoom, y = (_scroll.VerticalOffset + _scroll.ViewportHeight / 2) / Zoom;
        _scroll.ChangeView(Math.Max(0, x * zoom - _scroll.ViewportWidth / 2), Math.Max(0, y * zoom - _scroll.ViewportHeight / 2), (float)zoom, true);
    }

    private void Center(DiagramNode node, double zoom) => _scroll.ChangeView(
        Math.Max(0, (node.X + node.Width / 2) * zoom - _scroll.ViewportWidth / 2), Math.Max(0, (node.Y + node.Height / 2) * zoom - _scroll.ViewportHeight / 2), (float)zoom, true);

    private void Press(object sender, PointerRoutedEventArgs args)
    {
        // Touch and pen already scroll by themselves.
        if (args.Pointer.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Mouse || !args.GetCurrentPoint(_scroll).Properties.IsLeftButtonPressed)
        {
            return;
        }
        if (!_canvas.CapturePointer(args.Pointer))
        {
            return;
        }
        _drag = args.GetCurrentPoint(_scroll).Position;
        _dragFrom = (_scroll.HorizontalOffset, _scroll.VerticalOffset);
    }

    private void Drag(object sender, PointerRoutedEventArgs args)
    {
        if (_drag is not { } start)
        {
            return;
        }
        var now = args.GetCurrentPoint(_scroll).Position;
        _scroll.ChangeView(_dragFrom.X + start.X - now.X, _dragFrom.Y + start.Y - now.Y, null, true);
    }

    private void Choose(DiagramNode node)
    {
        if (Selected?.Id == node.Id)
        {
            return;
        }
        Selected = node;
        Frame();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Frame()
    {
        if (_frame.Parent is Canvas)
        {
            _canvas.Children.Remove(_frame);
        }
        if (Selected is not { } node)
        {
            return;
        }
        // The accent is too light on an author's colors.
        if (ShowsOriginalColors)
        {
            _frame.BorderBrush = DiagramNodeBox.Brush(ChosenOnColors);
        }
        else
        {
            _frame.Paint(Border.BorderBrushProperty, "ExploreAccentBrush");
        }
        const double edge = 3;
        (_frame.Width, _frame.Height) = (node.Width + 2 * edge, node.Height + 2 * edge);
        Canvas.SetLeft(_frame, node.X - edge);
        Canvas.SetTop(_frame, node.Y - edge);
        Canvas.SetZIndex(_frame, FrameLayer);
        _canvas.Children.Add(_frame);
    }

    private void Draw(string? selected)
    {
        if (_diagram is not { } diagram)
        {
            return;
        }
        _canvas.Children.Clear();
        (_canvas.Width, _canvas.Height) = (diagram.Width, diagram.Height);
        // With the author's colors or tables, the author's stack and bends are kept as well.
        bool authored = ShowsOriginalColors || NodeContent is not null;
        var corners = authored ? [.. diagram.Links.Select(static link => link.Points)] : DiagramRoutes.Join(diagram.Links);
        for (int i = 0; i < diagram.Links.Count; i++)
        {
            DrawLink(diagram.Links[i], corners[i]);
        }
        foreach (var node in diagram.Nodes)
        {
            var box = new Button
            {
                Width = node.Width,
                Height = node.Height,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                Background = null,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = Inside(node)
            };
            AutomationProperties.SetName(box, string.Join(", ", new[] { node.Title, node.Text }.Where(static part => !string.IsNullOrWhiteSpace(part))));
            AutomationProperties.SetAutomationId(box, $"{_automationPrefix}.Node.{node.Id}");
            ToolTipService.SetToolTip(box, node.Title);
            box.Click += (_, _) => Choose(node);
            Canvas.SetLeft(box, node.X);
            Canvas.SetTop(box, node.Y);
            Canvas.SetZIndex(box, node.Kind == DiagramNodeKind.Area ? 0 : authored ? NodeLayer + node.Order : NodeLayer);
            _canvas.Children.Add(box);
        }
        Selected = diagram.Nodes.FirstOrDefault(node => node.Id == selected) ?? diagram.Nodes.FirstOrDefault(static node => node.Kind != DiagramNodeKind.Area) ?? diagram.Nodes.FirstOrDefault();
        Frame();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DrawLink(DiagramLink link, IReadOnlyList<DiagramPoint> corners)
    {
        if (corners.Count == 0)
        {
            return;
        }
        var line = new Polyline { StrokeThickness = link.Thickness, IsHitTestVisible = false };
        foreach (var (x, y) in corners)
        {
            line.Points.Add(new Point(x, y));
        }
        if (ShowsOriginalColors && link.Colors?.Line is { } color)
        {
            line.Stroke = DiagramNodeBox.Brush(color);
        }
        else
        {
            line.Paint(Shape.StrokeProperty, "ExploreLinkLineBrush");
        }
        Canvas.SetZIndex(line, LinkLayer);
        _canvas.Children.Add(line);
        if (string.IsNullOrEmpty(link.Label))
        {
            return;
        }
        var words = new TextBlock { Text = link.Label, FontSize = 12, IsHitTestVisible = false };
        words.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        var middle = corners[corners.Count / 2];
        Canvas.SetLeft(words, middle.X);
        Canvas.SetTop(words, middle.Y - 20);
        Canvas.SetZIndex(words, LinkLayer);
        _canvas.Children.Add(words);
    }

    private Grid Inside(DiagramNode node)
    {
        var veil = new Border { Opacity = 0, IsHitTestVisible = false };
        veil.Paint(Border.BackgroundProperty, "ExploreSelectionBrush");
        var inside = new Grid { Children = { NodeContent?.Invoke(node) ?? DiagramNodeBox.Create(node, ShowsOriginalColors ? node.Colors : null, _localization), veil } };
        inside.PointerEntered += (_, _) => veil.Opacity = 1;
        inside.PointerExited += (_, _) => veil.Opacity = 0;
        return inside;
    }
}
