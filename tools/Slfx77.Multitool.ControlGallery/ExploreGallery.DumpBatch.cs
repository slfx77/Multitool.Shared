// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed class DumpRow(DumpBatch.Dump data) : ThumbnailTile
    {
        internal DumpBatch.Dump File => data;
        internal string Result { get; set; } = "Ready";
        internal bool Included { get; set; } = true;
        public override string Caption => Result;
        public override string Badge => "";
    }

    private static Grid BatchSources(ComboBox source, TextBox output, Button browse)
    {
        var grid = new Grid { RowSpacing = 6, ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Field(string title, Control field)
        {
            int index = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = Label(title, "ExploreMetadataStyle");
            label.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(label, index);
            Grid.SetRow(field, index);
            Grid.SetColumn(field, 1);
            grid.Children.Add(label);
            grid.Children.Add(field);
        }
        Field("Input", source);
        Field("Output", output);
        Grid.SetColumnSpan(source, 2);
        Grid.SetRow(browse, 1);
        Grid.SetColumn(browse, 2);
        grid.Children.Add(browse);
        return grid;
    }

    private static ScrollViewer TextureComparison(DumpBatch.Dump[] files)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 188 });
        foreach (var _ in files)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        }
        static Brush BrushFor(string key) => (Brush)Application.Current.Resources[key];
        void Cell(int index, string caption, bool header, string? color = null)
        {
            var text = Label(caption, header ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle");
            text.FontSize = 13;
            if (color is not null)
            {
                text.Foreground = BrushFor(color);
            }
            var cell = new Border
            {
                Child = text,
                Padding = new Thickness(10, 7, 10, 7),
                BorderBrush = BrushFor("ExploreDividerBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            if (grid.RowDefinitions.Count == 1)
            {
                cell.Background = BrushFor("ExploreHeaderBrush");
            }
            Grid.SetColumn(cell, index);
            Grid.SetRow(cell, grid.RowDefinitions.Count - 1);
            grid.Children.Add(cell);
        }
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Cell(0, "Texture", true);
        for (int i = 0; i < files.Length; i++)
        {
            Cell(i + 1, files[i].DirectoryName.Replace("NewVegas-", "", StringComparison.Ordinal), true);
        }
        foreach (var texture in files.SelectMany(f => f.Textures).DistinctBy(t => t.Sha256))
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Cell(0, texture.Name, true);
            for (int i = 0; i < files.Length; i++)
            {
                bool found = files[i].Textures.Any(t => t.Sha256 == texture.Sha256);
                Cell(i + 1, found ? "Present" : "Absent", false, found ? "ExploreAccentBrush" : "ExploreMutedBrush");
            }
        }
        var scroll = new ScrollViewer
        {
            Content = grid,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        AutomationProperties.SetName(scroll, "Texture comparison");
        AutomationProperties.SetAutomationId(scroll, "Batch.Comparison");
        return scroll;
    }

    private FrameworkElement BatchSample(BrowserWorkspace view, ToolCatalog data,
        Dictionary<string, CheckBox> options, TextBlock status)
    {
        var catalog = PrivateModel<DumpBatch.Catalog>("batch-dumps");
        if (catalog is null || _artwork is null)
        {
            return MissingModel();
        }
        var root = Path.Combine(_artwork, "demo", "models");
        var reports = PrivateModel<Dictionary<string, DumpBatch.Report[]>>("reports/catalog") ?? [];
        var source = Options("Batch.Input", "Input", catalog.Folders.Select(f => f.Name).ToArray());
        var output = new TextBox { IsReadOnly = true, MinWidth = 0, PlaceholderText = "Choose when extracting" };
        var browse = new Button { Content = "Browse" };
        var start = new Button { Content = "Extract selected", Style = StyleFor("AccentButtonStyle") };
        var cancel = Command("Cancel", () => _toolBatch?.Cancel());
        var progress = new ProgressBar { Visibility = Visibility.Collapsed };
        var count = Label("", "ExploreMetadataStyle");
        var summary = Label("", "ExploreMetadataStyle");
        var preview = Column();
        string previous = "";
        var details = Label("", "ExploreMetadataStyle");
        details.IsTextSelectionEnabled = true;
        var types = data.Types.Select(type => ToolCheck(type, true)).ToArray();
        var threads = new NumberBox
        {
            Header = "Threads",
            Minimum = 1,
            Maximum = Environment.ProcessorCount,
            Value = Math.Min(2, Environment.ProcessorCount),
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };
        var order = new PluginSelection(null, ["FalloutNV.esm", "GunRunnersArsenal.esm", "MercenaryPack.esm"]);
        var editOrder = new Button();
        var plugins = Column();
        var inactive = new HashSet<string>();
        string[] ActiveFiles() => order.Files.Where(f => !inactive.Contains(f)).ToArray();
        var pathBar = BatchSources(source, output, browse);
        var rows = new FileRows<DumpRow>();
        var table = new ItemTable();
        _tables.Add(table);
        var binding = table.Bind<DumpRow>(
        [
            new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, r => r.File.Name) { Width = 48, Sortable = false },
            new("name", "Gallery.Column.FileName", TableColumnKind.Text, r => r.File.Name)
                { Star = true, MinWidth = 188, ToolTip = r => r.File.Name },
            new("size", "Gallery.Column.Size", TableColumnKind.Bytes, r => r.File.Size) { Width = 96 },
            new("status", "Gallery.Column.Status", TableColumnKind.Text, r => r.Result)
                { MinWidth = 150, Width = 196, ToolTip = r => r.Result }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["mark"] = _assets.FileMarkTemplate });

        DumpRow[] shown = [];
        var all = new Button { Content = "Select all" };
        var none = new Button { Content = "Select none" };
        foreach (var (element, name) in new (FrameworkElement, string)[]
        {
            (output, "Output"), (browse, "Browse"), (table, "Table"), (count, "Count"), (details, "Details"),
            (start, "Start"), (cancel, "Cancel"), (status, "Status"), (threads, "Threads"), (progress, "Progress"),
            (editOrder, "LoadOrder"), (all, "SelectAll"), (none, "SelectNone"), (summary, "Summary")
        })
        {
            AutomationProperties.SetAutomationId(element, "Batch." + name);
        }
        AutomationProperties.SetName(output, "Output");

        var typeGrid = new Grid { ColumnSpacing = 8 };
        typeGrid.ColumnDefinitions.Add(new ColumnDefinition());
        typeGrid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < types.Length; i++)
        {
            if (i % 2 == 0)
            {
                typeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            Grid.SetColumn(types[i], i % 2);
            Grid.SetRow(types[i], i / 2);
            typeGrid.Children.Add(types[i]);
            AutomationProperties.SetAutomationId(types[i], "Batch.Type." + data.Types[i]);
            types[i].Click += (_, _) => Sync();
        }
        foreach (var pair in options)
        {
            var id = pair.Key.StartsWith("Batch", StringComparison.Ordinal) ? pair.Key[5..] : pair.Key;
            AutomationProperties.SetAutomationId(pair.Value, "Batch." + id);
            pair.Value.Click += (_, _) => Sync();
        }
        view.InspectorContent = Scroll(Column(Label("File types", "BodyStrongTextBlockStyle"), typeGrid,
            Label("An empty selection includes all types.", "ExploreMetadataStyle"),
            Label("Conversion", "BodyStrongTextBlockStyle"), options["BatchConvertDdx"], options["BatchSaveAtlas"],
            Label("Processing", "BodyStrongTextBlockStyle"), threads, options["SkipExisting"], options["BatchVerbose"],
            options["BatchGenerateReports"], options["BatchCrossDumpCompare"],
            new Expander { Header = "Active files", Content = plugins }));

        string[] SelectedTypes() => data.Types.Where((_, i) => types[i].IsChecked == true).ToArray();
        void Mark(bool value)
        {
            foreach (var row in shown)
            {
                row.Included = value;
                row.RefreshExportCheck();
            }
            Sync();
        }
        void Sync()
        {
            var selected = shown.Where(r => r.Included).Select(r => r.File).ToArray();
            bool idle = _toolBatch is null;
            browse.IsEnabled = source.IsEnabled = table.IsEnabled = threads.IsEnabled = idle;
            start.IsEnabled = idle && selected.Length > 0 && double.IsInteger(threads.Value) &&
                threads.Value >= 1 && threads.Value <= threads.Maximum;
            cancel.IsEnabled = !idle;
            all.IsEnabled = idle && selected.Length < shown.Length;
            none.IsEnabled = idle && selected.Length > 0;
            editOrder.IsEnabled = idle && Plugins is not null;
            editOrder.Content = $"Load order · {ActiveFiles().Length}";
            ToolTipService.SetToolTip(editOrder, string.Join(" → ", ActiveFiles()));
            foreach (var box in types.Concat(options.Values).Concat(plugins.Children.OfType<CheckBox>()))
            {
                box.IsEnabled = idle;
            }
            count.Text = $"{selected.Length} of {shown.Length} checked · {selected.Sum(d => (long)d.Size):N0} B";
            var filter = SelectedTypes();
            var readable = shown.Where(r => r.Included && !r.Result.StartsWith("Failed", StringComparison.Ordinal))
                .Select(r => r.File).Where(d => d.Textures.All(t => t.Offset + t.Length <= d.Size)).ToArray();
            bool dds = filter.Length == 0 || filter.Contains("DDS");
            bool compare = options["BatchCrossDumpCompare"].IsChecked == true;
            int textures = dds ? readable.Sum(d => d.Textures.Length) : 0;
            int reportCount = options["BatchGenerateReports"].IsChecked == true ? readable.Sum(d => 1 + d.ReportCount) : 0;
            string reportLabel = reportCount == 1 ? "1 report" : $"{reportCount} reports";
            summary.Text = $"In scope · {textures} DDS · {reportLabel}" + (!compare ? "" :
                readable.Length < 2 ? " · Check two readable dumps to compare" : dds ? " · Matched by checksum" : " · DDS excluded");
            string next = compare && dds && readable.Length > 1 ? string.Join("|", readable.Select(d => d.Name)) : "";
            if (next != previous)
            {
                previous = next;
                preview.Children.Clear();
                if (next.Length != 0)
                {
                    preview.Children.Add(Label("Texture comparison", "BodyStrongTextBlockStyle"));
                    preview.Children.Add(TextureComparison(readable));
                }
            }
            preview.Visibility = next.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            details.Text = shown.Length == 0 ? "No dump files in this folder." :
                string.Join("\n", shown.Where(r => r.Result.StartsWith("Failed", StringComparison.Ordinal))
                    .Select(r => $"{r.File.Name} · {r.Result}"));
            details.Visibility = details.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        void Open()
        {
            if (source.SelectedIndex < 0)
            {
                return;
            }
            shown = catalog.Folders[source.SelectedIndex].Files.Select(i =>
                new DumpRow(catalog.Files[i]) { DisplayName = catalog.Files[i].Name }).ToArray();
            foreach (var row in shown)
            {
                row.BindExportCheck(() => row.Included, value => { row.Included = value; Sync(); });
            }
            rows.Show(shown);
            status.Text = shown.Length == 0 ? "No dumps found" : "Ready";
            Sync();
        }
        async Task Extract()
        {
            using var job = CancellationTokenSource.CreateLinkedTokenSource(_toolLifetime.Token);
            _toolBatch = job;
            var token = job.Token;
            Sync();
            var work = shown.Where(r => r.Included).ToArray();
            try
            {
                string? destination = output.Text.Length == 0 ? await _picker.PickFolderAsync() : output.Text;
                if (destination is null)
                {
                    return;
                }
                token.ThrowIfCancellationRequested();
                output.Text = destination;
                var selected = SelectedTypes();
                var flags = CheckValues(options);
                var plan = new DumpBatch.Plan(selected.Length == 0 || selected.Contains("DDS"),
                    flags["BatchGenerateReports"], flags["BatchVerbose"], flags["BatchCrossDumpCompare"],
                    flags["SkipExisting"], (int)threads.Value);
                var byFile = work.ToDictionary(r => r.File);
                foreach (var row in work)
                {
                    row.Result = "Waiting";
                }
                progress.Maximum = work.Length;
                progress.Value = 0;
                progress.Visibility = Visibility.Visible;
                void Changed(DumpBatch.Dump dump, string result)
                {
                    byFile[dump].Result = result;
                    if (result is "Complete" or "Skipped" || result.StartsWith("Failed", StringComparison.Ordinal))
                    {
                        progress.Value++;
                    }
                    status.Text = $"Processing {progress.Value} of {work.Length}";
                    binding.RefreshCells();
                    Sync();
                }
                async Task Write(DumpBatch.Dump dump, CancellationToken ct)
                {
                    var files = await DumpBatch.PrepareAsync(root, dump, plan, reports, ct);
                    Changed(dump, "Extracting…");
                    foreach (var file in files)
                    {
                        await SaveOriginalAsync(destination, Path.Combine(dump.DirectoryName, file.Name), file.Data,
                            !plan.SkipExisting, ct);
                    }
                }
                var results = await DumpBatch.RunAsync(work.Select(r => r.File).ToArray(), plan,
                    dump => Directory.Exists(Path.Combine(destination, dump.DirectoryName)), Write, Changed, token);
                token.ThrowIfCancellationRequested();
                var comparison = plan.Compare ? DumpBatch.Compare(results, plan.Dds) : [];
                foreach (var file in comparison)
                {
                    await SaveOriginalAsync(destination, file.Name, file.Data, !plan.SkipExisting, token);
                }
                if (results.Any(r => r.Status == "Complete") || comparison.Length > 0)
                {
                    await SaveOriginalAsync(destination, "settings.json", JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        types = selected,
                        threads = plan.Threads,
                        options = flags,
                        loadOrder = ActiveFiles(),
                        dumps = results.Select(r => new { file = r.File.Name, status = r.Status, error = r.Error })
                    }), !plan.SkipExisting, token);
                }
                status.Text = $"{results.Count(r => r.Status == "Complete")} complete · " +
                    $"{results.Count(r => r.Status == "Skipped")} skipped · {results.Count(r => r.Error is not null)} failed";
            }
            catch (OperationCanceledException)
            {
                foreach (var row in work.Where(r => r.Result is "Waiting" or "Analyzing…" or "Extracting…"))
                {
                    row.Result = "Canceled";
                }
                binding.RefreshCells();
                status.Text = "Canceled. Files already saved remain in the output folder.";
            }
            catch (Exception error) { status.Text = error.Message; }
            finally
            {
                _toolBatch = null;
                progress.Visibility = Visibility.Collapsed;
                Sync();
            }
        }

        void ShowPlugins()
        {
            plugins.Children.Clear();
            foreach (var file in order.Files)
            {
                var check = ToolCheck(file, !inactive.Contains(file));
                check.Click += (_, _) =>
                {
                    if (check.IsChecked == true)
                    {
                        inactive.Remove(file);
                    }
                    else
                    {
                        inactive.Add(file);
                    }
                    Sync();
                };
                plugins.Children.Add(check);
            }
        }
        ShowPlugins();
        all.Click += (_, _) => Mark(true);
        none.Click += (_, _) => Mark(false);
        source.SelectionChanged += (_, _) => Open();
        threads.ValueChanged += (_, _) => Sync();
        editOrder.Click += async (_, _) =>
        {
            if (await EditOrderAsync(view.XamlRoot, new PluginSelection(null, ActiveFiles()), false) is not { } selection)
            {
                return;
            }
            inactive = order.Files.Except(selection.Files).ToHashSet();
            order = new PluginSelection(null, selection.Files.Concat(order.Files.Where(inactive.Contains)).ToArray());
            ShowPlugins();
            Sync();
        };
        browse.Click += async (_, _) =>
        {
            try
            {
                if (await _picker.PickFolderAsync() is not { } path || _toolLifetime.IsCancellationRequested)
                {
                    return;
                }
                if (output.Text == path)
                {
                    return;
                }
                output.Text = path;
                foreach (var row in shown)
                {
                    row.Result = "Ready";
                }
                binding.RefreshCells();
                status.Text = shown.Length == 0 ? "No dumps found" : "Ready";
                Sync();
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        start.Click += (_, _) => _batchWork = Extract();
        var commands = ToolBar(editOrder, all, none, count);
        var hint = Label("Synthetic dumps. This sample exports DDS textures and prepared reports. Conversion and atlas settings are saved in the plan.",
            "ExploreMetadataStyle");
        table.Height = 180;
        view.BrowserHeader = pathBar;
        view.BrowserContent = JobLayout(commands, Scroll(Column(table, details, summary, preview, hint)),
            Column(progress, ToolBar(start, cancel, status)));
        Open();
        return view;
    }
}
