// SPDX-License-Identifier: 0BSD
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Tables;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Results are projections of the same ranges as the legend, offset picker and Save asset.
    private sealed class RawResults
    {
        private readonly FileRows<FileRegion> _rows = new();
        private readonly ItemTableBinding<FileRegion> _binding;
        private readonly DropDownButton _filter = new() { Content = "File types" };
        private readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _toggle = new() { Content = "Hide files" };
        private readonly ColumnDefinition _divider = new() { Width = new GridLength(1) };
        private readonly ColumnDefinition _files = new() { Width = new GridLength(458) };
        private readonly RowDefinition _lower = new() { Height = new GridLength(0) };
        private readonly GridSplitter _splitter = new() { Style = (Style)Application.Current.Resources["ExploreColumnSplitterStyle"] };
        private readonly Grid _viewer;
        private readonly TextBox _search = new() { PlaceholderText = "Filter carved files", MinWidth = 0 };
        private FileRegion? _selected;
        private readonly Grid _content;
        private readonly HashSet<string> _hidden = [];
        private FileRegion[] _all = [];
        private bool _updating;
        private bool _stacked;
        private bool _shown = true;
        private double _width = 458;

        public Grid View { get; } = new();

        public RawResults(ExploreGallery gallery, HexView hex, ComboBox regions, Button save, TextBlock message,
            Action<FileRegion, long> seek, Action<string> feedback)
        {
            AutomationProperties.SetAutomationId(_filter, "BethesdaFile.FileTypes");
            AutomationProperties.SetAutomationId(_toggle, "BethesdaFile.ToggleFiles");
            AutomationProperties.SetAutomationId(save, "BethesdaFile.SaveAsset");
            AutomationProperties.SetAutomationId(_search, "BethesdaFile.FilterFiles");
            AutomationProperties.SetName(_search, "Filter carved files");
            AutomationProperties.SetAutomationId(_count, "BethesdaFile.FileCount");
            _search.TextChanged += (_, _) => Refresh();
            _viewer = BytePane(hex, regions, save, message);
            var table = new ItemTable();
            gallery._tables.Add(table);
            _binding = table.Bind<FileRegion>(
            [
                new("offset", "Gallery.Column.Sourceoffset", TableColumnKind.Text, r => $"0x{r.Offset:X8}") { Width = 121 },
                // Align the displayed string with the caption. Sort by the original byte count.
                new("size", "Gallery.Column.Size", TableColumnKind.Text, r => r.Length) { Width = 88, Text = SizeText },
                new("type", "Gallery.Column.Type", TableColumnKind.Text, r => r.AssetType) { Width = 72 },
                new("file", "Gallery.Column.FileName", TableColumnKind.Text, r => r.Filename) { MinWidth = 165, Star = true }
            ], _rows, new TableOptions(), gallery._localization);
            _binding.SelectionChanged += (_, item) =>
            {
                if (!_updating && item is not null) { seek(item, item.Offset); }
            };
            static MenuFlyoutItem Entry(string title, Action run)
            {
                var item = new MenuFlyoutItem { Text = title };
                item.Click += (_, _) => run();
                return item;
            }
            void Copy(string value)
            {
                try
                {
                    var data = new DataPackage();
                    data.SetText(value);
                    Clipboard.SetContent(data);
                    feedback("Copied " + value);
                }
                catch (Exception error) { feedback(error.Message); }
            }
            _binding.ContextRequested += (_, args) =>
            {
                var row = args.Item;
                args.Items.Add(Entry("Go to start", () => seek(row, row.Offset)));
                args.Items.Add(Entry("Go to end", () => seek(row, row.Offset + Math.Max(0, row.Length - 16))));
                args.Items.Add(new MenuFlyoutSeparator());
                args.Items.Add(Entry("Copy offset", () => Copy($"0x{row.Offset:X8}")));
                if (row.Filename is { } name) { args.Items.Add(Entry("Copy filename", () => Copy(name))); }
            };
            var bar = new Grid { ColumnSpacing = 8, RowSpacing = 6, Padding = new Thickness(12, 8, 12, 8) };
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var title = Label("Carved files", "ExploreSectionHeadingStyle");
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_count, 1);
            Grid.SetColumn(_filter, 2);
            Grid.SetRow(_search, 1);
            Grid.SetColumnSpan(_search, 3);
            bar.Children.Add(title);
            bar.Children.Add(_count);
            bar.Children.Add(_filter);
            bar.Children.Add(_search);
            _content = WithToolbar(bar, table);
            _content.RowSpacing = 0;
            View.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 500 });
            View.ColumnDefinitions.Add(_divider);
            View.ColumnDefinitions.Add(_files);
            View.RowDefinitions.Add(new RowDefinition());
            View.RowDefinitions.Add(_lower);
            View.Children.Add(_viewer);
            View.Children.Add(_splitter);
            View.Children.Add(_content);
            Grid.SetColumn(_splitter, 1);
            Grid.SetColumn(_content, 2);
            View.SizeChanged += (_, e) =>
            {
                bool stack = e.NewSize.Width < 1000;
                if (stack == _stacked) { return; }
                RememberWidth();
                _stacked = stack;
                Layout();
            };
            _toggle.Click += (_, _) =>
            {
                RememberWidth();
                _shown = !_shown;
                Layout();
            };
        }

        // The commands belong to the byte pane. Keep both panes on the same top inset,
        // even as the splitter moves or the results move below the hex viewer.
        private Grid BytePane(HexView hex, ComboBox regions, Button save, TextBlock message)
        {
            var row = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
            var label = Label("Region");
            label.VerticalAlignment = VerticalAlignment.Center;
            foreach (var control in new Control[] { regions, save, _toggle })
            {
                control.MinWidth = 0;
                control.HorizontalAlignment = HorizontalAlignment.Stretch;
                control.VerticalAlignment = VerticalAlignment.Center;
            }
            row.Children.Add(label);
            row.Children.Add(regions);
            row.Children.Add(save);
            row.Children.Add(_toggle);
            Grid.SetColumn(regions, 1);
            void FitCommands(double width)
            {
                bool narrow = width < 560;
                double labelWidth = width <= 380 ? 90 : narrow ? 104 : 80;
                if (row.ColumnDefinitions.Count > 0 && row.ColumnDefinitions[0].Width.Value == labelWidth) return;
                label.FontSize = save.FontSize = _toggle.FontSize = width <= 380 ? 12 : 14;
                row.ColumnDefinitions.Clear();
                row.RowDefinitions.Clear();
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                if (narrow) row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                if (!narrow)
                {
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                }
                Grid.SetColumn(save, narrow ? 0 : 2);
                Grid.SetColumn(_toggle, narrow ? 1 : 3);
                Grid.SetRow(save, narrow ? 1 : 0);
                Grid.SetRow(_toggle, narrow ? 1 : 0);
            }
            FitCommands(560);
            row.SizeChanged += (_, e) => FitCommands(e.NewSize.Width);
            var commands = new StackPanel { Spacing = 6 };
            commands.Children.Add(row);
            commands.Children.Add(message);
            var pane = WithToolbar(commands, hex);
            pane.Padding = new Thickness(12, 8, 12, 0);
            pane.RowSpacing = 6;
            return pane;
        }

        private static string SizeText(FileRegion item) =>
            item.Length < 1024 ? $"{item.Length} B" : $"{item.Length / 1024d:F2} KB";

        private void Refresh()
        {
            if (_updating) { return; }
            var query = _search.Text.Trim();
            bool Match(FileRegion row) => query.Length == 0 ||
                (row.Filename ?? row.Label).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.AssetType.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                SizeText(row).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                $"0x{row.Offset:X8}".Contains(query, StringComparison.OrdinalIgnoreCase);

            _updating = true;
            try
            {
                _rows.Show(_all.Where(r => !_hidden.Contains(r.AssetType) && Match(r)).ToArray());
                _count.Text = $"{_rows.Roots.Count} of {_all.Length}";
            }
            finally { _updating = false; }
            Select(_selected);
        }

        private void RememberWidth()
        {
            if (!_stacked && _shown && _files.ActualWidth >= 320) { _width = _files.ActualWidth; }
        }

        private void Layout()
        {
            var split = _shown && !_stacked;
            _toggle.Content = _shown ? "Hide files" : "Show files";
            _splitter.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
            _content.Visibility = _shown ? Visibility.Visible : Visibility.Collapsed;
            View.ColumnDefinitions[0].MinWidth = split ? 500 : 0;
            _files.MinWidth = split ? 320 : 0;
            _files.Width = new GridLength(split ? Math.Min(_width, Math.Max(320, View.ActualWidth - 500)) : 0);
            _divider.Width = new GridLength(split ? 1 : 0);
            _lower.Height = new GridLength(_shown && _stacked ? 0.6 : 0, GridUnitType.Star);
            Grid.SetColumnSpan(_viewer, split ? 1 : 3);
            Grid.SetColumn(_content, split ? 2 : 0);
            Grid.SetColumnSpan(_content, split ? 1 : 3);
            Grid.SetRow(_content, split ? 0 : 1);
        }

        public void Select(FileRegion? row)
        {
            if (_updating) { return; }
            _updating = true;
            _selected = row;
            try { _binding.SelectedItem = row is not null && _rows.Roots.Contains(row) ? row : null; }
            finally { _updating = false; }
        }

        public void Load(FileRegion[] regions)
        {
            _selected = null;
            _all = regions.Where(r => r.Kind == "asset").ToArray();
            _hidden.Clear();
            _search.Text = "";
            var flyout = new Flyout();
            var checks = new List<CheckBox>();
            void All(bool state)
            {
                _updating = true;
                try { foreach (var check in checks) { check.IsChecked = state; } }
                finally { _updating = false; }
                Filter();
            }
            void Filter()
            {
                if (_updating) { return; }
                _hidden.Clear();
                foreach (var check in checks.Where(c => c.IsChecked != true)) { _hidden.Add((string)check.Tag); }
                _filter.Content = _hidden.Count == 0 ? "File types" : $"File types ({_hidden.Count} hidden)";
                Refresh();
            }
            var list = Column(ToolButtons(Command("Select all", () => All(true)), Command("Select none", () => All(false))));
            foreach (var group in _all.GroupBy(r => r.Category ?? "Textures").OrderBy(g => g.Key))
            {
                list.Children.Add(Label(group.Key, "ExploreSectionHeadingStyle"));
                foreach (var type in group.GroupBy(r => r.AssetType).OrderBy(g => g.Key))
                {
                    var box = new CheckBox { Content = $"{type.Key} ({type.Count()})", Tag = type.Key, IsChecked = true };
                    box.Checked += (_, _) => Filter();
                    box.Unchecked += (_, _) => Filter();
                    checks.Add(box);
                    list.Children.Add(box);
                }
            }
            flyout.Content = new ScrollViewer { Content = list, MaxHeight = 380 };
            _filter.Flyout = flyout;
            Filter();
        }
    }
}
