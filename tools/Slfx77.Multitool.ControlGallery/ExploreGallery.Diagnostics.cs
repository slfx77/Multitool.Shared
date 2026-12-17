// SPDX-License-Identifier: 0BSD
using System.Diagnostics;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Action? _refreshDiagnostics;
    private bool _registryExample;

    private FrameworkElement ToolDiagnostics()
    {
        var example = Read<DiagnosticResource[]>("BethesdaDiagnostics");
        var source = Options("Diagnostics.Source", "Resource source", ["Live Gallery", "Registry example"]);
        var pause = ToolCheck("Pause refresh", false);
        var counters = ToolCheck("Show hits and misses", false);
        var stamp = Label("", "ExploreMetadataStyle");
        var status = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(pause, "Diagnostics.Pause");
        AutomationProperties.SetAutomationId(counters, "Diagnostics.Counters");
        AutomationProperties.SetAutomationId(stamp, "Diagnostics.Updated");
        var stats = new Grid { Style = StyleFor("ExplorePaneHeaderStyle"), Padding = new(12, 8, 12, 8),
            Margin = new(0), ColumnSpacing = 12, RowSpacing = 6 };
        string[] names = ["Working set", "GC heap", "GC collections", "Threads"];
        var titles = names.Select(name => Label(name, "ExploreMetadataStyle")).ToArray();
        var measurements = names.Select(_ => Label("—", "ExploreSectionHeadingStyle")).ToArray();
        AutomationProperties.SetAutomationId(measurements[3], "Diagnostics.Total");
        for (int i = 0; i < names.Length; i++)
            stats.Children.Add(new StackPanel { Children = { titles[i], measurements[i] } });
        int across = 0;
        void ArrangeMetrics(double width)
        {
            int next = width < 610 ? 2 : 4;
            if (across == next) return;
            across = next;
            stats.ColumnDefinitions.Clear();
            stats.RowDefinitions.Clear();
            for (int i = 0; i < across; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < names.Length / across; i++)
                stats.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < names.Length; i++)
            {
                var metric = (StackPanel)stats.Children[i];
                Grid.SetColumn(metric, i % across);
                Grid.SetRow(metric, i / across);
            }
        }
        ArrangeMetrics(0);
        stats.SizeChanged += (_, e) => ArrangeMetrics(e.NewSize.Width);

        var lines = new StackPanel();
        var cells = new List<TextBlock[]>();
        var scroller = Scroll(lines);
        scroller.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var table = WithToolbar(new Grid(), scroller);
        table.RowSpacing = 0;
        var pan = new ScrollViewer
        {
            Content = table, HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(pan, "Resources by category");
        AutomationProperties.SetAutomationId(pan, "Diagnostics.Resources");
        int columnCount = 8;
        Grid Line(bool heading, out TextBlock[] fields)
        {
            var grid = new Grid { Style = StyleFor(heading ? "ExploreAssetCommandBarStyle" : "ExplorePaneHeaderStyle"),
                Margin = new(0), Padding = new(12, 5, 12, 5), ColumnSpacing = 8, MinHeight = 33 };
            double[] widths = [0, 105, 80, 80, 82, 115, 92, 71, 72, 72];
            fields = new TextBlock[columnCount];
            for (int i = 0; i < columnCount; i++)
            {
                grid.ColumnDefinitions.Add(i == 0 ? new ColumnDefinition { MinWidth = 190 } :
                    new ColumnDefinition { Width = new GridLength(widths[i]) });
                var text = fields[i] = Label(heading ? DiagnosticResource.Columns[i] : "",
                    heading ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle");
                text.TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right;
                text.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(text, i);
                grid.Children.Add(text);
            }
            return grid;
        }
        DiagnosticResource[] current = [];
        void BuildRows()
        {
            columnCount = counters.IsChecked == true ? 10 : 8;
            table.MinWidth = columnCount == 8 ? 920 : 1080;
            table.Children.RemoveAt(0);
            table.Children.Insert(0, Line(true, out _));
            cells.Clear();
            lines.Children.Clear();
            string? previous = null;
            foreach (var row in current)
            {
                if (row.Group != previous)
                {
                    var heading = Label(row.Group, "BodyStrongTextBlockStyle");
                    heading.Margin = new(12, 9, 12, 5);
                    lines.Children.Add(heading);
                    previous = row.Group;
                }
                lines.Children.Add(Line(false, out var fields));
                cells.Add(fields);
            }
        }
        void Draw(bool rebuild)
        {
            if (rebuild) BuildRows();
            for (int i = 0; i < current.Length; i++)
            {
                var values = current[i].Display();
                for (int j = 0; j < columnCount; j++)
                    if (cells[i][j].Text != values[j]) cells[i][j].Text = values[j];
            }
        }

        // The registry and live sample have stable row identities until a source change.
        // Update the cells directly so neither the viewport nor its header moves every second.
        void Refresh(bool rebuild)
        {
            if (_registryExample)
            {
                current = example;
                titles[3].Text = "Tracked CPU cache";
                foreach (var field in measurements) field.Text = "—";
                measurements[3].Text = DiagnosticResource.Size(DiagnosticResource.CpuBytes(current));
                stamp.Text = "Illustrative Bethesda counters · Process measurements unavailable";
            }
            else
            {
                using var process = Process.GetCurrentProcess();
                long working = process.WorkingSet64, heap = GC.GetGCMemoryInfo().HeapSizeBytes;
                int threads = process.Threads.Count;
                titles[3].Text = "Threads";
                measurements[0].Text = DiagnosticResource.Size(working);
                measurements[1].Text = DiagnosticResource.Size(heap);
                measurements[2].Text = $"{GC.CollectionCount(0)} / {GC.CollectionCount(1)} / {GC.CollectionCount(2)}";
                measurements[3].Text = threads.ToString("N0");
                current =
                [
                    new("Control Gallery", "Process", working, threads),
                    new("Managed heap", "Process", heap, Processed: GC.CollectionCount(0)),
                    new("Sample pages", "SessionScope", Entries: _panelSamples.Count, Processed: _toolLog.Count),
                    new("Review tables", "SessionScope", Entries: _tables.Count),
                    new("Model previews", "SessionScope", Entries: _toolScenes.Count)
                ];
                stamp.Text = $"Control Gallery · Updated {DateTime.Now:T}";
            }
            Draw(rebuild);
        }
        _refreshDiagnostics = () => Refresh(false);
        _toolTimer.Tick += (_, _) => Refresh(false);
        source.SelectionChanged += (_, _) =>
        {
            _registryExample = source.SelectedIndex == 1;
            _toolTimer.Stop();
            pause.IsEnabled = !_registryExample;
            status.Text = "";
            Refresh(true);
            if (!_registryExample && !_toolPaused && _operationPage == "bmt-diagnostics") _toolTimer.Start();
        };
        pause.Click += (_, _) =>
        {
            _toolPaused = pause.IsChecked == true;
            if (_toolPaused) _toolTimer.Stop();
            else { Refresh(false); _toolTimer.Start(); }
        };
        counters.Click += (_, _) => Draw(true);

        void Copy(string text, string message)
        {
            try
            {
                var payload = new DataPackage();
                payload.SetText(text);
                Clipboard.SetContent(payload);
                status.Text = message;
            }
            catch (Exception error) { status.Text = error.Message; }
        }
        string Snapshot() => DiagnosticResource.Tsv(current, _registryExample);
        var copy = Command("Copy snapshot", () => Copy(Snapshot(), $"Copied {current.Length} resource rows."));
        var save = SaveSample("Save TSV", "resources.tsv", status, () => Encoding.UTF8.GetBytes(Snapshot()));
        AutomationProperties.SetAutomationId(copy, "Diagnostics.CopySnapshot");
        AutomationProperties.SetAutomationId(save, "Diagnostics.Save");
        var log = new TextBox { AcceptsReturn = true, IsReadOnly = true, Height = 130 };
        AutomationProperties.SetName(log, "Review session log");
        var path = Label("No log saved this session.", "ExploreMetadataStyle");
        path.IsTextSelectionEnabled = true;
        AutomationProperties.SetAutomationId(path, "Diagnostics.LogPath");
        string? logFile = null;
        var copyPath = Command("Copy log path", () =>
        {
            if (logFile is not null) Copy(logFile, "Copied the saved log path.");
        });
        var open = new Button { Content = "Open saved log" };
        AutomationProperties.SetAutomationId(copyPath, "Diagnostics.CopyLogPath");
        AutomationProperties.SetAutomationId(open, "Diagnostics.OpenLog");
        open.IsEnabled = copyPath.IsEnabled = false;
        open.Click += async (_, _) =>
        {
            if (logFile is null) return;
            try
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(logFile);
                if (!await Windows.System.Launcher.LaunchFileAsync(file)) status.Text = "No application opened the saved log.";
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        var saveLog = SaveSample("Save log", "review-session.log", status,
            () => Encoding.UTF8.GetBytes(string.Join(Environment.NewLine, _toolLog)), saved =>
            {
                logFile = saved;
                path.Text = saved;
                copyPath.IsEnabled = true;
                open.IsEnabled = string.Equals(Path.GetExtension(saved), ".log", StringComparison.OrdinalIgnoreCase);
            });
        var session = new Expander
        {
            Header = "Review session log", HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = log
        };
        session.Expanding += (_, _) => log.Text = string.Join(Environment.NewLine, _toolLog);
        _updateDiagnosticsLog = () =>
        {
            if (session.IsExpanded) log.Text = string.Join(Environment.NewLine, _toolLog);
        };
        var bar = new Grid { Style = StyleFor("ExploreAssetCommandBarStyle") };
        bar.Children.Add(ToolBar(source, pause, counters, copy, save));
        var header = Column(bar, stats);
        header.Spacing = 0;
        var footer = Column(stamp, ToolBar(saveLog, copyPath, open), path, session, status);
        footer.Spacing = 5;
        footer.Margin = new(12, 5, 12, 8);
        Refresh(true);
        var page = JobLayout(header, pan, footer);
        page.RowSpacing = 0;
        return page;
    }

    private Action? _updateDiagnosticsLog;
}
