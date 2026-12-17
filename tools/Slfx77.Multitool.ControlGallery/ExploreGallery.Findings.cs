// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private FindingReview? _findings;

    private Grid Unused() => (_findings ??= new FindingReview(this)).View;

    private sealed partial class FindingReview : IAsyncDisposable
    {
        private sealed record Reference(string Editor, string Type, string Field, string Id);
        private sealed record Missing(string Path, Reference[] Sources, bool Loose, string? Comparison);
        private sealed record Voice(string Path, string Archive, string Line, int Offset, int Bytes, string Sha256);
        private sealed record Sample(int Records, int BaseFiles, int LooseFiles, string[] Types, Missing[] Missing, Voice[] Voices);
        private sealed record Category(string Key, string Label, string[] Columns, Row[] Rows);
        private sealed record Finding(string Path, Voice? Clip = null, Missing? Missing = null);
        private sealed record Analysis(bool Loose, bool Compare, bool Voice, bool Paths);

        private readonly ExploreGallery _owner;
        private readonly Sample? _sample;
        private readonly string? _problem;
        // ExploreGallery disposes registered workspaces and tables. The table owns its current binding.
        private readonly BrowserWorkspace _workspace;
        private readonly ItemTable _table = new();
        private readonly TextBox _filter = new() { PlaceholderText = "Find a group", MinWidth = 0 };
        private readonly TextBox _search = new() { PlaceholderText = "Search entries", MinWidth = 0 };
        private readonly ListView _groups = new();
        private readonly Dictionary<Row, Finding> _evidence = [];
        private readonly TextBlock _summary = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _counts = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _noGroups = Label("No matching groups.", "ExploreMetadataStyle");
        private readonly ComboBox _scope = Options("Unused.Scope", "Scope", ["Base archives", "Base + loose files"]);
        private readonly CheckBox _compare = new() { Content = "Compare with Fallout 3" };
        private readonly Button _configure = new() { Content = "Analysis options" };
        private readonly Button _export = new() { Content = "Export" };
        private readonly ExploreInspector _inspector;
        private ItemTableBinding<Row>? _binding;
        private Analysis _options;
        private Category? _group;
        private Row? _selected;
        private bool _updating;
        private ContentDialog? _dialog;

        public Grid View { get; }

        public FindingReview(ExploreGallery owner)
        {
            _owner = owner;
            try
            {
                _sample = owner.PrivateModel<Sample>("unused");
                if (_sample is not null && _sample is not { Voices: not null, Missing: not null, Types: not null })
                {
                    _sample = null;
                    _problem = "The private review index is incomplete.";
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                _problem = "Private review index unavailable. " + e.Message;
            }
            _workspace = owner.Workspace("Unused", "Findings", "Details", .38, .56);
            _workspace.BrowserContent = WithToolbar(_filter, WithFooter(WithToolbar(_noGroups, _groups), _counts));
            _workspace.BrowserHeader = Label("Findings", "ExploreSectionHeadingStyle");
            _table.Gallery.ItemsView.Padding = new Thickness(0, 8, 0, 8);
            owner._tables.Add(_table);
            _workspace.PreviewContent = WithToolbar(_summary, WithFooter(_table, _status));
            _inspector = new ExploreInspector("Finding inspector", "Unused.Inspector",
                ("Details", _details), ("Contents", _contents), ("Export", _output));
            _workspace.InspectorContent = _inspector;
            _inspector.SelectionChanged += (_, _) =>
            {
                if (_inspector.SelectedIndex != 0) { Pause(); }
            };
            _workspace.InspectorPanel.CollapsedChanged += (_, _) =>
            {
                if (_workspace.InspectorPanel.IsCollapsed) { Pause(); }
            };
            _workspace.Unloaded += (_, _) => Pause();
            View = WithToolbar(Commands(), _workspace);
            View.RowSpacing = 0;
            AutomationProperties.SetAutomationId(_configure, "Unused.Options");
            AutomationProperties.SetAutomationId(_compare, "Unused.Compare");
            AutomationProperties.SetAutomationId(_filter, "Unused.Groups.Search");
            AutomationProperties.SetAutomationId(_groups, "Unused.Groups");
            AutomationProperties.SetAutomationId(_search, "Unused.Search");
            AutomationProperties.SetAutomationId(_table, "Unused.Results");
            AutomationProperties.SetAutomationId(_summary, "Unused.Summary");
            AutomationProperties.SetAutomationId(_status, "Unused.Status");
            AutomationProperties.SetAutomationId(_export, "Unused.Export");

            _configure.Click += async (_, _) => await ConfigureAsync();
            _export.Click += (_, _) =>
            {
                Pause();
                _workspace.InspectorPanel.SetCollapsed(false);
                _inspector.Select(2);
            };
            _groups.SelectionChanged += (_, _) =>
            {
                if (!_updating && _groups.SelectedItem is ListViewItem { Tag: Category group }) { ShowGroup(group); }
            };
            _filter.TextChanged += (_, _) => FilterGroups();
            _search.TextChanged += (_, _) =>
            {
                if (!_updating) { _binding?.Projection.SetSearch(_search.Text); }
            };
            bool paths = _sample is { Missing.Length: > 0 } && _sample.Missing.All(item => item.Sources.Length > 0);
            _options = new Analysis(paths, paths, true, paths);
            _scope.SelectionChanged += (_, _) =>
            {
                if (!_updating) { Apply(_options with { Loose = _scope.SelectedIndex == 1 }); }
            };
            _compare.Click += (_, _) => Apply(_options with { Compare = _compare.IsChecked == true });
            Apply(_options);
        }

        private Grid Commands()
        {
            var bar = new Grid { Style = StyleFor("ExploreAssetCommandBarStyle"), ColumnSpacing = 8 };
            var controls = ToolBar(_configure, _scope, _compare);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(_search, 1);
            Grid.SetColumn(_export, 2);
            _scope.Width = 172;
            _search.VerticalAlignment = _export.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(controls);
            bar.Children.Add(_search);
            bar.Children.Add(_export);
            bar.SizeChanged += (_, args) =>
            {
                bool compact = args.NewSize.Width < 790;
                bar.RowSpacing = compact ? 8 : 0;
                Grid.SetColumnSpan(controls, compact ? 3 : 1);
                Grid.SetRow(_search, compact ? 1 : 0);
                Grid.SetColumn(_search, compact ? 0 : 1);
                Grid.SetColumnSpan(_search, compact ? 2 : 1);
                Grid.SetRow(_export, compact ? 1 : 0);
            };
            return bar;
        }

        private static Grid WithFooter(FrameworkElement body, FrameworkElement footer)
        {
            var grid = new Grid { RowSpacing = 8 };
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(footer, 1);
            grid.Children.Add(body);
            grid.Children.Add(footer);
            return grid;
        }

        private static string Kind(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".kf" => "Animations",
            ".nif" => "Meshes",
            ".dds" => "Textures",
            _ => "Sounds"
        };

        private Row Recording(string[] cells)
        {
            var clip = _sample?.Voices.FirstOrDefault(v => v.Line == cells[2] &&
                string.Equals(Path.GetFileName(v.Path), cells[0], StringComparison.OrdinalIgnoreCase));
            var row = new Row(cells, "Cut voice line", cells[0], []);
            _evidence.Add(row, new Finding(clip?.Path ?? cells[0], clip));
            return row;
        }

        private Row MissingFile(Missing item)
        {
            var first = item.Sources[0];
            var name = Path.GetFileName(item.Path);
            List<string> cells = [name, first.Editor, first.Id, first.Type];
            if (_options.Compare) { cells.Add(item.Comparison is null ? "No match" : "Found"); }
            var row = new Row(cells.ToArray(), "Missing file", name, []);
            _evidence.Add(row, new Finding(item.Path, Missing: item));
            return row;
        }

        private void Apply(Analysis options)
        {
            var key = _group?.Key;
            string? path = _selected is null ? null : _evidence[_selected].Path;
            _updating = true;
            _options = options;
            _scope.SelectedIndex = options.Loose ? 1 : 0;
            _scope.IsEnabled = _compare.IsEnabled = options.Paths;
            _compare.IsChecked = options.Compare;
            // Release the old column and search delegates before replacing their evidence index.
            _binding = null;
            _table.Unbind();
            _groups.Items.Clear();
            _evidence.Clear();
            var rows = options.Paths && _sample is not null
                ? _sample.Missing.Where(m => !options.Loose || !m.Loose).Select(MissingFile).ToArray() : Array.Empty<Row>();
            var matches = rows.Where(r => _evidence[r].Missing?.Comparison is not null).ToArray();
            var columns = new List<string> { "File", "Editor ID", "Form ID", "Type" };
            if (options.Compare) { columns.Add("Fallout 3"); }
            List<string> totals = ["Tier 1 sample"];
            if (options.Voice)
            {
                var clips = _owner._data.Findings.Select(Recording).ToArray();
                AddGroup(new Category("Voice", "Voice · cut lines", ["File", "Voice type", "Line ID", "Size"], clips));
                totals.Add($"{clips.Length} unused recordings");
            }
            if (options.Paths)
            {
                totals.Add($"{rows.Length} missing paths");
                AddGroup(new Category("Missing", "All missing", columns.ToArray(), rows));
                foreach (string kind in new[] { "Meshes", "Animations", "Textures", "Sounds" })
                {
                    AddGroup(new Category(kind, kind, columns.ToArray(),
                        rows.Where(r => Kind(_evidence[r].Path) == kind).ToArray()));
                }
                if (options.Compare)
                {
                    totals.Add($"{matches.Length} found in Fallout 3");
                    AddGroup(new Category("Matches", "Found in Fallout 3", columns.ToArray(), matches));
                }
            }
            _summary.Text = string.Join(" · ", totals);
            _counts.Text = FileCount(options.Loose);
            if (_groups.Items.Count == 0)
            {
                _updating = false;
                _group = null;
                _status.Text = "No entries in this scope.";
                Inspect(null);
                return;
            }
            var items = _groups.Items.Cast<ListViewItem>().Where(i => i.Tag is Category);
            var current = items.FirstOrDefault(i => ((Category)i.Tag).Key == key);
            if (current is null) { _filter.Text = ""; }
            current ??= items.First();
            _groups.SelectedItem = current;
            FilterGroups();
            _updating = false;
            ShowGroup((Category)current.Tag, path);
        }

        private static string Section(Category group) => group.Key switch
        {
            "Voice" => "Unused files",
            "Matches" => "Comparison",
            _ => "Missing files"
        };

        private void AddGroup(Category group)
        {
            if (group.Rows.Length == 0) { return; }
            string heading = Section(group);
            if (!_groups.Items.Cast<ListViewItem>().Any(i => i.Tag is string title && title == heading))
            {
                _groups.Items.Add(new ListViewItem
                {
                    Content = Label(heading, "ExploreMetadataStyle"), Tag = heading, MinHeight = 24,
                    IsEnabled = false, IsTabStop = false, Padding = new Thickness(6, 8, 4, 0)
                });
            }
            var label = Label(group.Label);
            var count = Label(group.Rows.Length.ToString("N0", System.Globalization.CultureInfo.CurrentCulture), "ExploreMetadataStyle");
            count.VerticalAlignment = VerticalAlignment.Center;
            var content = new Grid { ColumnSpacing = 6 };
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(count, 1);
            content.Children.Add(label);
            content.Children.Add(count);
            var item = new ListViewItem
            {
                Content = content, Tag = group, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 5, 8, 5)
            };
            AutomationProperties.SetName(item, $"{group.Label}, {count.Text}");
            AutomationProperties.SetAutomationId(item, "Unused.Group." + group.Key);
            _groups.Items.Add(item);
        }

        private void FilterGroups()
        {
            int found = 0;
            ListViewItem? heading = null;
            foreach (ListViewItem item in _groups.Items)
            {
                if (item.Tag is not Category group)
                {
                    heading = item;
                    heading.Visibility = Visibility.Collapsed;
                    continue;
                }
                string section = Section(group);
                bool match = (section + " " + group.Label).Contains(_filter.Text, StringComparison.OrdinalIgnoreCase);
                item.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                if (match)
                {
                    if (heading is not null) { heading.Visibility = Visibility.Visible; }
                    found++;
                }
            }
            _noGroups.Visibility = found == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowGroup(Category group, string? keep = null)
        {
            bool change = group.Key != _group?.Key;
            _updating = true;
            _group = group;
            _selected = null;
            if (change)
            {
                _search.Text = "";
                _inspector.Select(0);
            }
            _search.PlaceholderText = "Find in " + group.Label;
            var columns = group.Columns.Select((caption, index) =>
                new TableColumn<Row>("column" + index, "Gallery.Column." + caption.Replace(" ", ""),
                    caption == "Size" ? TableColumnKind.Number : TableColumnKind.Text,
                    r => caption == "Size" ? SizeInBytes(r) : r.Cells[index])
                {
                    Width = double.NaN, Star = false, MinWidth = 44, Text = r => r.Cells[index], ToolTip = r => r.Cells[index]
                }).ToArray();
            var binding = _table.Bind(columns, new TableRows(group.Rows), new TableOptions(), _owner._localization,
                searchFields: r => r.Cells.Append(_evidence[r].Path).Concat(_evidence[r].Missing?.Sources.Select(s =>
                    $"{s.Editor} {s.Type} {s.Id} {s.Field}") ?? []));
            _binding = binding;
            binding.Projection.SetSearch(_search.Text);
            binding.SelectionChanged += (_, row) =>
            {
                if (!_updating && _binding == binding) { Inspect(row); }
            };
            binding.Projection.ProjectionChanged += (_, _) =>
            {
                if (!_updating && _binding == binding) { RefreshSelection(_selected); }
            };
            _updating = false;
            var preferred = group.Rows.FirstOrDefault(r => _evidence[r].Path == keep);
            if (change && group.Key == "Voice") { preferred = group.Rows.FirstOrDefault(r => r.Cells[2] == "00C01892"); }
            RefreshSelection(preferred);
        }

        private int SizeInBytes(Row row)
        {
            if (_evidence[row].Clip is { } clip) { return clip.Bytes; }
            return int.TryParse(row.Cells[3].Split(' ')[0], out int kb) ? kb * 1024 : 0;
        }

        private Row[] VisibleRows() => _binding!.Projection.Rows.Select(r => r.Item).ToArray();

        private void RefreshSelection(Row? row)
        {
            var shown = VisibleRows();
            _status.Text = $"{shown.Length} of {_group!.Rows.Length} entries";
            if (row is null || !shown.Contains(row)) { row = shown.FirstOrDefault(); }
            _binding!.SelectedItem = row;
            if (row == _selected && row is not null) { UpdateExport(); }
            else { Inspect(row); }
        }
    }
}
