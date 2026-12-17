// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record OperationFixtures(ArchiveRoot[] Roots, DemoInstall[] Installations,
        Dictionary<string, string[]> Components, string[] Executables, string[] Configuration);
    private sealed record ArchiveRoot(string Title, string Folder, DemoArchive[] Archives);
    private sealed record DemoArchive(string Path, string Type, string? Parent, bool Done, string? Error);
    private sealed record DemoInstall(string Title, string Folder, Dictionary<string, string> Files);
    private readonly OperationFixtures _operations = Read<OperationFixtures>("OperationFixtures");
    private readonly OperationPlayback _operationPlayback = new();
    private string? _operationPage;

    // Drive the sample on the UI thread, including a synchronous stop when its page is hidden.
    private sealed class OperationPlayback
    {
        private readonly DispatcherTimer _timer = new();
        private IEnumerator<Action>? _steps;
        private Action<bool>? _finish;
        public bool Running => _steps is not null;

        public OperationPlayback() => _timer.Tick += (_, _) => Tick();
        public void Start(IEnumerable<Action> steps, Action<bool> finish, int milliseconds)
        {
            if (Running) return;
            _steps = steps.GetEnumerator();
            _finish = finish;
            _timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
            _timer.Start();
            Tick();
        }
        private void Tick()
        {
            if (_steps?.MoveNext() == true) _steps.Current();
            else Finish(false);
        }
        public void Cancel() { if (Running) Finish(true); }
        private void Finish(bool canceled)
        {
            _timer.Stop();
            _steps?.Dispose();
            _steps = null;
            var finish = _finish;
            _finish = null;
            finish?.Invoke(canceled);
        }
    }

    private sealed record OperationLine(string[] Cells);
    private sealed class OperationRows : ITableRows<OperationLine>
    {
        public IReadOnlyList<OperationLine> Roots { get; private set; } = [];
        public event EventHandler? RowsChanged;
        public void Set(IEnumerable<string[]> rows)
        {
            Roots = rows.Select(row => new OperationLine(row)).ToArray();
            RowsChanged?.Invoke(this, EventArgs.Empty);
        }
        public bool CanExpand(OperationLine row) => false;
        public ValueTask<IReadOnlyList<OperationLine>> ChildrenAsync(OperationLine row, CancellationToken token) => ValueTask.FromResult<IReadOnlyList<OperationLine>>([]);
        public bool CanCheck(OperationLine row) => false;
        public string? CheckBlockedReason(OperationLine row) => null;
        public TableStatus? Status(OperationLine row) => null;
    }

    private ItemTable OperationTable(string id, string[] columns, OperationRows rows, Func<OperationLine, IEnumerable<string?>> search,
        out ItemTableBinding<OperationLine> binding)
    {
        var table = new ItemTable();
        AutomationProperties.SetAutomationId(table, id);
        var descriptors = columns.Select((caption, i) =>
        {
            // The table first appears before job results exist. Reserve room for the later outcomes.
            var (minimum, star) = caption switch {
                "Archive" or "Resource" => (200d, true),
                "Bytes" or "Processed" => (130d, false),
                "Status" => (245d, false),
                "File" => (165d, false),
                "Outcome" => (148d, false),
                "Detail" => (250d, true),
                _ => (76d, false)
            };
            return new TableColumn<OperationLine>(caption, "Gallery.Column." + caption, TableColumnKind.Text, line => line.Cells[i])
            {
                Star = star, MinWidth = minimum, Width = star ? double.NaN : minimum,
                ToolTip = line => line.Cells[i]
            };
        }).ToArray();
        binding = table.Bind(descriptors, rows, new TableOptions { Selection = TableSelection.None }, _localization, searchFields: search);
        _tables.Add(table);
        return table;
    }

    private static Grid JobLayout(FrameworkElement top, FrameworkElement body, FrameworkElement bottom)
    {
        var grid = new Grid { RowSpacing = 8 };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(top);
        Grid.SetRow(body, 1);
        grid.Children.Add(body);
        Grid.SetRow(bottom, 2);
        grid.Children.Add(bottom);
        return grid;
    }

    private static Grid PathField(string caption, TextBox input, Button browse)
    {
        input.Header = caption;
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(input);
        Grid.SetColumn(browse, 1);
        browse.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(browse);
        return grid;
    }

    private static Button SampleBrowse(string id, string caption, IEnumerable<(string Label, Action Select)> entries)
    {
        var button = new Button { Content = "Browse…" };
        AutomationProperties.SetName(button, caption);
        AutomationProperties.SetAutomationId(button, id);
        var menu = new MenuFlyout();
        foreach (var (label, select) in entries)
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += (_, _) => select();
            menu.Items.Add(item);
        }
        button.Flyout = menu;
        return button;
    }

    private FrameworkElement UnpackSample()
    {
        var roots = _operations.Roots;
        var current = roots[0];
        var sessions = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, string> Items()
        {
            if (!sessions.TryGetValue(current.Folder, out var items))
            {
                items = current.Archives.Where(a => a.Parent == null).ToDictionary(a => a.Path, a => a.Done ? "Already done" : "Pending");
                sessions.Add(current.Folder, items);
            }
            return items;
        }

        var rows = new OperationRows();
        var table = OperationTable("Operation.Unpack.Archives", ["Archive","Type","Status"], rows,
            r => [r.Cells[0], r.Cells[1], current.Folder + "/" + r.Cells[0]], out var binding);
        var find = new TextBox { PlaceholderText = "Find an archive by path or type" };
        AutomationProperties.SetAutomationId(find, "Operation.Unpack.Search");
        find.TextChanged += (_, _) => binding.Projection.SetSearch(find.Text);
        var source = new TextBox { IsReadOnly = true };
        var stats = Label("", "BodyStrongTextBlockStyle");
        var message = Label("Ready to unpack.", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(message, "Operation.Unpack.Status");
        var progress = new ProgressBar { Maximum = 100 };
        var run = new Button { Content = "Unpack all", Style = StyleFor("AccentButtonStyle") };
        var cancel = Command("Cancel", _operationPlayback.Cancel);
        AutomationProperties.SetAutomationId(run, "Operation.Unpack.Start");
        AutomationProperties.SetAutomationId(cancel, "Operation.Unpack.Cancel");
        var empty = Label("No archives in this folder.", "ExploreSectionHeadingStyle");
        var stage = new Grid();
        stage.Children.Add(table);
        stage.Children.Add(empty);

        void Refresh()
        {
            var items = Items();
            int skipped = items.Values.Count(s => s == "Already done"), pending = items.Values.Count(s => s == "Pending");
            int done = items.Values.Count(s => s == "Done" || s.StartsWith("Error", StringComparison.Ordinal));
            rows.Set(current.Archives.Where(a => items.ContainsKey(a.Path)).Select(a => new[] { a.Path, a.Type, items[a.Path] }));
            stats.Text = $"Archives  {items.Count}       To extract  {pending}       Already done  {skipped}";
            empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            table.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            run.IsEnabled = !_operationPlayback.Running && pending > 0;
            cancel.Visibility = _operationPlayback.Running ? Visibility.Visible : Visibility.Collapsed;
            progress.Visibility = _operationPlayback.Running || done > 0 ? Visibility.Visible : Visibility.Collapsed;
            progress.Value = 100d * done / Math.Max(1, items.Count - skipped);
        }

        IEnumerable<Action> Unpack()
        {
            var items = Items();
            for (int pass = 1; ; pass++)
            {
                var batch = current.Archives.Where(a => items.GetValueOrDefault(a.Path) == "Pending").ToArray();
                if (batch.Length == 0) yield break;
                foreach (var archive in batch)
                {
                    yield return () => { items[archive.Path] = "Processing"; message.Text = $"Pass {pass} · {archive.Path}"; Refresh(); };
                    yield return () => {
                        items[archive.Path] = archive.Error == null ? "Done" : "Error · " + archive.Error;
                        if (archive.Error == null)
                            foreach (var child in current.Archives.Where(a => a.Parent == archive.Path))
                                items.TryAdd(child.Path, child.Done ? "Already done" : "Pending");
                        Refresh();
                    };
                }
            }
        }

        run.Click += (_, _) => _operationPlayback.Start(Unpack(), canceled => {
            var items = Items();
            foreach (var path in items.Where(kv => kv.Value == "Processing").Select(kv => kv.Key).ToArray()) items[path] = "Pending";
            int errors = items.Values.Count(s => s.StartsWith("Error", StringComparison.Ordinal));
            string errorCount = errors == 0 ? "" : $" · {errors} {(errors == 1 ? "error" : "errors")}";
            message.Text = canceled ? "Canceled. Completed archives are retained." : $"Finished · {items.Values.Count(s => s == "Done")} unpacked{errorCount}.";
            Refresh();
        }, current.Archives.Length > 25 ? 45 : 140);
        var browse = SampleBrowse("Operation.Unpack.Browse", "Browse game root", roots.Select(root => (root.Title, (Action)(() => {
            _operationPlayback.Cancel();
            current = root; source.Text = root.Folder; find.Text = "";
            var items = Items();
            foreach (var (path, status) in items.ToArray())
            {
                if (status == "Done") items[path] = "Already done";
                else if (status.StartsWith("Error", StringComparison.Ordinal)) items[path] = "Pending";
            }
            message.Text = "Scan complete."; Refresh();
        }))));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(cancel); buttons.Children.Add(run);
        var page = JobLayout(Column(Label("Game Unpacker","ExploreSectionHeadingStyle"), PathField("Root", source, browse), stats, find),
            stage, Column(progress, message, buttons));
        page.Padding = new Thickness(16);
        source.Text = current.Folder;
        Refresh();
        return page;
    }
}
