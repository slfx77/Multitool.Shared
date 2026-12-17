using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private readonly List<ItemTable> _tables = [];

    private sealed class TableRows(Row[] rows) : ITableRows<Row>
    {
        public IReadOnlyList<Row> Roots => rows;
        public bool CanExpand(Row row) => false;
        public ValueTask<IReadOnlyList<Row>> ChildrenAsync(Row row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<Row>>([]);
        public bool CanCheck(Row row) => false;
        public string? CheckBlockedReason(Row row) => null;
        public TableStatus? Status(Row row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }

    private BrowserWorkspace Records(Table[] tables, string id, string title)
    {
        var samplePanel = id != "Records";
        var view = Workspace(id, title, "Details", samplePanel ? .46 : null, samplePanel ? .61 : null);
        var recordInspector = id == "Records" ? new RecordInspector(this, view) : null;
        var table = new ItemTable();
        // The workspace already insets the table. Keep the cell padding and the vertical focus gutter.
        table.Gallery.ItemsView.Padding = new Thickness(0, 8, 0, 8);
        _tables.Add(table);
        var search = new TextBox();
        if (recordInspector is not null)
        {
            AutomationProperties.SetAutomationId(search, "Records.Search");
            AutomationProperties.SetAutomationId(table, "Records.Table");
        }
        ItemTableBinding<Row>? binding = null;
        if (recordInspector is null)
        {
            view.PreviewHeader = search;
            view.PreviewContent = table;
            search.TextChanged += (_, _) => binding?.Projection.SetSearch(search.Text);
        }
        void BindGrid(Table sample)
        {
            var columns = sample.Columns.Select((caption, column) =>
            {
                var (width, minimum, star) = samplePanel
                    ? (double.NaN, 44d, false)
                    : RecordColumnSize(sample, column);
                return new TableColumn<Row>("column" + column, "Gallery.Column." + caption.Replace(" ", ""),
                    TableColumnKind.Text,
                    row => row.Cells[column])
                {
                    Star = star,
                    MinWidth = minimum,
                    Width = width,
                    ToolTip = row => row.Cells[column]
                };
            }).ToArray();
            var rows = sample.Rows;
            if (recordInspector is { Simple: true })
            {
                columns = [columns[0] with { Width = 1, Star = true, Sortable = false }];
                rows = recordInspector.OrderRows(sample);
            }
            binding = table.Bind(columns, new TableRows(rows), new TableOptions(), _localization,
                searchFields: row => samplePanel ? row.Cells :
                    row.Cells.Concat(row.Fields.Where(pair => pair[0] == "Editor ID").Select(pair => pair[1])).ToArray());
            recordInspector?.Bind(sample, binding);
            if (search.Text.Length != 0) binding.Projection.SetSearch(search.Text);
            binding.SelectionChanged += (_, row) =>
            {
                if (recordInspector is not null) { recordInspector.Select(row); return; }
                if (row is null)
                {
                    view.InspectorHeader = Label("Details", "ExploreSectionHeadingStyle");
                    view.InspectorContent = null;
                    return;
                }
                if (samplePanel) InspectSample(view, id, sample, row);
                else Inspect(view, row.Title, row.Subtitle, row.Fields);
            };
        }
        if (recordInspector is not null) recordInspector.BindGrid = BindGrid;
        var types = Picker(tables.Select(t => t.Label), index =>
        {
            var sample = tables[index];
            search.PlaceholderText = "Find in " + sample.Label;
            search.Text = string.Empty;
            BindGrid(sample);
            var first = binding!.Projection.Rows[0].Item;
            binding.SelectedItem = first;
            if (recordInspector is not null) recordInspector.Select(first);
            else if (samplePanel) InspectSample(view, id, sample, first);
            else Inspect(view, first.Title, first.Subtitle, first.Fields);
        });
        if (samplePanel)
        {
            var filter = new TextBox { PlaceholderText = "Find a source", MinWidth = 0 };
            AutomationProperties.SetAutomationId(filter, "Gallery." + id + ".SearchSources");
            filter.TextChanged += (_, _) =>
            {
                for (int i = 0; i < types.Items.Count; i++)
                    ((ListViewItem)types.Items[i]).Visibility = tables[i].Label.Contains(filter.Text, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible : Visibility.Collapsed;
            };
            view.BrowserContent = WithToolbar(filter, types);
        }
        else
        {
            view.BrowserContent = types;
            for (int i = 0; i < tables.Length; i++)
                AutomationProperties.SetAutomationId((ListViewItem)types.Items[i], "Records.Type." + tables[i].Label);
            recordInspector!.Attach(search, table, chosen => types.SelectedIndex = Array.IndexOf(tables, chosen));
            void Open(string label, string form, string? target = null)
            {
                var kind = tables.FirstOrDefault(t => t.Label == label);
                if (kind?.Rows.FirstOrDefault(r => r.Fields.Any(f => f[0] == "Form ID" && f[1] == form)) is { } row)
                {
                    recordInspector.OpenRow(kind, row, target);
                }
            }
            _openTerminalRecord = form => Open("Terminals", form);
            _openActorRecord = form => Open("Actors", form);
            _openScriptRecord = form => Open("Scripts", form);
            _openInventoryItem = (form, item) => Open("Actors", form, item);
        }
        types.SelectedIndex = 0;
        return view;
    }

    private static (double Width, double Minimum, bool Star) RecordColumnSize(Table table, int column)
    {
        // Follow the concept's proportions. Level includes player multipliers, Health only a short number.
        // At narrow widths the table can scroll before those two columns clip their values.
        if (table.Label == "Actors")
        {
            switch (table.Columns[column])
            {
                case "Name": return (33, 98, true);
                case "Level": return (16, 92, true);
                case "Health": return (10, 58, true);
                case "Class": return (40, 112, true);
                case "Race": return (115, 95, false);
            }
        }

        if (table.Label == "Scripts")
        {
            return column switch
            {
                0 => (1, 182, true),
                2 or 3 or 5 => (104, 96, false),
                _ => (84, 72, false)
            };
        }
        if (table.Label == "Weapons" && column == 0) return (1, 164, true);
        return column switch
        {
            0 => (1.5, 98, true),
            3 => (1, 56, true),
            _ => (76, 56, false)
        };
    }

    private BrowserWorkspace Layouts()
    {
        if (TerminalSources is { } sources) return TerminalLayouts(sources);
        var view = Workspace("Layouts", "Terminals", "Document details", browserShare: .375);
        var heading = Label("", "ExploreSectionHeadingStyle");
        var text = new TextBlock
        {
            FontFamily = new FontFamily("Consolas"), FontSize = 16, TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 33, 231, 121)),
            IsTextSelectionEnabled = true, LineHeight = 24
        };
        var display = new Border
        {
            Child = Scroll(text), Background = new SolidColorBrush(Colors.Black),
            Padding = new Thickness(18), Height = 440
        };
        var position = Label("", "ExploreMetadataStyle");
        position.VerticalAlignment = VerticalAlignment.Center;
        var terminal = _data.Terminals[5];
        int page = 0;
        var previous = new Button { Content = "Previous" };
        var next = new Button { Content = "Next" };
        previous.Click += (_, _) => Show(page - 1);
        next.Click += (_, _) => Show(page + 1);
        void Show(int index)
        {
            page = index;
            text.Text = terminal.Pages[index];
            previous.IsEnabled = index > 0;
            next.IsEnabled = index + 1 < terminal.Pages.Length;
            position.Text = $"{index + 1} / {terminal.Pages.Length}";
        }
        var pager = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        pager.Children.Add(previous);
        pager.Children.Add(position);
        pager.Children.Add(next);
        var center = new StackPanel { Spacing = 12 };
        view.PreviewHeader = heading;
        center.Children.Add(display);
        center.Children.Add(pager);
        view.PreviewContent = Scroll(center);
        var list = new ListView
        {
            ItemContainerStyle = StyleFor("ExploreLayoutEntryItemStyle"),
            ItemTemplate = (DataTemplate)Application.Current.Resources["ExploreLayoutEntryTemplate"],
            ItemsSource = _data.Terminals.Select(t => new LayoutEntry("TERM", t.Subtitle, t.Title, t.Subtitle)).ToArray()
        };
        AutomationProperties.SetAutomationId(list, "Layouts.List");
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0)
            {
                return;
            }

            terminal = _data.Terminals[list.SelectedIndex];
            heading.Text = terminal.Title;
            var lines = terminal.Fields.Count(field => int.TryParse(field[0], out _));
            var summary = lines == 1 ? "Terminal \u00B7 1 menu line" : $"Terminal \u00B7 {lines} menu lines";
            Inspect(view, "Document details", summary, terminal.Fields);
            Show(0);
        };
        list.SelectedIndex = 5;
        view.BrowserContent = list;
        return view;
    }
}
