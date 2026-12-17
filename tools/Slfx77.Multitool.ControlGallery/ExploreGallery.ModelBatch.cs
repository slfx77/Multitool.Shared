// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed class ModelBatchRow(MeshEntry file) : ThumbnailTile
    {
        public MeshEntry File => file;
        public bool Selected { get; set; } = file.Platform == "Xbox 360";
        public string Result { get; set; } = "Pending";
        public override string Caption => File.Platform == "PC" ? "PC (LE)" : "Xbox 360 (BE)";
        public override string Badge => "";
    }

    private sealed record ModelPlanEntry(string Source, string Output, string Result);

    // Use the original scan order even after the user sorts a column.
    private static ModelPlanEntry[] PlanModels(ModelBatchRow[] files, bool preserve, bool overwrite)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return files.Select(row =>
        {
            string source = row.File.Platform + "/" + row.File.Path;
            string output = preserve ? source : Path.GetFileName(row.File.Path);
            string result = !seen.Add(output) ? (overwrite ? "Would replace" : "Would skip")
                : row.File.Platform == "PC" ? "Already PC" : "Planned";
            return new ModelPlanEntry(source, output, result);
        }).ToArray();
    }

    private Action? _cancelModelPreview;

    private void ModelBatch(ToolCatalog data, BrowserWorkspace converter, Dictionary<string, CheckBox> options,
        StackPanel settings, TextBlock status)
    {
        var input = Options("Models.Input", "Input", ["Xbox 360 and PC", "Xbox 360", "PC"]);
        var output = Options("Models.Output", "Output", ["Review / Converted", "Review / Flat"]);
        var sources = new Grid { ColumnSpacing = 8, RowSpacing = 6 };
        sources.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 82 });
        sources.ColumnDefinitions.Add(new ColumnDefinition());
        void Field(int index, string name, ComboBox picker)
        {
            sources.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var caption = Label(name, "ExploreMetadataStyle");
            caption.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(caption, index);
            Grid.SetRow(picker, index);
            Grid.SetColumn(picker, 1);
            sources.Children.Add(caption);
            sources.Children.Add(picker);
        }
        Field(0, "Input", input);
        Field(1, "Output", output);
        foreach (var pair in options)
        {
            AutomationProperties.SetAutomationId(pair.Value, "Models." + pair.Key);
            settings.Children.Add(pair.Value);
        }
        var log = Column();
        settings.Children.Add(Label("Preview only. Use Bethesda Multitool to convert files.", "ExploreMetadataStyle"));
        settings.Children.Add(log);

        var table = new ItemTable();
        _tables.Add(table);
        var rows = new FileRows<ModelBatchRow>();
        var binding = table.Bind<ModelBatchRow>(
        [
            new("check", "Gallery.Column.Mark", TableColumnKind.Custom, r => r.File.Path) { Width = 56, Sortable = false },
            new("path", "Gallery.Ddx.Path", TableColumnKind.Text, r => r.File.Path)
                { Star = true, MinWidth = 205, ToolTip = r => r.File.Path },
            new("bytes", "Gallery.Column.Bytes", TableColumnKind.Number, r => r.File.Stored) { Width = 86 },
            new("format", "Gallery.Column.Format", TableColumnKind.Text, r => r.Caption) { Width = 116 },
            new("status", "Gallery.Column.Status", TableColumnKind.Text, r => r.Result) { Width = 120 }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["check"] = _assets.FileMarkTemplate });
        ModelBatchRow[] files = [], selected = [];
        ModelPlanEntry[] plan = [];
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        int index = 0;
        var progress = new ProgressBar { Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(progress, "Conversion preview");
        var count = Label("", "ExploreMetadataStyle");
        var all = new Button { Content = "Select all" };
        var none = new Button { Content = "Select none" };
        var cancel = new Button { Content = "Cancel" };
        var preview = new Button { Content = "Preview conversion", Style = StyleFor("AccentButtonStyle") };
        Button save = null!;
        save = SaveSample("Save conversion plan", "model-conversion-plan.json", status, () =>
        {
            Snapshot();
            Finish();
            return JsonSerializer.SerializeToUtf8Bytes(new
            {
                output = output.SelectedItem, options = CheckValues(options),
                files = plan.Select(p => new { source = p.Source, output = p.Output, result = p.Result })
            });
        });
        AutomationProperties.SetAutomationId(count, "Models.Count");
        AutomationProperties.SetAutomationId(all, "Models.All");
        AutomationProperties.SetAutomationId(preview, "Models.Preview");
        AutomationProperties.SetAutomationId(status, "Models.Status");
        AutomationProperties.SetAutomationId(cancel, "Models.Cancel");
        void Sync()
        {
            bool busy = timer.IsEnabled;
            int n = files.Count(r => r.Selected);
            count.Text = $"{n} of {files.Length} checked";
            input.IsEnabled = output.IsEnabled = table.IsEnabled = !busy;
            foreach (var option in options.Values) option.IsEnabled = !busy;
            all.IsEnabled = !busy && n < files.Length;
            none.IsEnabled = save.IsEnabled = preview.IsEnabled = !busy && n > 0;
            cancel.IsEnabled = busy;
            progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            binding.RefreshCells();
        }
        void Reset()
        {
            foreach (var row in files) row.Result = "Pending";
            log.Children.Clear();
            status.Text = files.Any(r => r.Selected) ? "Ready to preview" : "Select at least one model.";
            Sync();
        }
        void Select(bool value)
        {
            foreach (var row in files)
            {
                row.Selected = value;
                row.RefreshExportCheck();
            }
            Reset();
        }
        void Open()
        {
            files = data.Meshes.Where(m => input.SelectedIndex == 0 || m.Platform == input.SelectedItem?.ToString())
                .Select(m => new ModelBatchRow(m) { DisplayName = m.Path }).ToArray();
            foreach (var row in files)
                row.BindExportCheck(() => row.Selected, value => { row.Selected = value; Reset(); });
            rows.Show(files);
            Reset();
        }
        void Snapshot()
        {
            selected = files.Where(r => r.Selected).ToArray();
            plan = PlanModels(selected, options["PreserveStructure"].IsChecked == true, options["OverwriteExisting"].IsChecked == true);
            log.Children.Clear();
        }
        void Finish()
        {
            timer.Stop();
            for (int i = 0; i < selected.Length; i++) selected[i].Result = plan[i].Result;
            if (options["VerboseOutput"].IsChecked == true)
            {
                log.Children.Add(Label("Output paths", "BodyStrongTextBlockStyle"));
                foreach (var entry in plan)
                    log.Children.Add(Column(Label(entry.Result, "BodyStrongTextBlockStyle"),
                        Label(entry.Source + " → " + entry.Output, "ExploreMetadataStyle")));
            }
            int duplicates = plan.Count(p => p.Result is "Would skip" or "Would replace");
            status.Text = $"Preview complete · {plan.Length} " + (plan.Length == 1 ? "file" : "files") +
                (duplicates == 0 ? "" : $" · {duplicates} duplicate " + (duplicates == 1 ? "name" : "names"));
            Sync();
        }
        void Stop()
        {
            if (!timer.IsEnabled) return;
            timer.Stop();
            foreach (var row in selected.Where(r => r.Result is "Queued" or "Checking…")) row.Result = "Canceled";
            status.Text = "Preview canceled";
            Sync();
        }
        void Step()
        {
            if (index == selected.Length) { Finish(); return; }
            selected[index].Result = "Checking…";
            progress.Value = index;
            status.Text = $"Checking {index + 1} of {plan.Length}…";
            Sync();
        }
        timer.Tick += (_, _) =>
        {
            if (!timer.IsEnabled) return;
            selected[index].Result = plan[index].Result;
            index++;
            Step();
        };
        preview.Click += (_, _) =>
        {
            Snapshot();
            if (selected.Length == 0) return;
            progress.Maximum = selected.Length;
            index = 0;
            foreach (var row in selected) row.Result = "Queued";
            timer.Start();
            Step();
            cancel.Focus(FocusState.Programmatic);
        };
        _cancelModelPreview = Stop;
        all.Click += (_, _) => Select(true);
        none.Click += (_, _) => Select(false);
        cancel.Click += (_, _) => Stop();
        input.SelectionChanged += (_, _) => Open();
        output.SelectionChanged += (_, _) => Reset();
        foreach (var option in options.Values) option.Click += (_, _) => Reset();
        converter.BrowserContent = JobLayout(Column(sources, ToolBar(all, none, count)), table,
            Column(Label("Stored sizes from the Xbox 360 and PC editions of Fallout - Meshes.bsa.", "ExploreMetadataStyle"),
                progress, ToolBar(status, preview, cancel, save)));
        Open();
    }
}
