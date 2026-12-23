// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The minimap beside the bytes: the whole source as one strip of region color bands, a frame over the visible
///     rows, a zoom slider from 1x to 10x, and a press or drag on the strip to scroll there.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT Raw View (the minimap panel of HexViewerControl.xaml and HexMinimapRenderer): a caption, the
///         zoom row (1x label, slider, 10x label), and a well holding a scroll viewer over a canvas 8 px narrower and
///         shorter than the well, so the well shows beside and under the strip. The bands come from Core's
///         <see cref="HexMinimapSampler.Sample" />, one sample per pixel row merged into bands of one color, each the
///         palette's mark color for its region (<see cref="HexViewPalette.RegionMark" />) or the track where no region
///         is. The frame has BMT's two lines, the palette's outer edge and the surface-colored inner edge, so it shows
///         over a band of either color, with the palette's translucent fill (none under High Contrast); it is at least
///         12 px tall and centered on the visible rows. Zoomed in, the scroll viewer follows the frame, except during a
///         drag, where moving the strip under the pointer would carry the drag on by itself.
///     </para>
///     <para>
///         A press beside the frame centers the view on the pointer; a press on the frame keeps the pointer's distance
///         from its center for the drag (<see cref="HexMinimapDrag" />). Hovering a band shows its region's label as a
///         tooltip, which BMT never showed. The band rectangles are reused between redraws and drawn again only when
///         the source, its regions, the palette, the zoom or the size changed; their count is bounded by the canvas's
///         pixel rows.
///     </para>
///     <para>
///         Every member may be called before <see cref="Initialize" />; nothing is drawn until the theme is known. Use
///         on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexMinimap : UserControl
{
    /// <summary>
    ///     The well left beside and under the strip: BMT drew it 8 px narrower and shorter than its well.
    /// </summary>
    private const double WellInset = 8;

    /// <summary>
    ///     The band rectangles in canvas order; they follow the frame, which is the canvas's first child.
    /// </summary>
    private readonly List<Rectangle> _bands = [];

    private readonly Canvas _canvas = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly TextBlock _caption = new();
    private readonly HexMinimapDrag _drag = new();

    private readonly Border _frame = new()
    {
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(2),
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed
    };

    private readonly Border _frameInner = new()
    {
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(1)
    };

    private readonly ScrollViewer _scroller = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalScrollMode = ScrollMode.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private readonly Border _well = new();

    private readonly Slider _zoom = new()
    {
        Minimum = HexMinimapSampler.MinimumZoom,
        Maximum = HexMinimapSampler.MaximumZoom,
        Value = HexMinimapSampler.MinimumZoom,
        StepFrequency = 1,
        SnapsTo = SliderSnapsTo.StepValues,
        TickPlacement = TickPlacement.None,
        IsThumbToolTipEnabled = false,
        Height = 32,
        Margin = new Thickness(4, 0, 4, 0),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _zoomLabel = new();
    private readonly TextBlock _zoomMin = new();
    private (long Length, HexRegionSet Regions, HexViewPalette Palette, double Width, double Height)? _drawn;
    private long? _lastRow;
    private long _length;
    private HexRegionSet _regions = HexRegionSet.Empty;
    private HexViewTheme? _theme;
    private HexRegion? _tipRegion;
    private long _topRow;
    private HexMinimapViewport? _viewport;
    private int _visibleRows = HexNavigator.DefaultVisibleRows;

    /// <summary>Builds the panel with an empty strip; it is named and colored by <see cref="Initialize" />.</summary>
    public HexMinimap(bool document)
    {
        var resources = Application.Current.Resources;
        if (document)
        {
            _zoom.Height = 26;
        }
        _caption.Style = (Style)resources[HexViewThemeRules.CaptionTextStyleKey];
        _zoomMin.Style = (Style)resources[HexViewThemeRules.ZoomLabelTextStyleKey];
        _zoomLabel.Style = (Style)resources[HexViewThemeRules.ZoomLabelTextStyleKey];
        _zoomMin.HorizontalAlignment = HorizontalAlignment.Center;
        _zoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _well.Style = (Style)resources[HexViewThemeRules.WellBorderStyleKey];
        _frame.Child = _frameInner;
        Canvas.SetZIndex(_frame, 1);
        _canvas.Children.Add(_frame);
        _scroller.Content = _canvas;
        _well.Child = _scroller;
        if (document)
        {
            // Keep the strip the height of the bytes. Move the same slider into the legend.
            _well.Margin = new Thickness(0);
            _frame.CornerRadius = _frameInner.CornerRadius = new CornerRadius(0);
            _frame.BorderThickness = new Thickness(1);
            _frameInner.BorderThickness = new Thickness(0);
            _caption.VerticalAlignment = VerticalAlignment.Center;
            _caption.FontSize = 12;
            _zoom.Width = 96;
            _zoomLabel.FontSize = 12;
            _zoomLabel.MinWidth = 24;
            // In a row the caption, the slider and the level stand apart by the row's spacing alone.
            _zoom.Margin = new Thickness(0);
            ZoomCommands = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { _caption, _zoom, _zoomLabel }
            };
            Content = _well;
        }
        else
        {
            Content = CreatePreviewPanel(resources);
        }
        IsTabStop = false;
        _well.SizeChanged += (_, _) => Redraw();
        _zoom.ValueChanged += (_, _) => Redraw();
        _canvas.PointerPressed += OnPointerPressed;
        _canvas.PointerMoved += OnPointerMoved;
        _canvas.PointerReleased += OnPointerReleased;
        _canvas.PointerCanceled += (_, _) => EndDrag(null);
        _canvas.PointerCaptureLost += (_, _) => EndDrag(null);
    }

    /// <summary>The document legend hosts this group. Asset previews keep the controls above the strip.</summary>
    internal FrameworkElement? ZoomCommands { get; }

    private Border CreatePreviewPanel(ResourceDictionary resources)
    {
        var zoomRow = new Grid { Height = 32, Margin = new Thickness(4, 0, 4, 8) };
        zoomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        zoomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        zoomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        Grid.SetColumn(_zoom, 1);
        Grid.SetColumn(_zoomLabel, 2);
        zoomRow.Children.Add(_zoomMin);
        zoomRow.Children.Add(_zoom);
        zoomRow.Children.Add(_zoomLabel);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(zoomRow, 1);
        Grid.SetRow(_well, 2);
        layout.Children.Add(_caption);
        layout.Children.Add(zoomRow);
        layout.Children.Add(_well);
        return new Border { Style = (Style)resources[HexViewThemeRules.SurfaceBorderStyleKey], Child = layout };
    }

    /// <summary>
    ///     Raised when a press or drag on the strip asks for a top row (HexMinimapSampler.RowAt with the grab offset).
    /// </summary>
    public event EventHandler<long>? RowRequested;

    /// <summary>
    ///     Names the strip and the zoom slider under the host's prefix, binds the captions and takes the theme, once.
    /// </summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="theme">The view's theme, borrowed; it gives the band and frame brushes.</param>
    /// <exception cref="ArgumentNullException">The localization owner or the theme is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The minimap was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix, HexViewTheme theme)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(theme);
        if (_theme is not null)
        {
            throw new InvalidOperationException("The minimap is already initialized.");
        }

        _theme = theme;
        HexViewStrings.Identify(localization, _scroller, automationPrefix, "Minimap", "HexView.Minimap", false);
        HexViewStrings.Identify(localization, _zoom, automationPrefix, "MinimapZoom", "HexView.MinimapZoom", false);
        HexViewStrings.Bind(localization, _caption, TextBlock.TextProperty, "HexView.Minimap");
        if (ZoomCommands is null)
        {
            HexViewStrings.Bind(localization, _zoomMin, TextBlock.TextProperty, "HexView.ZoomMin");
            HexViewStrings.Bind(localization, _zoomLabel, TextBlock.TextProperty, "HexView.ZoomMax");
        }
        else
        {
            void ShowFactor() => HexViewStrings.Bind(localization, _zoomLabel, TextBlock.TextProperty, "HexView.MinimapFactor", Math.Round(_zoom.Value));
            ShowFactor();
            _zoom.ValueChanged += (_, _) => ShowFactor();
        }
        PaintFrame();
        Redraw();
    }

    /// <summary>Shows a source's length and regions; the zoom stays.</summary>
    /// <param name="length">The source's exact length.</param>
    /// <param name="regions">The source's regions; <see cref="HexRegionSet.Empty" /> draws one track band.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    /// <exception cref="ArgumentNullException">The regions are null.</exception>
    public void SetSource(long length, HexRegionSet regions)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentNullException.ThrowIfNull(regions);
        _length = length;
        _regions = regions;
        ForgetToolTip();
        Redraw();
    }

    /// <summary>Moves the frame over the view's visible rows.</summary>
    /// <param name="topRow">The view's top row.</param>
    /// <param name="visibleRows">The rows the view shows.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is negative.</exception>
    public void SetViewport(long topRow, int visibleRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(topRow);
        ArgumentOutOfRangeException.ThrowIfNegative(visibleRows);
        _topRow = topRow;
        _visibleRows = visibleRows;
        UpdateViewport();
    }

    /// <summary>Draws the strip and the frame again in the theme's new palette.</summary>
    public void ApplyTheme()
    {
        PaintFrame();
        Redraw();
    }

    /// <summary>Empties the strip and hides the frame; a drag in progress ends. The zoom stays.</summary>
    public void Clear()
    {
        _drag.End();
        _lastRow = null;
        _canvas.ReleasePointerCaptures();
        _length = 0;
        _regions = HexRegionSet.Empty;
        _topRow = 0;
        ForgetToolTip();
        RemoveBands(0);
        _drawn = null;
        _viewport = null;
        _frame.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    ///     Sizes the canvas for the well and the zoom, samples the bands again when anything they show changed, and
    ///     places the frame.
    /// </summary>
    private void Redraw()
    {
        if (_theme is not { } theme)
        {
            return;
        }

        double inset = ZoomCommands is null ? WellInset : 0;
        var width = HexMinimapSampler.CanvasWidth(_well.ActualWidth - inset);
        var height = HexMinimapSampler.CanvasHeight(_well.ActualHeight - inset, _zoom.Value);
        var strip = (Length: _length, Regions: _regions, Palette: theme.Palette, Width: width, Height: height);
        if (!Nullable.Equals(_drawn, strip))
        {
            _canvas.Width = width;
            _canvas.Height = height;
            DrawBands(HexMinimapSampler.Sample(_regions, theme.Palette, _length, height), width, theme);
            _drawn = strip;
        }

        UpdateViewport();
    }

    /// <summary>
    ///     Sets the band rectangles, reusing the ones drawn before and removing the ones no longer needed.
    /// </summary>
    /// <param name="bands">The sampled bands, top to bottom.</param>
    /// <param name="width">The canvas width.</param>
    /// <param name="theme">The view's theme.</param>
    private void DrawBands(IReadOnlyList<HexMinimapBand> bands, double width, HexViewTheme theme)
    {
        for (var index = 0; index < bands.Count; index++)
        {
            var band = bands[index];
            Rectangle shape;
            if (index < _bands.Count)
            {
                shape = _bands[index];
            }
            else
            {
                shape = new Rectangle { IsHitTestVisible = false };
                _bands.Add(shape);
                _canvas.Children.Add(shape);
            }

            shape.Width = width;
            shape.Height = Math.Max(1, band.Height);
            shape.Fill = theme.Brush(band.Color);
            Canvas.SetTop(shape, band.Top);
        }

        RemoveBands(bands.Count);
    }

    /// <summary>Removes band rectangles from the end until a count is left; the frame stays.</summary>
    /// <param name="keep">The bands to keep.</param>
    private void RemoveBands(int keep)
    {
        while (_bands.Count > keep)
        {
            _bands.RemoveAt(_bands.Count - 1);
            _canvas.Children.RemoveAt(_canvas.Children.Count - 1);
        }
    }

    /// <summary>
    ///     Places the frame over the visible rows, or hides it; zoomed in, scrolls the strip to keep it in view.
    /// </summary>
    private void UpdateViewport()
    {
        var canvasHeight = _canvas.Height;
        _viewport = HexMinimapSampler.Viewport(_length, _topRow, _visibleRows, _canvas.Width, canvasHeight);
        if (_viewport is not { } frame)
        {
            _frame.Visibility = Visibility.Collapsed;
            return;
        }

        _frame.Width = frame.Width;
        _frame.Height = frame.Height;
        Canvas.SetLeft(_frame, frame.Left);
        Canvas.SetTop(_frame, frame.Top);
        _frame.Visibility = Visibility.Visible;
        if (!_drag.IsDragging &&
            HexMinimapSampler.ZoomScrollOffset(frame, canvasHeight, _scroller.ViewportHeight, _zoom.Value) is
            { } offset)
        {
            _ = _scroller.ChangeView(null, offset, null, true);
        }
    }

    /// <summary>Colors the frame's two lines and its fill from the palette.</summary>
    private void PaintFrame()
    {
        if (_theme is not { } theme)
        {
            return;
        }

        var palette = theme.Palette;
        _frame.BorderBrush = theme.Brush(palette.ViewportEdge);
        _frame.Background = palette.Colors.ViewportFill is { } fill ? theme.Brush(fill) : null;
        _frameInner.BorderBrush = theme.Brush(palette.ViewportInnerEdge);
    }

    /// <summary>A left press on the strip starts a drag and asks for its row at once.</summary>
    private void OnPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_canvas);
        if (_length == 0 || !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _ = _canvas.CapturePointer(args.Pointer);
        _drag.Begin(point.Position.Y, _viewport);
        _lastRow = null;
        RequestRow(point.Position.Y);
        args.Handled = true;
    }

    /// <summary>
    ///     During a drag asks for the pointer's row; otherwise shows the label of the band under the pointer.
    /// </summary>
    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        var y = args.GetCurrentPoint(_canvas).Position.Y;
        if (_drag.IsDragging)
        {
            RequestRow(y);
            args.Handled = true;
            return;
        }

        ShowRegionTip(y);
    }

    /// <summary>Releasing the button ends the drag.</summary>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs args)
    {
        if (_drag.IsDragging)
        {
            EndDrag(args.Pointer);
            args.Handled = true;
        }
    }

    /// <summary>Ends a drag, releases the pointer and lets the zoomed strip follow the frame again.</summary>
    /// <param name="pointer">The pointer to release, or null when the capture is already gone.</param>
    private void EndDrag(Pointer? pointer)
    {
        if (!_drag.IsDragging)
        {
            return;
        }

        _drag.End();
        _lastRow = null;
        if (pointer is not null)
        {
            _canvas.ReleasePointerCapture(pointer);
        }

        UpdateViewport();
    }

    /// <summary>Asks the view for the drag's row at a height, once per row.</summary>
    /// <param name="y">The pointer's height on the canvas.</param>
    private void RequestRow(double y)
    {
        if (_drag.RowAt(y, _canvas.Height, HexRowLayout.RowCountFor(_length), _visibleRows) is not { } row ||
            row == _lastRow)
        {
            return;
        }

        _lastRow = row;
        RowRequested?.Invoke(this, row);
    }

    /// <summary>
    ///     Shows the label of the region whose band is under the pointer as the strip's tooltip; none over the track.
    /// </summary>
    /// <param name="y">The pointer's height on the canvas.</param>
    private void ShowRegionTip(double y)
    {
        var region = HexMinimapSampler.RegionAt(_regions, _length, _canvas.Height, y);
        if (ReferenceEquals(region, _tipRegion))
        {
            return;
        }

        _tipRegion = region;
        ToolTipService.SetToolTip(_canvas, region?.Label);
    }

    /// <summary>Removes the band tooltip.</summary>
    private void ForgetToolTip()
    {
        _tipRegion = null;
        ToolTipService.SetToolTip(_canvas, null);
    }
}
