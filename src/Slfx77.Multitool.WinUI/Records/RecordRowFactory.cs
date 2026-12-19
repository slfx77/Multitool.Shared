// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Layout;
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
    private const double LeastNameWidth = 100;

    /// <summary>How far each level of child rows moves right of its parent's names.</summary>
    private const double ChildIndent = 16;

    /// <summary>The distance from the gutter to a section's names, shared with its heading.</summary>
    private const double NameInset = 8;

    private const double TextSize = 13;
    private const double TextLine = 18.5;
    private const double ProseLine = 20;
    private const double RowInset = 5;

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

    /// <summary>Finds the record a word of a script names.</summary>
    internal Func<string, CodeLink?>? CodeLinks { get; init; }

    /// <summary>Builds what opens under a row.</summary>
    internal Func<RecordField, UIElement?>? Details { get; init; }

    /// <summary>Creates the record's main grid, in which every section's heading and rows are drawn.</summary>
    /// <returns>An empty grid with the three shared columns.</returns>
    internal static Grid CreateRecordGrid()
    {
        return CreateRowGrid();
    }

    /// <summary>Draws one section: its heading band, then its rows, every second visible row shaded.</summary>
    /// <param name="grid">The record's main grid.</param>
    /// <param name="section">The section to draw.</param>
    /// <param name="folded">The titles of folded sections, kept from one record to the next.</param>
    internal void AddSection(Grid grid, RecordSection section, ISet<string> folded)
    {
        // The rows' grid has the same columns over the same width, so names and values line up across sections. A
        // section without a title draws its rows alone; a long one is drawn a page at a time under a filter.
        var bands = new RecordSectionBands();
        var rows = BuildList(section.Fields, 0, bands.Rows, bands);
        if (section.Title.Length > 0)
        {
            AddSectionHeading(grid, section, rows, folded);
        }
        Place(grid, rows, AddRow(grid), 0, 3);
        bands.Apply(_bandBrush);
    }

    /// <summary>Creates the three columns every row grid shares: the gutter, the names and the values.</summary>
    /// <returns>An empty grid; rows are added one by one.</returns>
    private static Grid CreateRowGrid()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(GutterWidth) });
        var name = new ColumnDefinition { Width = new GridLength(LeastNameWidth) };
        grid.ColumnDefinitions.Add(name);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.SizeChanged += (_, args) => name.Width = new GridLength(Math.Max(LeastNameWidth, Math.Round((args.NewSize.Width - GutterWidth) * .35)));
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

    /// <summary>Draws a section's heading band, which folds its rows: a chevron, the title and, when given, the count.</summary>
    /// <param name="grid">The record's main grid.</param>
    /// <param name="section">The section whose heading is drawn.</param>
    /// <param name="rows">The grid of the section's rows.</param>
    /// <param name="folded">The titles of folded sections.</param>
    private void AddSectionHeading(Grid grid, RecordSection section, FrameworkElement rows, ISet<string> folded)
    {
        var row = AddRow(grid);
        var space = new Thickness(0, row == 0 ? 0 : 6, 0, 0);
        Place(grid, new Border { Background = _headerBrush, IsHitTestVisible = false, Margin = space }, row, 0, 3);
        bool open = RecordSectionFold.IsOpen(folded, section.Title, section.IsFoldedByDefault);
        rows.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        var expansion = new RecordRowExpansion(open);
        var glyph = CreateChevron(expansion.Glyph, 0);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        glyph.Margin = new Thickness(4, space.Top, 0, 0);
        var expander = new RecordRowExpander(expansion, section.Title, (expanded, _) =>
        {
            RecordSectionFold.Set(folded, section.Title, section.IsFoldedByDefault, expanded);
            rows.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            glyph.Glyph = expansion.Glyph;
        })
        { Margin = space };
        if (section.Count is { } total)
        {
            BindCountName(expander, section.Title, total);
        }
        Place(grid, expander, row, 0, 3);
        Place(grid, glyph, row, 0, 1);

        var line = new Grid { IsHitTestVisible = false, MinHeight = 32, Margin = space };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = section.Title,
            Style = _bodyStrongStyle,
            FontSize = TextSize,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(NameInset, 0, 0, 2)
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

        Place(grid, line, row, 1, 2);
    }

    /// <summary>Creates the arrow in the gutter of a heading or an expandable row, on the row's first line.</summary>
    private FontIcon CreateChevron(string glyph, int depth)
    {
        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 12,
            Width = 14,
            Margin = new Thickness(4 + (ChildIndent * depth), RowInset + 3, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Foreground = _secondaryBrush,
            IsHitTestVisible = false
        };
        AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
        return icon;
    }

    /// <summary>Draws a list of fields, one row each, and states how many are left out of a capped child list.</summary>
    /// <param name="grid">The grid receiving the rows.</param>
    /// <param name="fields">The fields in display order.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    /// <param name="start">The first field drawn: 0, or the first of the next page.</param>
    private void AddRows(Grid grid, IReadOnlyList<RecordField> fields, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands, int start = 0)
    {
        // Every list is drawn a page at a time, a section's own rows as the rows under an expandable row.
        var drawn = start + RecordChildCap.NextPage(fields.Count, start);
        for (var index = start; index < drawn; index++)
        {
            var field = fields[index];
            if (field.Cells is not null)
            {
                var count = 1;
                while (index + count < drawn && fields[index + count].Cells is not null)
                {
                    count++;
                }
                AddTable(grid, fields.Skip(index).Take(count).ToArray(), depth, siblings, bands);
                index += count - 1;
                continue;
            }

            if (field is { IsHeading: true, Children.Count: 0 })
            {
                AddHeadingRow(grid, field, depth, siblings, bands);
            }
            else if (field.Children.Count > 0)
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
            AddMoreRow(grid, fields, drawn, depth, siblings, bands);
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

        if (field.HasDetail && !string.IsNullOrEmpty(field.Name))
        {
            var value = field.LinkTarget is { } detailed ? CreateLink(field, field.Value, detailed, 0) : CreateValue(field);
            AddFoldingRow(grid, field, depth, siblings, bands, field.IsExpandedByDefault, value, () => CreateDetail(field, depth));
            return;
        }

        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var hasName = !string.IsNullOrEmpty(field.Name);
        var nameInset = NameInset + (ChildIndent * depth);
        if (field is { IsNameLink: true, LinkTarget: { } named } && hasName)
        {
            Place(grid, CreateLink(field, field.Name, named, nameInset), row, 1, 1);
            Place(grid, CreateValue(field), row, 2, 1);
            return;
        }

        if (hasName)
        {
            Place(grid, CreateNameText(field.Name, depth, true), row, 1, 1);
        }

        // A value without a name starts where the names start and may run across both columns.
        var column = hasName ? 2 : 1;
        var span = hasName ? 1 : 2;
        if (field.LinkTarget is { } target)
        {
            FrameworkElement link = CreateLink(field, field.Value, target, hasName ? 0 : nameInset);
            if (!string.IsNullOrEmpty(field.Note))
            {
                link = new TrailingMarkPanel(link, CreateNote(field.Note));
            }
            Place(grid, link, row, column, span);
        }
        else
        {
            Place(grid, CreateValue(field), row, column, span);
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
        var glyph = CreateChevron(expansion.Glyph, depth);

        // The child rows span the whole row so their bands do; only their names are indented, so values stay aligned.
        var container = new Border { Visibility = Visibility.Collapsed };
        TextBlock? summary = null;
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
                ShowSummary(expanded);
                bands.Apply(_bandBrush);
            });

        // Above the row's band and behind its chevron and texts.
        Place(grid, expander, headerRow, 0, 3);
        Place(grid, glyph, headerRow, 0, 3);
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
            Place(grid, CreateLink(field, field.Value, target, hasName ? 0 : NameInset + (ChildIndent * depth)), headerRow, column, span);
        }
        else
        {
            summary = CreateValueText(field.Value, false);
            ShowSummary(field.IsExpandedByDefault);
            Place(grid, summary, headerRow, column, span);
        }

        if (field.Count is { } count)
        {
            // The count stands at the row's right edge, as a section heading's does, and names the row with its title.
            Place(grid, CreateCount(count), headerRow, 2, 1);
            BindCountName(expander, field.Name, count);
        }

        Place(grid, container, AddRow(grid), 0, 3);
        if (field.IsExpandedByDefault)
        {
            container.Child = BuildChildren(field, depth + 1, node.Children, bands);
            container.Visibility = Visibility.Visible;
        }

        // An open row reads as the heading of what it holds.
        void ShowSummary(bool open)
        {
            if (open)
            {
                summary?.ClearValue(TextBlock.ForegroundProperty);
            }
            else if (summary is not null)
            {
                summary.Foreground = _secondaryBrush;
            }
        }
    }

    /// <summary>Builds the rows under an expandable row in a grid of their own, indented one level further.</summary>
    /// <param name="field">The expandable field.</param>
    /// <param name="depth">The depth of the child rows, 1 and up.</param>
    /// <param name="siblings">The banding rows under the expandable row.</param>
    /// <param name="bands">The section's bands.</param>
    /// <returns>The child rows' grid.</returns>
    private FrameworkElement BuildChildren(RecordField field, int depth, List<RecordBandNode> siblings, RecordSectionBands bands) =>
        BuildList(field.Children, depth, siblings, bands);

    /// <summary>Builds a list of rows in a grid of their own, under a filter when the list is long.</summary>
    /// <param name="fields">The rows in display order.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of the list.</param>
    /// <param name="bands">The section's bands.</param>
    /// <returns>The rows' grid, or the filter and the grid.</returns>
    private FrameworkElement BuildList(IReadOnlyList<RecordField> fields, int depth, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        var grid = CreateRowGrid();
        AddRows(grid, fields, depth, siblings, bands);
        if (fields.Count < RecordChildCap.FilterFrom)
        {
            return grid;
        }

        // A long list gets a filter; a pause in typing draws the matching rows again from their first page.
        var holder = new Border { Child = grid };
        var box = new TextBox
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 280,
            Margin = new Thickness(GutterWidth + NameInset + (ChildIndent * depth), RowInset, 8, RowInset)
        };
        var hint = _localization.SharedFormat(RecordChildCap.FilterKey, fields.Count);
        _localization.Bind(box, TextBox.PlaceholderTextProperty, hint);
        _localization.Bind(box, AutomationProperties.NameProperty, hint);
        var pause = DispatcherQueue.GetForCurrentThread().CreateTimer();
        pause.Interval = TimeSpan.FromMilliseconds(250);
        pause.IsRepeating = false;
        pause.Tick += (_, _) =>
        {
            bands.Remove(siblings);
            siblings.Clear();
            var rows = CreateRowGrid();
            var matching = RecordFieldFilter.Matching(fields, box.Text);
            if (matching.Count == 0)
            {
                AddNoMatchRow(rows, siblings, bands);
            }
            else
            {
                AddRows(rows, matching, depth, siblings, bands);
            }

            holder.Child = rows;
            bands.Apply(_bandBrush);
        };
        box.TextChanged += (_, _) =>
        {
            pause.Stop();
            pause.Start();
        };
        var panel = new StackPanel();
        panel.Children.Add(box);
        panel.Children.Add(holder);
        return panel;
    }

    /// <summary>
    ///     Draws code: a row with its length and Copy that opens to the block, or the block alone when the code has no name.
    /// </summary>
    private void AddCodeRows(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        if (string.IsNullOrEmpty(field.Name))
        {
            var copy = CreateCopy(field.Value, null);
            copy.HorizontalAlignment = HorizontalAlignment.Right;
            copy.VerticalAlignment = VerticalAlignment.Top;
            copy.Margin = new Thickness(0, 6, 12, 0);
            var row = AddRow(grid);
            Place(grid, CreateCodeBlock(field, depth), row, 1, 2);
            Place(grid, copy, row, 1, 2);
            return;
        }

        var lines = field.Value.AsSpan().TrimEnd("\r\n").Count('\n') + 1;
        var size = new TextBlock { Style = _captionStyle, Foreground = _secondaryBrush, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        _localization.Bind(size, TextBlock.TextProperty,
            lines == 1 ? _localization.Shared("Code.OneLine") : _localization.SharedFormat("Code.Lines", lines));
        var value = new Grid();
        value.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        value.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var command = CreateCopy(field.Value, field.Name);
        command.Margin = new Thickness(8, 2, 4, 2);
        Grid.SetColumn(command, 1);
        value.Children.Add(size);
        value.Children.Add(command);
        AddFoldingRow(grid, field, depth, siblings, bands, field.IsExpandedByDefault || lines <= 3, value, () => CreateCodeBlock(field, depth));
    }

    /// <summary>Draws a row that opens to one element, built the first time it opens.</summary>
    private void AddFoldingRow(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands, bool open, FrameworkElement value, Func<UIElement?> build)
    {
        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var expansion = new RecordRowExpansion(open);
        var glyph = CreateChevron(expansion.Glyph, depth);
        var container = new Border { Child = open ? build() : null, Visibility = open ? Visibility.Visible : Visibility.Collapsed };
        var expander = new RecordRowExpander(expansion, field.Name, (expanded, first) =>
        {
            if (first)
            {
                container.Child = build();
            }
            container.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            glyph.Glyph = expansion.Glyph;
        });
        Place(grid, expander, row, 0, 3);
        Place(grid, glyph, row, 0, 3);
        Place(grid, CreateNameText(field.Name, depth, false), row, 1, 1);
        Place(grid, value, row, 2, 1);
        Place(grid, container, AddRow(grid), 1, 2);
    }

    /// <summary>The code block: a surface of its own, not a line of the banding. Long lines scroll instead of wrapping.</summary>
    private Border CreateCodeBlock(RecordField field, int depth)
    {
        var code = new CodeView { MaxHeight = CodeBlockMaxHeight };
        // A tall window leaves room for a longer piece of a script.
        code.Loaded += (_, _) => code.MaxHeight = Math.Max(CodeBlockMaxHeight, code.XamlRoot.Size.Height - 260);
        code.LinkInvoked += (_, target) => _invokeLink(target);
        code.Show(field.Value, field.CodeLanguage, CodeLinks);
        if (!string.IsNullOrEmpty(field.Name))
        {
            AutomationProperties.SetName(code, field.Name);
        }
        return new Border
        {
            Child = code,
            Background = _bandBrush,
            BorderBrush = _headerBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(NameInset + (ChildIndent * depth), 2, 8, 8)
        };
    }

    private Border? CreateDetail(RecordField field, int depth) => Details?.Invoke(field) is not { } detail ? null
        : new Border
        {
            Child = detail,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(NameInset + (ChildIndent * depth), 2, 8, 8)
        };

    private Button CreateCopy(string text, string? name)
    {
        var button = new Button
        {
            FontSize = 12,
            MinHeight = 24,
            MinWidth = 0,
            Padding = new Thickness(8, 1, 8, 1),
            Background = _transparentBrush,
            BorderThickness = new Thickness(0)
        };
        _localization.BindShared(button, ContentControl.ContentProperty, "Code.Copy");
        if (name is not null)
        {
            _localization.Bind(button, AutomationProperties.NameProperty, _localization.SharedFormat("Code.CopyNamed", name));
        }
        button.Click += (_, _) => CodeView.Copy(text);
        return button;
    }

    /// <summary>Draws a run of table rows in columns of their own, sized by their longest texts; a text cut short is shown on hover.</summary>
    private void AddTable(Grid grid, RecordField[] fields, int depth, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        var table = new Grid();
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(GutterWidth + NameInset + (ChildIndent * depth)) });
        var columns = fields.Max(field => field.Cells!.Count);
        for (var column = 0; column < columns; column++)
        {
            var longest = fields.Max(field => column < field.Cells!.Count ? field.Cells[column].Length : 0);
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(longest, 6, 30), GridUnitType.Star), MaxWidth = 24 + (longest * 8) });
        }

        foreach (var field in fields)
        {
            var row = AddRow(table);
            var band = new Border();
            Place(table, band, row, 0, columns + 1);
            var node = new RecordBandNode();
            siblings.Add(node);
            bands.Add(node, band);
            for (var column = 0; column < field.Cells!.Count; column++)
            {
                var cell = field.CellLink(column) is { } target ? (FrameworkElement)CreateLink(field, field.Cells[column], target, 0) : CreateCell(field.Cells[column]);
                if (cell is HyperlinkButton { Content: TextBlock text })
                {
                    (text.TextWrapping, text.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
                }
                Place(table, cell, row, column + 1, 1);
            }
        }

        Place(grid, table, AddRow(grid), 0, 3);

        TextBlock CreateCell(string value)
        {
            var cell = CreateValueText(value, true);
            (cell.TextWrapping, cell.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            if (value.Length > 0)
            {
                ToolTipService.SetToolTip(cell, value);
            }
            return cell;
        }
    }

    /// <summary>Draws the final row of a capped list: how many rows exist beyond the ones drawn, and a link to the next page.</summary>
    /// <param name="grid">The list's grid.</param>
    /// <param name="fields">The whole list.</param>
    /// <param name="shown">How many of its rows are drawn.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddMoreRow(Grid grid, IReadOnlyList<RecordField> fields, int shown, int depth, List<RecordBandNode> siblings,
        RecordSectionBands bands)
    {
        // A row the reader sees: it takes a band and its place in the section's alternation.
        var row = AddRow(grid);
        var node = new RecordBandNode();
        var band = new Border();
        Place(grid, band, row, 0, 3);
        siblings.Add(node);
        bands.Add(node, band);
        var text = new TextBlock
        {
            Style = _captionStyle,
            Foreground = _secondaryBrush,
            FontStyle = FontStyle.Italic,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        // Shared's catalog in the display language: its culture formats the numbers, and the text follows a change.
        _localization.Bind(text, TextBlock.TextProperty, catalog => RecordChildCap.Describe(
            SharedStrings.Create(catalog.Culture, _localization.Language.IsPseudoLocalized), fields.Count, shown));
        var more = new HyperlinkButton { Padding = new Thickness(0), MinWidth = 0, MinHeight = 0, VerticalAlignment = VerticalAlignment.Center };
        _localization.Bind(more, ContentControl.ContentProperty,
            _localization.SharedFormat(RecordChildCap.ShowMoreKey, RecordChildCap.NextPage(fields.Count, shown)));
        var line = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Padding = new Thickness(NameInset, RowInset, 8, RowInset)
        };
        line.Children.Add(text);
        line.Children.Add(more);
        Place(grid, line, row, 1, 2);
        more.Click += (_, _) =>
        {
            // The next page takes this row's place; the row definition it leaves holds nothing and takes no height.
            grid.Children.Remove(band);
            grid.Children.Remove(line);
            siblings.Remove(node);
            bands.Remove([node]);
            AddRows(grid, fields, depth, siblings, bands, shown);
            bands.Apply(_bandBrush);
        };
    }

    /// <summary>Draws the row that stands for a filter matching nothing.</summary>
    /// <param name="grid">The list's grid.</param>
    /// <param name="siblings">The banding rows of this list.</param>
    /// <param name="bands">The section's bands.</param>
    private void AddNoMatchRow(Grid grid, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var text = new TextBlock
        {
            Style = _captionStyle,
            Foreground = _secondaryBrush,
            FontStyle = FontStyle.Italic,
            Padding = new Thickness(NameInset, RowInset, 8, RowInset),
            TextWrapping = TextWrapping.Wrap
        };
        _localization.BindShared(text, TextBlock.TextProperty, RecordChildCap.NoMatchKey);
        Place(grid, text, row, 1, 2);
    }

    /// <summary>Draws a heading line inside a list: its name in strong text, a level 4 heading, and its count at the right.</summary>
    private void AddHeadingRow(Grid grid, RecordField field, int depth, List<RecordBandNode> siblings, RecordSectionBands bands)
    {
        var row = AddRow(grid);
        AddBand(grid, row, new RecordBandNode(), siblings, bands);
        var title = new TextBlock
        {
            Text = field.Name,
            Style = _bodyStrongStyle,
            FontSize = TextSize,
            LineHeight = TextLine,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Padding = new Thickness(NameInset + (ChildIndent * depth), RowInset, 12, RowInset)
        };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level4);
        Place(grid, title, row, 1, field.Count is null ? 2 : 1);
        if (field.Count is { } count)
        {
            Place(grid, CreateCount(count), row, 2, 1);
        }
    }

    /// <summary>Creates a count at the right edge of its column, in the display language's digits.</summary>
    private TextBlock CreateCount(int count)
    {
        var text = new TextBlock
        {
            Style = _captionStyle,
            Foreground = _secondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 8, 0),
            IsHitTestVisible = false
        };
        _localization.Bind(text, TextBlock.TextProperty, catalog => count.ToString("N0", catalog.Culture));
        return text;
    }

    /// <summary>Names a folding row by its title and how many items it holds, in the display language.</summary>
    private void BindCountName(DependencyObject expander, string name, int count) =>
        _localization.Bind(expander, AutomationProperties.NameProperty,
            _localization.SharedFormat(count == 1 ? "Records.CountNameOne" : "Records.CountName", name, count));

    /// <summary>Creates a field's name in secondary body text.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="depth">0 for a section's own rows, 1 and up for child rows.</param>
    /// <param name="selectable">False on an expandable row, where the text must pass clicks to the expander.</param>
    /// <returns>The name text.</returns>
    private TextBlock CreateNameText(string name, int depth, bool selectable)
    {
        return new TextBlock
        {
            Text = name,
            Style = _bodyStyle,
            FontSize = TextSize,
            LineHeight = TextLine,
            TextWrapping = TextWrapping.Wrap,
            Foreground = _secondaryBrush,
            Padding = new Thickness(NameInset + (ChildIndent * depth), RowInset, 12, RowInset),
            IsTextSelectionEnabled = selectable,
            IsHitTestVisible = selectable
        };
    }

    /// <summary>Creates a field's value in body text that wraps inside the value column.</summary>
    /// <param name="value">The field's value.</param>
    /// <param name="selectable">False on an expandable row, where the text must pass clicks to the expander.</param>
    /// <returns>The value text.</returns>
    private TextBlock CreateValueText(string value, bool selectable)
    {
        return new TextBlock
        {
            Text = value,
            Style = _bodyStyle,
            FontSize = TextSize,
            LineHeight = TextLine,
            Padding = new Thickness(0, RowInset, 8, RowInset),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = selectable,
            IsHitTestVisible = selectable
        };
    }

    private TextBlock CreateNote(string note) => new()
    {
        Text = note,
        Style = _captionStyle,
        Foreground = _secondaryBrush,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 8, 0)
    };

    /// <summary>Creates a field's value with the bar or color it carries.</summary>
    private FrameworkElement CreateValue(RecordField field)
    {
        var text = CreateValueText(field.Value, true);
        if (string.IsNullOrEmpty(field.Name))
        {
            (text.Padding, text.LineHeight) = (new Thickness(NameInset, RowInset, 8, RowInset), ProseLine);
        }
        FrameworkElement? mark = field switch
        {
            { Meter: { Maximum: > 0 } meter } => MeterBar.Create(field.Name, meter.Value, meter.Maximum),
            { Color: { } color } => new Border
            {
                Width = 28,
                Height = 16,
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = _headerBrush,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color))
            },
            { Note: { Length: > 0 } note } => CreateNote(note),
            _ => null
        };
        if (mark is null)
        {
            return text;
        }
        bool bar = field.Meter is not null;
        if (!bar)
        {
            AutomationProperties.SetAccessibilityView(mark, AccessibilityView.Raw);
        }
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.Margin = new Thickness(0, 0, 8, 0);
        if (!bar)
        {
            return new TrailingMarkPanel(text, mark);
        }
        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 188 });
        Grid.SetColumn(mark, 1);
        line.Children.Add(text);
        line.Children.Add(mark);
        return line;
    }

    /// <summary>Creates a field's name or value as a link that reports the field's target when invoked.</summary>
    /// <param name="field">The linked field.</param>
    /// <param name="text">The linked text.</param>
    /// <param name="target">The field's non-null target.</param>
    /// <param name="left">The text's distance from its column's left edge.</param>
    /// <returns>The link, named by its text for assistive technology.</returns>
    private HyperlinkButton CreateLink(RecordField field, string text, object target, double left)
    {
        var link = new HyperlinkButton
        {
            Content = new TextBlock
            {
                Text = text,
                Style = _bodyStyle,
                FontSize = TextSize,
                LineHeight = TextLine,
                TextWrapping = TextWrapping.Wrap
            },
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = _transparentBrush,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(0),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(left, RowInset, 8, RowInset)
        };
        AutomationProperties.SetName(link, text);
        if (!string.IsNullOrEmpty(field.LinkToolTip))
        {
            ToolTipService.SetToolTip(link, field.LinkToolTip);
            AutomationProperties.SetHelpText(link, field.LinkToolTip);
        }

        link.Click += (_, _) => _invokeLink(target);
        return link;
    }
}
