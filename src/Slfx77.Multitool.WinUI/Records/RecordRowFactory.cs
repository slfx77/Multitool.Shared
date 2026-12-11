// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Localization;
using Windows.UI.Text;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>
///     Builds the rows of a <see cref="RecordView" />: section headings, name and value rows, expandable rows, code
///     blocks and the final row of a capped list, all in grids that share the same three columns.
/// </summary>
/// <remarks>
///     The view owns one factory and the shared brushes; changing the brushes' colors recolors every row the factory
///     built. Counts and the capped list's final row are bound to the view's localization owner, so they follow a change
///     of display language.
/// </remarks>
internal sealed class RecordRowFactory
{
    /// <summary>The glyph gutter: the chevron's 14 plus its left margin of 4.</summary>
    private const double GutterWidth = 18;

    /// <summary>How far each level of child rows moves right of its parent's names.</summary>
    private const double ChildIndent = 18;

    /// <summary>The tallest a code block grows before it scrolls.</summary>
    private const double CodeBlockMaxHeight = 400;

    private readonly SolidColorBrush _bandBrush;
    private readonly Style? _bodyStrongStyle;
    private readonly Style? _bodyStyle;
    private readonly Style? _captionStyle;
    private readonly SolidColorBrush _headerBrush;
    private readonly Action<object> _invokeLink;
    private readonly LocalizationController _localization;
    private readonly SolidColorBrush _secondaryBrush;
    private readonly SolidColorBrush _transparentBrush = new(Microsoft.UI.Colors.Transparent);

    /// <summary>Creates a factory over the view's text styles, brushes, localization owner and link handler.</summary>
    /// <param name="styles">The platform's body strong, body and caption text styles; a missing one keeps the defaults.</param>
    /// <param name="bandBrush">The brush of every second row's band and of a code block's surface.</param>
    /// <param name="headerBrush">The brush of a section heading's band and of a code block's border.</param>
    /// <param name="secondaryBrush">The brush of names, counts, summaries and chevrons.</param>
    /// <param name="localization">The view's localization owner.</param>
    /// <param name="invokeLink">Receives a link's target when the link is invoked.</param>
    internal RecordRowFactory((Style? BodyStrong, Style? Body, Style? Caption) styles, SolidColorBrush bandBrush,
        SolidColorBrush headerBrush, SolidColorBrush secondaryBrush, LocalizationController localization,
        Action<object> invokeLink)
    {
        (_bodyStrongStyle, _bodyStyle, _captionStyle) = styles;
        _bandBrush = bandBrush;
        _headerBrush = headerBrush;
        _secondaryBrush = secondaryBrush;
        _localization = localization;
        _invokeLink = invokeLink;
    }

    /// <summary>Creates the record's main grid, in which every section's heading and rows are drawn.</summary>
    /// <returns>An empty grid with the three shared columns.</returns>
    internal static Grid CreateRecordGrid()
    {
        var grid = CreateRowGrid(GutterWidth);
        grid.Margin = new Thickness(0, 8, 0, 0);
        return grid;
    }

    /// <summary>Draws one section: its heading band, then its rows, every second visible row shaded.</summary>
    /// <param name="grid">The record's main grid.</param>
    /// <param name="section">The section to draw.</param>
    internal void AddSection(Grid grid, RecordSection section)
    {
        AddSectionHeading(grid, section);
        var bands = new RecordSectionBands();
        AddRows(grid, section.Fields, 0, bands.Rows, bands);
        bands.Apply(_bandBrush);
    }

    /// <summary>Creates the three columns every row grid shares: the gutter, the names and the values.</summary>
    /// <param name="gutterWidth">The first column's width: the glyph gutter, plus the indent of child rows.</param>
    /// <returns>An empty grid; rows are added one by one.</returns>
    private static Grid CreateRowGrid(double gutterWidth)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gutterWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        return grid;
    }

    /// <summary>Appends one automatically sized row to a grid.</summary>
    /// <param name="grid">The grid that grows.</param>
    /// <returns>The new row's index.</returns>
    private static int AddRow(Grid grid)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return grid.RowDefinitions.Count - 1;
    }

    /// <summary>Puts an element into a grid cell; later elements of a cell are drawn above earlier ones.</summary>
    /// <param name="grid">The receiving grid.</param>
    /// <param name="element">The element to add.</param>
    /// <param name="row">The row's index.</param>
    /// <param name="column">The first column.</param>
    /// <param name="columnSpan">The number of columns covered.</param>
    private static void Place(Grid grid, FrameworkElement element, int row, int column, int columnSpan)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        grid.Children.Add(element);
    }

    /// <summary>Adds the border behind one row and registers the row in its section's banding.</summary>
    /// <param name="grid">The grid holding the row.</param>
    /// <param name="row">The row's index.</param>
    /// <param name="node">The row's place in the banding.</param>
    /// <param name="siblings">The rows of the same list, in display order.</param>
    /// <param name="bands">The section's bands.</param>
    private static void AddBand(Grid grid, int row, RecordBandNode node, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        var band = new Border();
        Place(grid, band, row, 0, 3);
        siblings.Add(node);
        bands.Add(node, band);
    }

    /// <summary>Gives the text padding above and below a row's line: roomier for a section's own rows.</summary>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <returns>The top and bottom padding.</returns>
    private static (double Top, double Bottom) RowPadding(int depth)
    {
        return depth == 0 ? (6, 6) : (3, 3);
    }

    /// <summary>Draws a section's heading band: its title as a level 3 heading and, when given, its count at the end.</summary>
    /// <param name="grid">The record's main grid.</param>
    /// <param name="section">The section whose heading is drawn.</param>
    private void AddSectionHeading(Grid grid, RecordSection section)
    {
        var row = AddRow(grid);
        Place(grid, new Border { Background = _headerBrush, IsHitTestVisible = false }, row, 0, 3);

        var line = new Grid { IsHitTestVisible = false };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = section.Title,
            Style = _bodyStrongStyle,
            Margin = new Thickness(8, 5, 0, 7)
        };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level3);
        line.Children.Add(title);
        if (section.Count is { } count)
        {
            var countText = new TextBlock
            {
                Style = _captionStyle,
                Foreground = _secondaryBrush,
                Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _localization.Bind(countText, TextBlock.TextProperty, catalog => count.ToString("N0", catalog.Culture));
            Grid.SetColumn(countText, 1);
            line.Children.Add(countText);
        }

        Place(grid, line, row, 0, 3);
    }

    /// <summary>Draws a list of fields, one row each, and states how many are left out of a capped child list.</summary>
    /// <param name="grid">The grid receiving the rows.</param>
    /// <param name="fields">The fields in display order.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddRows(Grid grid, IReadOnlyList<RecordField> fields, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        // A section's own rows are all drawn. Only the rows under an expandable row are capped.
        var drawn = depth == 0 ? fields.Count : RecordChildCap.Rendered(fields.Count);
        for (var index = 0; index < drawn; index++)
        {
            var field = fields[index];
            if (field.Children.Count > 0)
            {
                AddExpandableRow(grid, field, depth, siblings, bands);
            }
            else
            {
                AddSimpleRow(grid, field, depth, siblings, bands);
            }
        }

        if (drawn < fields.Count)
        {
            AddMoreRow(grid, fields.Count, siblings, bands);
        }
    }

    /// <summary>Draws a field without children: its name, then its value as text, as a link or as a code block.</summary>
    /// <param name="grid">The grid receiving the row.</param>
    /// <param name="field">The field to draw.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddSimpleRow(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        if (field.IsCode && field.LinkTarget is null && !string.IsNullOrEmpty(field.Value))
        {
            AddCodeRows(grid, field, depth, siblings, bands);
            return;
        }

        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var hasName = !string.IsNullOrEmpty(field.Name);
        if (hasName)
        {
            Place(grid, CreateNameText(field.Name, depth, true), row, 1, 1);
        }

        // A value without a name starts where the names start and may run across both columns.
        var column = hasName ? 2 : 1;
        var span = hasName ? 1 : 2;
        if (field.LinkTarget is { } target)
        {
            Place(grid, CreateLink(field, target, depth), row, column, span);
        }
        else
        {
            Place(grid, CreateValueText(field.Value, depth, true), row, column, span);
        }
    }

    /// <summary>Draws a field with children: a chevron, its name and summary, and one button that opens the row.</summary>
    /// <param name="grid">The grid receiving the row.</param>
    /// <param name="field">The field to draw.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddExpandableRow(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        var headerRow = AddRow(grid);
        var node = new RecordBandNode { IsExpanded = field.IsExpandedByDefault };
        AddBand(grid, headerRow, node, siblings, bands);
        var expansion = new RecordRowExpansion(field.IsExpandedByDefault);

        // The chevron and the texts take no pointer: the expander behind them receives every click on the row,
        // the keyboard focus and the expand and collapse requests of assistive technology.
        var glyph = new FontIcon
        {
            Glyph = expansion.Glyph,
            FontSize = 12,
            Width = 14,
            Margin = new Thickness(4, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = _secondaryBrush,
            IsHitTestVisible = false
        };
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);

        // The child rows span the whole row so their bands do; their own gutter keeps the texts indented.
        var container = new Border { Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
        var expander = new RecordRowExpander(expansion, RecordRowExpansion.AccessibleName(field.Name, field.Value),
            (expanded, buildContent) =>
            {
                if (buildContent)
                {
                    container.Child = BuildChildren(field, depth + 1, node.Children, bands);
                }

                container.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
                glyph.Glyph = expansion.Glyph;
                node.IsExpanded = expanded;
                bands.Apply(_bandBrush);
            });

        // Above the row's band and behind its chevron and texts.
        Place(grid, expander, headerRow, 0, 3);
        Place(grid, glyph, headerRow, 0, 1);
        var hasName = !string.IsNullOrEmpty(field.Name);
        if (hasName)
        {
            Place(grid, CreateNameText(field.Name, depth, false), headerRow, 1, 1);
        }

        var column = hasName ? 2 : 1;
        var span = hasName ? 1 : 2;
        if (field.LinkTarget is { } target)
        {
            // The link stays above the expander, so it navigates while the rest of the row folds.
            Place(grid, CreateLink(field, target, depth), headerRow, column, span);
        }
        else
        {
            var summary = CreateValueText(field.Value, depth, false);
            summary.Foreground = _secondaryBrush;
            Place(grid, summary, headerRow, column, span);
        }

        Place(grid, container, AddRow(grid), 0, 3);
        if (field.IsExpandedByDefault)
        {
            container.Child = BuildChildren(field, depth + 1, node.Children, bands);
            container.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Builds the rows under an expandable row in a grid of their own, indented one level further.</summary>
    /// <param name="field">The expandable field.</param>
    /// <param name="depth">The depth of the child rows, 1 and up.</param>
    /// <param name="siblings">The banding rows under the expandable row.</param>
    /// <param name="bands">The section's bands.</param>
    /// <returns>The child rows' grid.</returns>
    private Grid BuildChildren(RecordField field, int depth, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        var grid = CreateRowGrid(GutterWidth + (ChildIndent * depth));
        AddRows(grid, field.Children, depth, siblings, bands);
        return grid;
    }

    /// <summary>Draws a code value: its name as a banded label row, then the code in a monospace block of its own.</summary>
    /// <param name="grid">The grid receiving the rows.</param>
    /// <param name="field">The code field.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddCodeRows(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        var hasName = !string.IsNullOrEmpty(field.Name);
        if (hasName)
        {
            var labelRow = AddRow(grid);
            AddBand(grid, labelRow, new RecordBandNode(), siblings, bands);
            Place(grid, CreateNameText(field.Name, depth, true), labelRow, 1, 2);
        }

        // The block is a surface of its own, not a line of the banding. Long lines scroll instead of wrapping.
        var code = new TextBlock
        {
            Text = field.Value,
            Style = _bodyStyle,
            FontFamily = new FontFamily("Consolas"),
            TextWrapping = TextWrapping.NoWrap,
            IsTextSelectionEnabled = true
        };
        var scroller = new ScrollViewer
        {
            Content = code,
            MaxHeight = CodeBlockMaxHeight,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        if (hasName)
        {
            AutomationProperties.SetName(scroller, field.Name);
        }

        var block = new Border
        {
            Child = scroller,
            Background = _bandBrush,
            BorderBrush = _headerBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 2, 4, 6)
        };
        Place(grid, block, AddRow(grid), 1, 2);
    }

    /// <summary>Draws the final row of a capped child list: how many rows exist beyond the ones drawn.</summary>
    /// <param name="grid">The child rows' grid.</param>
    /// <param name="total">The number of children the expandable row has.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddMoreRow(Grid grid, int total, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        // A row the reader sees: it takes a band and its place in the section's alternation.
        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var text = new TextBlock
        {
            Style = _captionStyle,
            Foreground = _secondaryBrush,
            FontStyle = FontStyle.Italic,
            Padding = new Thickness(0, 2, 4, 1),
            TextWrapping = TextWrapping.Wrap
        };
        // The catalog's culture formats the numbers, and the text follows a change of display language.
        _localization.Bind(text, TextBlock.TextProperty, catalog => RecordChildCap.Describe(catalog, total));
        Place(grid, text, row, 1, 2);
    }

    /// <summary>Creates a field's name in secondary body text.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="selectable">False on an expandable row, where the text must pass clicks to the expander.</param>
    /// <returns>The name text.</returns>
    private TextBlock CreateNameText(string name, int depth, bool selectable)
    {
        var (top, bottom) = RowPadding(depth);
        return new TextBlock
        {
            Text = name,
            Style = _bodyStyle,
            Foreground = _secondaryBrush,
            Padding = new Thickness(0, top, 16, bottom),
            IsTextSelectionEnabled = selectable,
            IsHitTestVisible = selectable
        };
    }

    /// <summary>Creates a field's value in body text that wraps inside the value column.</summary>
    /// <param name="value">The field's value.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="selectable">False on an expandable row, where the text must pass clicks to the expander.</param>
    /// <returns>The value text.</returns>
    private TextBlock CreateValueText(string value, int depth, bool selectable)
    {
        var (top, bottom) = RowPadding(depth);
        return new TextBlock
        {
            Text = value,
            Style = _bodyStyle,
            Padding = new Thickness(0, top, 4, bottom),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = selectable,
            IsHitTestVisible = selectable
        };
    }

    /// <summary>Creates a field's value as an underlined link that reports the field's target when invoked.</summary>
    /// <param name="field">The linked field.</param>
    /// <param name="target">The field's non-null target.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <returns>The link, named by its text for assistive technology.</returns>
    private HyperlinkButton CreateLink(RecordField field, object target, int depth)
    {
        var link = new HyperlinkButton
        {
            Content = new TextBlock
            {
                Text = field.Value,
                Style = _bodyStyle,
                TextDecorations = TextDecorations.Underline,
                TextWrapping = TextWrapping.Wrap
            },
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = _transparentBrush,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = depth == 0 ? new Thickness(0, 2, 4, 2) : new Thickness(0, 0, 4, 0)
        };
        AutomationProperties.SetName(link, field.Value);
        if (!string.IsNullOrEmpty(field.LinkToolTip))
        {
            ToolTipService.SetToolTip(link, field.LinkToolTip);
            AutomationProperties.SetHelpText(link, field.LinkToolTip);
        }

        link.Click += (_, _) => _invokeLink(target);
        return link;
    }
}
