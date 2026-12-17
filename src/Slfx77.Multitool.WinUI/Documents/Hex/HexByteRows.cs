// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.Foundation;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The full document's bytes: column titles, then rows of offset, bytes and text. Bytes are chosen by pointer,
///     and every chosen byte has a box in both columns.
/// </summary>
internal sealed class HexByteRows : HexRows
{
    private const double RowHeight = 23;
    private const double TextSize = 13;

    /// <summary>Consolas sits low in a tall line; this puts the digits in the middle of the row and of their boxes.</summary>
    private const double TextLift = 4;

    /// <summary>In thousandths of the text size: sixteen bytes take 339 px.</summary>
    private const int LetterSpacing = -6;

    private const double OffsetInset = 2;
    private const double OffsetGap = 21;
    private const double TextGap = 12.5;
    private const double TextBoxHeight = 17;

    private readonly TextBlock _ascii = Column();
    private readonly TextBlock _asciiTitle = Column();
    private readonly Microsoft.UI.Xaml.Shapes.Path _boxes = new() { StrokeThickness = 1, IsHitTestVisible = false };
    private readonly Grid _columns = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly MenuFlyoutItem _copyHex = new();
    private readonly MenuFlyoutItem _copyText = new();
    private readonly double _digit;
    private readonly TextBlock _hex = Column();
    private readonly TextBlock _hexTitle = Column();
    private readonly Border _hover = new()
    {
        Height = RowHeight,
        VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed
    };

    private readonly TextBlock _offsets = Column();
    private readonly TextBlock _offsetTitle = Column();
    private readonly HexSideScrollBar _sideScroll = new();
    private readonly HexColumnsViewport _viewport;
    private int _bytes;
    private (long Start, long End) _chosen;
    private readonly SolidColorBrush _chosenText;
    private bool _dragging;
    private int _offsetDigits = HexRowLayout.NarrowOffsetDigits;
    private HexViewTheme? _theme;
    private long _top;

    public HexByteRows()
    {
        _digit = DigitWidth();
        _chosenText = ThemeBrush.Create(this, "ExploreByteSelectionTextBrush");
        _columns.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });
        _columns.RowDefinitions.Add(new RowDefinition());
        for (int column = 0; column < 3; column++)
        {
            _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        _hexTitle.Text = HexRowLayout.HexCells([.. Enumerable.Range(0, HexRowLayout.BytesPerRow).Select(static value => (byte)value)]);
        _hover.Paint(Border.BackgroundProperty, "ExploreBarBrush");
        _boxes.Paint(Shape.FillProperty, "ExploreByteSelectionBrush").Paint(Shape.StrokeProperty, "ExploreByteSelectionBorderBrush");
        foreach (var part in new FrameworkElement[] { _hover, _boxes })
        {
            Grid.SetRow(part, 1);
            Grid.SetColumnSpan(part, 3);
            _columns.Children.Add(part);
        }

        TextBlock[] titles = [_offsetTitle, _hexTitle, _asciiTitle], columns = [_offsets, _hex, _ascii];
        for (int column = 0; column < columns.Length; column++)
        {
            titles[column].Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
            foreach (var part in new[] { titles[column], columns[column] })
            {
                Grid.SetColumn(part, column);
                _columns.Children.Add(part);
            }

            Grid.SetRow(columns[column], 1);
        }

        _offsets.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        _offsets.Margin = _offsetTitle.Margin = new Thickness(OffsetInset, 0, 0, 0);
        _viewport = new HexColumnsViewport(_columns);
        // The text column ends before the scroll bar, so the area needs no inset on that side.
        var area = new Border { Padding = new Thickness(12, 0, 0, 0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Child = _viewport };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_sideScroll, 1);
        layout.Children.Add(area);
        layout.Children.Add(_sideScroll);
        Content = layout;
        IsTabStop = false;
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.IBeam);
        ArrangeColumns();

        _viewport.SizeChanged += (_, args) =>
        {
            if (Visibility == Visibility.Visible && args.NewSize.Height > RowHeight)
            {
                SetVisibleRows(HexNavigator.VisibleRowsFor(args.NewSize.Height - RowHeight, RowHeight));
            }
        };
        _viewport.ExtentChanged += (_, _) => ShowSideScroll();
        _sideScroll.ScrollRequested += (_, offset) => _viewport.Offset = offset;
        area.PointerPressed += OnPointerPressed;
        area.PointerMoved += OnPointerMoved;
        area.PointerReleased += (_, args) => area.ReleasePointerCapture(args.Pointer);
        area.PointerCaptureLost += (_, _) => _dragging = false;
        area.PointerExited += (_, _) => _hover.Visibility = Visibility.Collapsed;
        area.ContextFlyout = Menu();
        area.ContextRequested += OnContextRequested;
    }

    /// <summary>The last row may be cut, as in any scrolled list.</summary>
    public override int PartialRows => 1;

    public override bool TintsText => true;

    /// <summary>Raised with a byte the pointer chose, and whether the choice grows to it.</summary>
    public event EventHandler<(long Offset, bool Extends)>? ByteChosen;

    /// <summary>Raised by the copy commands of the menu: true for the text, false for the hex digits.</summary>
    public event EventHandler<bool>? CopyRequested;

    public override void Initialize(LocalizationController localization, string automationPrefix, HexViewTheme theme)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(theme);
        if (_theme is not null)
        {
            throw new InvalidOperationException("The byte rows are already initialized.");
        }

        _theme = theme;
        HexViewStrings.Identify(localization, _offsets, automationPrefix, "Offsets", "HexView.OffsetColumn", false);
        HexViewStrings.Identify(localization, _hex, automationPrefix, "HexColumn", "AssetContent.Hex", false);
        HexViewStrings.Identify(localization, _ascii, automationPrefix, "AsciiColumn", "AssetContent.Text", false);
        HexViewStrings.Identify(localization, _copyHex, automationPrefix, "HexColumn.Copy", "HexView.CopyHex", false);
        HexViewStrings.Identify(localization, _copyText, automationPrefix, "AsciiColumn.Copy", "HexView.CopyText", false);
        HexViewStrings.Bind(localization, _offsetTitle, TextBlock.TextProperty, "HexView.OffsetColumn");
        HexViewStrings.Bind(localization, _asciiTitle, TextBlock.TextProperty, "AssetContent.Text");
        HexViewStrings.Bind(localization, _copyHex, MenuFlyoutItem.TextProperty, "HexView.CopyHex");
        HexViewStrings.Bind(localization, _copyText, MenuFlyoutItem.TextProperty, "HexView.CopyText");
        _sideScroll.Initialize(localization, automationPrefix);
    }

    public override void ShowAscii(bool visible)
    {
        _ascii.Visibility = _asciiTitle.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ShowBoxes();
    }

    public override void Show(string offsetColumn, IReadOnlyList<HexRun> hexRuns, IReadOnlyList<HexRun> asciiRuns)
    {
        ArgumentNullException.ThrowIfNull(offsetColumn);
        ArgumentNullException.ThrowIfNull(hexRuns);
        ArgumentNullException.ThrowIfNull(asciiRuns);
        _offsets.Text = offsetColumn;
        int lineEnd = offsetColumn.IndexOf('\n', StringComparison.Ordinal), digits = lineEnd < 0 ? offsetColumn.Length : lineEnd;
        if (digits > 0 && digits != _offsetDigits)
        {
            _offsetDigits = digits;
            ArrangeColumns();
        }

        _top = hexRuns.Count > 0 ? hexRuns[0].Start : 0;
        _bytes = hexRuns.Sum(static run => run.ByteCount);
        var chosen = hexRuns.FirstOrDefault(static run => run.IsHighlight);
        _chosen = chosen is null ? default : (chosen.Start, chosen.Start + chosen.ByteCount);
        Fill(_hex, hexRuns);
        Fill(_ascii, asciiRuns);
        ShowBoxes();
    }

    public override void Clear()
    {
        _offsets.Text = string.Empty;
        _hex.Inlines.Clear();
        _ascii.Inlines.Clear();
        (_top, _bytes, _chosen) = (0, 0, default);
        ShowBoxes();
    }

    /// <summary>The view copies the chosen bytes itself: they may reach beyond the rows shown.</summary>
    public override bool CopySelection()
    {
        CopyRequested?.Invoke(this, false);
        return true;
    }

    public override bool IsColumn(object? element) => ReferenceEquals(element, _hex) || ReferenceEquals(element, _ascii);

    public override bool ScrollSideways(int delta)
    {
        if (_viewport.MaximumOffset <= 0)
        {
            return false;
        }

        _viewport.Offset = HexSideScroll.WheelOffset(_viewport.Offset, delta, _viewport.MaximumOffset);
        _sideScroll.SetValue(_viewport.Offset);
        return true;
    }

    public override void ShowBytes(long offset, int length)
    {
        if (Visibility != Visibility.Visible || _viewport.MaximumOffset <= 0)
        {
            return;
        }

        var (first, last) = HexSideScroll.RowBytes(offset, length);
        _viewport.Offset = HexSideScroll.OffsetToShowBytes(first, last, HexLeft, TextLeft, _digit, _viewport.Offset,
            _viewport.ViewportWidth, _viewport.MaximumOffset, ShowsText);
        _sideScroll.SetValue(_viewport.Offset);
    }

    private double HexLeft => OffsetInset + (_offsetDigits * _digit) + OffsetGap;

    private double HexWidth => HexRowLayout.BytesPerRow * HexRowLayout.CellWidth * _digit;

    private double TextLeft => HexLeft + HexWidth + TextGap;

    private bool ShowsText => _ascii.Visibility == Visibility.Visible;

    private static TextBlock Column() => new()
    {
        FontFamily = new FontFamily("Consolas"),
        FontSize = TextSize,
        LineHeight = RowHeight,
        CharacterSpacing = LetterSpacing,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextWrapping = TextWrapping.NoWrap,
        RenderTransform = new TranslateTransform { Y = -TextLift },
        VerticalAlignment = VerticalAlignment.Top,
        IsTextSelectionEnabled = false,
        HighContrastAdjustment = ElementHighContrastAdjustment.None
    };

    private static double DigitWidth()
    {
        const int digits = 100;
        var probe = Column();
        probe.Text = new string('0', digits);
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width / digits;
    }

    private void ArrangeColumns()
    {
        _columns.ColumnDefinitions[0].Width = new GridLength(HexLeft);
        _columns.ColumnDefinitions[1].Width = new GridLength(HexWidth + TextGap);
    }

    private MenuFlyout Menu()
    {
        _copyHex.Click += (_, _) => CopyRequested?.Invoke(this, false);
        _copyText.Click += (_, _) => CopyRequested?.Invoke(this, true);
        var menu = new MenuFlyout();
        menu.Items.Add(_copyHex);
        menu.Items.Add(_copyText);
        return menu;
    }

    private void ShowSideScroll()
    {
        _sideScroll.SetRange(_viewport.MaximumOffset, _viewport.ViewportWidth);
        _sideScroll.SetValue(_viewport.Offset);
    }

    private void Fill(TextBlock column, IReadOnlyList<HexRun> runs)
    {
        for (int index = 0; index < runs.Count; index++)
        {
            if (index == column.Inlines.Count)
            {
                column.Inlines.Add(new Run());
            }

            var run = (Run)column.Inlines[index];
            run.Text = runs[index].Text;
            Paint(run, runs[index]);
        }

        while (column.Inlines.Count > runs.Count)
        {
            column.Inlines.RemoveAt(column.Inlines.Count - 1);
        }
    }

    private void Paint(Run run, HexRun planned)
    {
        if (planned.IsHighlight)
        {
            run.Foreground = _chosenText;
        }
        else if (planned.Region is { } region && _theme is { } theme)
        {
            run.Foreground = theme.Brush(theme.Palette.RegionTint(region.BaseColor, region.Kind));
        }
        else
        {
            run.ClearValue(TextElement.ForegroundProperty);
        }
    }

    /// <summary>One shape holds the boxes of every chosen byte, in both columns.</summary>
    private void ShowBoxes()
    {
        var boxes = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (long at = _chosen.Start; at < _chosen.End; at++)
        {
            int byteOnPage = (int)(at - _top), column = byteOnPage % HexRowLayout.BytesPerRow;
            double y = (byteOnPage / HexRowLayout.BytesPerRow) * RowHeight, cell = HexRowLayout.CellWidth * _digit;
            Box(HexLeft - (_digit / 2) + (column * cell), y, cell, RowHeight);
            if (ShowsText)
            {
                Box(TextLeft + (column * _digit), y + ((RowHeight - TextBoxHeight) / 2), _digit, TextBoxHeight);
            }
        }

        _boxes.Data = boxes.Children.Count == 0 ? null : boxes;

        void Box(double x, double y, double width, double height)
        {
            double left = Math.Round(x), right = Math.Round(x + width);
            boxes.Children.Add(new RectangleGeometry { Rect = new Rect(left + 0.5, y + 0.5, right - left - 1, height - 1) });
        }
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_columns);
        if (!point.Properties.IsLeftButtonPressed || ByteAt(point.Position, false) is not { } offset)
        {
            return;
        }

        _dragging = ((UIElement)sender).CapturePointer(args.Pointer);
        ByteChosen?.Invoke(this, (offset, (args.KeyModifiers & VirtualKeyModifiers.Shift) != 0));
        args.Handled = true;
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        var position = args.GetCurrentPoint(_columns).Position;
        if (_dragging)
        {
            if (ByteAt(position, true) is { } offset)
            {
                ByteChosen?.Invoke(this, (offset, true));
            }

            args.Handled = true;
            return;
        }

        int row = (int)Math.Floor((position.Y - RowHeight) / RowHeight);
        bool inside = row >= 0 && row * HexRowLayout.BytesPerRow < _bytes;
        _hover.Visibility = inside ? Visibility.Visible : Visibility.Collapsed;
        _hover.Margin = new Thickness(0, inside ? row * RowHeight : 0, 0, 0);
    }

    /// <summary>The menu copies the chosen bytes, so a byte outside them is chosen first.</summary>
    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (args.TryGetPosition(_columns, out var position) && ByteAt(position, false) is { } offset &&
            (offset < _chosen.Start || offset >= _chosen.End))
        {
            ByteChosen?.Invoke(this, (offset, false));
        }
    }

    /// <summary>The byte at a position; with <paramref name="nearest" /> a position beside the bytes gives the nearest.</summary>
    private long? ByteAt(Point position, bool nearest)
    {
        int row = (int)Math.Floor((position.Y - RowHeight) / RowHeight);
        bool text = ShowsText && position.X >= TextLeft - (TextGap / 2);
        int column = (int)Math.Floor(text
            ? (position.X - TextLeft) / _digit
            : (position.X - HexLeft + (_digit / 2)) / (HexRowLayout.CellWidth * _digit));
        if (_bytes == 0)
        {
            return null;
        }

        if (nearest)
        {
            row = Math.Max(0, row);
            column = Math.Clamp(column, 0, HexRowLayout.BytesPerRow - 1);
            return _top + Math.Min(_bytes - 1, (row * HexRowLayout.BytesPerRow) + column);
        }

        int at = (row * HexRowLayout.BytesPerRow) + column;
        return row >= 0 && column is >= 0 and < HexRowLayout.BytesPerRow && at < _bytes ? _top + at : null;
    }
}
