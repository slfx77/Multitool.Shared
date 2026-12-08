// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The Hex-mode columns of the visible rows: the offsets, the hex bytes drawn in their regions' colors, and the
///     ASCII characters, with the current match highlighted in both byte columns and a Copy menu on each.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT Raw View (HexRowRenderer and the HexDisplayArea of HexViewerControl.xaml): three Consolas 12
///         TextBlocks in 14.4 px rows inside a 4 px padding; the offset column is not selectable, the hex column takes
///         the width the area leaves and the ASCII column sits at its right. The view hands in the visible rows only,
///         already planned by <see cref="HexRunPlanner" />. Each <see cref="HexRun" /> becomes one text run: a plain
///         run keeps its column style's theme brush (the system's under High Contrast), a colored run takes the
///         palette's brush through <see cref="HexViewTheme.Brush" />. The runs of the shown page are reused for the
///         next one, so a scroll sets text and brushes on existing runs instead of building new ones.
///     </para>
///     <para>
///         The Copy menu and Ctrl+C, which the view routes here, copy a column's selection through the WinRT
///         clipboard, the ASCII column without its row breaks (<see cref="HexCopyText" />), as BMT copied it. The area
///         has a transparent background, so the view's wheel handler also sees the wheel over empty space, as BMT's
///         area did. Every member may be called before <see cref="Initialize" />; names and region colors apply from
///         then on. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexRowsPresenter : UserControl
{
    /// <summary>
    ///     The columns' font size, as the MultitoolHex*TextStyle styles set it; rows are 1.2 times as tall.
    /// </summary>
    private const double ColumnFontSize = 12;

    /// <summary>The padding on each side of the columns (BMT HexDisplayArea).</summary>
    private const double Inset = 4;

    private readonly TextBlock _ascii = new();
    private readonly MenuFlyoutItem _asciiCopy = new();
    private readonly TextBlock _hex = new();
    private readonly MenuFlyoutItem _hexCopy = new();
    private readonly TextBlock _offsets = new();
    private TextBlock? _lastSelected;
    private HexViewTheme? _theme;

    /// <summary>
    ///     Builds the three columns and their Copy menus; nothing is named until <see cref="Initialize" />.
    /// </summary>
    public HexRowsPresenter()
    {
        var resources = Application.Current.Resources;
        _offsets.Style = (Style)resources[HexViewThemeRules.OffsetTextStyleKey];
        _hex.Style = (Style)resources[HexViewThemeRules.ByteTextStyleKey];
        _ascii.Style = (Style)resources[HexViewThemeRules.AsciiTextStyleKey];
        AttachCopy(_hex, _hexCopy);
        AttachCopy(_ascii, _asciiCopy);
        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_hex, 1);
        Grid.SetColumn(_ascii, 2);
        columns.Children.Add(_offsets);
        columns.Children.Add(_hex);
        columns.Children.Add(_ascii);
        Content = new Border
        {
            Padding = new Thickness(Inset),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = columns
        };
        IsTabStop = false;
        SizeChanged += OnSizeChanged;
    }

    /// <summary>
    ///     The whole rows that fit the area inside its padding, as BMT counted them
    ///     (<see cref="HexNavigator.VisibleRowsFor" /> of the height less 8 and 14.4 px rows); at least one, and
    ///     <see cref="HexNavigator.DefaultVisibleRows" /> until the area is laid out.
    /// </summary>
    public int VisibleRows { get; private set; } = HexNavigator.DefaultVisibleRows;

    /// <summary>Raised when a resize changed <see cref="VisibleRows" />; the view reads the new page.</summary>
    public event EventHandler? VisibleRowsChanged;

    /// <summary>
    ///     Names the columns and their Copy menus under the host's prefix and takes the view's theme, once.
    /// </summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="theme">The view's theme, borrowed; it gives the brushes of colored runs.</param>
    /// <exception cref="ArgumentNullException">The localization owner or the theme is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The columns were already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix, HexViewTheme theme)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(theme);
        if (_theme is not null)
        {
            throw new InvalidOperationException("The hex rows are already initialized.");
        }

        _theme = theme;
        HexViewStrings.Identify(localization, _offsets, automationPrefix, "Offsets", "AssetContent.Offset", false);
        HexViewStrings.Identify(localization, _hex, automationPrefix, "HexColumn", "AssetContent.Hex", false);
        HexViewStrings.Identify(localization, _ascii, automationPrefix, "AsciiColumn", "AssetContent.Text", false);
        NameCopy(localization, _hexCopy, automationPrefix, "HexColumn.Copy");
        NameCopy(localization, _asciiCopy, automationPrefix, "AsciiColumn.Copy");
    }

    /// <summary>Shows the visible rows, reusing the runs of the page shown before.</summary>
    /// <param name="offsetColumn">
    ///     The offset column's text, one shown offset per row (HexRowLayout.OffsetColumn).
    /// </param>
    /// <param name="hexRuns">The hex column's runs (HexRunPlanner.PlanHexColumn).</param>
    /// <param name="asciiRuns">The ASCII column's runs (HexRunPlanner.PlanAsciiColumn).</param>
    /// <exception cref="ArgumentNullException">An argument or a run is null.</exception>
    public void Show(string offsetColumn, IReadOnlyList<HexRun> hexRuns, IReadOnlyList<HexRun> asciiRuns)
    {
        ArgumentNullException.ThrowIfNull(offsetColumn);
        ArgumentNullException.ThrowIfNull(hexRuns);
        ArgumentNullException.ThrowIfNull(asciiRuns);
        _offsets.Text = offsetColumn;
        Fill(_hex, hexRuns);
        Fill(_ascii, asciiRuns);
    }

    /// <summary>Empties the three columns and forgets their selections.</summary>
    public void Clear()
    {
        _offsets.Text = string.Empty;
        _hex.Inlines.Clear();
        _ascii.Inlines.Clear();
        _lastSelected = null;
    }

    /// <summary>
    ///     Copies a column's selection for Ctrl+C: the focused column's, else the column selected last, else whichever
    ///     column holds a selection, the hex column first.
    /// </summary>
    /// <returns>
    ///     True when text went to the clipboard; false when nothing is selected or the clipboard refused it.
    /// </returns>
    public bool CopySelection()
    {
        TextBlock?[] candidates = [FocusedColumn(), _lastSelected, _hex, _ascii];
        foreach (var column in candidates)
        {
            if (column is not null && CopyText(column) is { } text)
            {
                return Place(text);
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a key's element is the hex or the ASCII column, whose Ctrl+C the view routes to
    ///     <see cref="CopySelection" />; other selectable text keeps its own Ctrl+C.
    /// </summary>
    /// <param name="element">The key event's original source.</param>
    /// <returns>True for the two byte columns themselves.</returns>
    public bool IsColumn(object? element) => ReferenceEquals(element, _hex) || ReferenceEquals(element, _ascii);

    /// <summary>
    ///     Gives a byte column its Copy menu, whose item is enabled only while the column holds a selection.
    /// </summary>
    /// <param name="column">The hex or the ASCII column.</param>
    /// <param name="item">The column's Copy item.</param>
    private void AttachCopy(TextBlock column, MenuFlyoutItem item)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(item);
        menu.Opening += (_, _) => item.IsEnabled = CopyText(column) is not null;
        item.Click += (_, _) => _ = CopyText(column) is { } text && Place(text);
        column.ContextFlyout = menu;
        column.SelectionChanged += OnSelectionChanged;
    }

    /// <summary>The text a column's selection copies, or null when it holds none.</summary>
    /// <param name="column">The hex or the ASCII column.</param>
    private string? CopyText(TextBlock column) =>
        HexCopyText.For(column.SelectedText, ReferenceEquals(column, _ascii));

    /// <summary>The byte column that has keyboard focus, or null.</summary>
    private TextBlock? FocusedColumn() =>
        XamlRoot is { } root && FocusManager.GetFocusedElement(root) is TextBlock focused &&
        (ReferenceEquals(focused, _hex) || ReferenceEquals(focused, _ascii))
            ? focused
            : null;

    /// <summary>Remembers the byte column the user selected in last, for Ctrl+C after focus moved elsewhere.</summary>
    private void OnSelectionChanged(object sender, RoutedEventArgs args)
    {
        if (sender is TextBlock column && !string.IsNullOrEmpty(column.SelectedText))
        {
            _lastSelected = column;
        }
    }

    /// <summary>Counts the rows again after a resize, ignoring the zero size of a collapsed area (Text mode).</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (Visibility != Visibility.Visible || args.NewSize.Height <= 0)
        {
            return;
        }

        var rows = HexNavigator.VisibleRowsFor(ActualHeight - (2 * Inset), HexRowLayout.RowHeight(ColumnFontSize));
        if (rows == VisibleRows)
        {
            return;
        }

        VisibleRows = rows;
        VisibleRowsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Sets a column's runs, reusing its existing runs and dropping the ones the new page does not need.
    /// </summary>
    /// <param name="column">The hex or the ASCII column.</param>
    /// <param name="runs">The planned runs.</param>
    private void Fill(TextBlock column, IReadOnlyList<HexRun> runs)
    {
        var inlines = column.Inlines;
        for (var index = 0; index < runs.Count; index++)
        {
            var planned = runs[index];
            ArgumentNullException.ThrowIfNull(planned, nameof(runs));
            Run run;
            if (index < inlines.Count && inlines[index] is Run reused)
            {
                run = reused;
            }
            else
            {
                run = new Run();
                if (index < inlines.Count)
                {
                    inlines[index] = run;
                }
                else
                {
                    inlines.Add(run);
                }
            }

            run.Text = planned.Text;
            Paint(run, planned.Foreground);
        }

        while (inlines.Count > runs.Count)
        {
            inlines.RemoveAt(inlines.Count - 1);
        }
    }

    /// <summary>Gives a run the palette's brush for its color, or the column style's brush when it has none.</summary>
    /// <param name="run">The run.</param>
    /// <param name="color">The planned color, or null for a plain run.</param>
    private void Paint(Run run, ArgbColor? color)
    {
        if (color is { } value && _theme is { } theme)
        {
            run.Foreground = theme.Brush(value);
        }
        else
        {
            run.ClearValue(TextElement.ForegroundProperty);
        }
    }

    /// <summary>Names a Copy item and binds its caption.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="item">The Copy item.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="suffix">The item's automation id suffix.</param>
    private static void NameCopy(LocalizationController localization, MenuFlyoutItem item, string automationPrefix,
        string suffix)
    {
        HexViewStrings.Identify(localization, item, automationPrefix, suffix, "HexView.Copy", false);
        HexViewStrings.Bind(localization, item, MenuFlyoutItem.TextProperty, "HexView.Copy");
    }

    /// <summary>Puts text on the clipboard, as Shared Tables copy a cell.</summary>
    /// <param name="text">The text to copy.</param>
    /// <returns>True when the clipboard took it; false when another program held the clipboard.</returns>
    private static bool Place(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        try
        {
            Clipboard.SetContent(package);
            return true;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException)
        {
            /* Another program holds the clipboard; nothing was copied and the selection stays for another try. */
            return false;
        }
    }
}
