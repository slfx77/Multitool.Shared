// SPDX-License-Identifier: 0BSD
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record Installation(string Title, bool Xex, bool Esm, string[] Video, string[] Music,
        string[] Archives, string[] Menus, string[] Masters, string[] Plugins, string[] Ini);
    private sealed record MeshEntry(string Platform, string Path, int Stored, ModelHeader? Info);
    private sealed record ToolOption(string Key, string Title, bool Checked, string Tip);
    private sealed record ToolCatalog(Installation[] Installs, MeshEntry[] Meshes,
        Dictionary<string, ToolOption[]> Options, string[] Types, long MasterBytes,
        int TextureOffset, int TextureBytes, string TextureHash, string SecondHash);
    private static readonly string[] ReviewDumps = ["NewVegas-Review.dmp", "NewVegas-Hair.dmp"];
    private readonly Dictionary<string, AssetMeshPreview> _toolScenes = [];
    private AssetMeshPreview? _shownScene;
    private readonly DispatcherTimer _toolTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _toolLog = [];
    private readonly CancellationTokenSource _toolLifetime = new();
    private CancellationTokenSource? _toolBatch;
    private Task _batchWork = Task.CompletedTask;
    private bool _toolPaused;
    private bool _toolViewer;

    private void ActivateTool(string? key)
    {
        if (key != "bmt-repack") _repackJob?.Cancel();
        if (key != "bmt-batch") _toolBatch?.Cancel();
        if (key != "bmt-models")
        {
            _modelInspector?.Deactivate();
            _cancelModelPreview?.Invoke();
        }
        _shownScene?.SetActive(key == "bmt-models" && _toolViewer);
        if (key is not null && key != _operationPage)
        {
            _toolLog.Add($"{DateTime.Now:T}  {key}");
            if (_toolLog.Count > 300) _toolLog.RemoveAt(0);
        }
        if (key == "bmt-diagnostics") _updateDiagnosticsLog?.Invoke();
        if (key == "bmt-diagnostics" && !_toolPaused && !_registryExample)
        {
            _refreshDiagnostics?.Invoke();
            _toolTimer.Start();
        }
        else _toolTimer.Stop();
    }

    private async Task DisposeToolsAsync()
    {
        _toolTimer.Stop();
        _modelInspector?.Deactivate();
        _cancelModelPreview?.Invoke();
        await _toolLifetime.CancelAsync();
        if (_modelInspector is not null) await _modelInspector.Pending;
        await _batchWork;
        await _repackWork;
        foreach (var scene in _toolScenes.Values) await scene.DisposeAsync();
        _toolLifetime.Dispose();
    }

    private static ResponsiveCommandPanel ToolBar(params UIElement[] children)
    {
        var row = new ResponsiveCommandPanel();
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    private static CheckBox ToolCheck(string text, bool value)
    {
        var box = new CheckBox { Content = Label(text), IsChecked = value, MinWidth = 0 };
        AutomationProperties.SetName(box, text);
        return box;
    }

    private static Dictionary<string, CheckBox> ToolOptions(ToolCatalog data, string key)
    {
        var result = new Dictionary<string, CheckBox>();
        foreach (var option in data.Options[key])
        {
            var box = ToolCheck(option.Title, option.Checked);
            if (option.Tip.Length != 0) ToolTipService.SetToolTip(box, option.Tip);
            result.Add(option.Key, box);
        }
        return result;
    }

    private static Dictionary<string, bool> CheckValues(Dictionary<string, CheckBox> choices) =>
        choices.ToDictionary(pair => pair.Key, pair => pair.Value.IsChecked == true);

    private Button SaveSample(string title, string filename, TextBlock status, Func<byte[]> read, Action<string>? onSaved = null)
    {
        var save = new Button { Content = title };
        save.Click += async (_, _) =>
        {
            try
            {
                var bytes = read();
                var path = await _picker.PickSaveFileAsync(filename, "Review sample", [Path.GetExtension(filename)]);
                if (path is null || _toolLifetime.IsCancellationRequested) return;
                await File.WriteAllBytesAsync(path, bytes, _toolLifetime.Token);
                onSaved?.Invoke(path);
                status.Text = "Saved " + Path.GetFileName(path);
            }
            catch (Exception error) when (!_toolLifetime.IsCancellationRequested) { status.Text = error.Message; }
            catch (Exception) when (_toolLifetime.IsCancellationRequested) { }
        };
        return save;
    }

    private FrameworkElement ToolView(string key)
    {
        if (key == "bmt-diagnostics") return ToolDiagnostics();
        var data = PrivateModel<ToolCatalog>("bethesda-tools");
        if (data is null || _artwork is null) return MissingModel();
        var names = new Dictionary<string, string>
        {
            ["models"] = "Model Tools", ["batch"] = "Batch Dump Analysis",
            ["repack"] = "Game Repacker", ["dmp"] = "DMP to ESM Converter"
        };
        var name = key[4..];
        var view = BrowserWorkspace.CreateExploreWorkspace();
        view.HasPreview = false;
        view.FillPanel = BrowserWorkspaceFillPanel.Browser;
        view.InitialBrowserWidth = new GridLength(1, GridUnitType.Star);
        view.InitialInspectorWidth = new GridLength(310);
        view.InspectorMinimumWidth = 205;
        view.Initialize(_localization, "Explore.Data", "SceneInspection.Details", "Gallery." + key);
        _workspaces.Add(view);
        view.BrowserHeader = Label(names[name], "BodyStrongTextBlockStyle");
        view.InspectorHeader = Label("Options", "ExploreSectionHeadingStyle");
        var options = ToolOptions(data, name);
        var panel = Column();
        view.InspectorContent = Scroll(panel);
        var status = Label("", "ExploreMetadataStyle");
        if (name == "models") return ModelTool(data, view, options, panel, status);
        if (name == "repack") return RepackerSample(view, data, options);

        var dumps = Options("Conversion.Dump", "Dump", ReviewDumps);
        if (name == "dmp")
        {
            var pc = Options("Conversion.Master", "PC Data", ["New Vegas / Data", "New Vegas / Data / menus"]);
            var master = Label("");
            var esm = new TextBox { Header = "Output ESM", Text = "NewVegas-Recovered.esm" };
            var bsa = new TextBox { Header = "Output BSA", Text = "NewVegas-Recovered.bsa" };
            var author = new TextBox { Header = "Author" };
            var description = new TextBox { Header = "Description", AcceptsReturn = true };
            var filter = Options("Conversion.Filter", "Log filter", ["All", "Decisions", "Warnings", "Errors only"]);
            var extras = new Dictionary<string, CheckBox>();
            var lines = new List<string[]>();
            var log = new OperationRows();
            var table = OperationTable("Conversion.Log", ["Level", "Detail"], log, line => line.Cells, out _);
            void Refresh() => log.Set(lines.Where(row => filter.SelectedIndex == 0 ||
                row[0] == new[] { "", "Decision", "Warning", "Error" }[filter.SelectedIndex]));
            filter.SelectionChanged += (_, _) => Refresh();
            var run = Command("Check conversion", () =>
            {
                lines.Clear();
                lines.Add(["Decision", $"{dumps.SelectedItem} → {esm.Text}"]);
                try
                {
                    var file = ReviewDumps[dumps.SelectedIndex];
                    var sample = File.ReadAllBytes(Path.Combine(_artwork, "demo/models/bethesda-files", file));
                    var expected = dumps.SelectedIndex == 0 ? data.TextureHash : data.SecondHash;
                    var hash = Convert.ToHexStringLower(SHA256.HashData(sample.AsSpan(data.TextureOffset, data.TextureBytes)));
                    if (hash != expected) throw new InvalidDataException("DDS checksum mismatch.");
                    lines.Add(["Decision", $"Verified the embedded DDS at offset 0x{data.TextureOffset:X}."]);
                }
                catch (Exception error)
                {
                    lines.Add(["Error", error.Message]);
                    status.Text = "Could not verify the sample.";
                    Refresh();
                    return;
                }
                if (options["PackAssets"].IsChecked == true) lines.Add(["Decision", "Requested " + bsa.Text]);
                lines.Add(["Warning", "The sample contains a texture and no recoverable plugin records."]);
                lines.Add(["Error", "No ESM or BSA can be written from this sample."]);
                Refresh();
                status.Text = "0 records · No plugin written";
            });
            var plan = SaveSample("Save plan", "dmp-to-esm-plan.json", status, () =>
                JsonSerializer.SerializeToUtf8Bytes(new
                {
                    dump = dumps.SelectedItem, master = pc.SelectedItem, author = author.Text,
                    description = description.Text, output = esm.Text, archive = options["PackAssets"].IsChecked == true ? bsa.Text : null,
                    sources = CheckValues(extras), options = CheckValues(options)
                }));
            void Validate()
            {
                var valid = pc.SelectedIndex == 0;
                master.Text = valid ? $"FalloutNV.esm · {data.MasterBytes / 1048576d:F1} MB" : "FalloutNV.esm missing";
                run.IsEnabled = plan.IsEnabled = valid && !string.IsNullOrWhiteSpace(esm.Text) &&
                    (options["PackAssets"].IsChecked != true || !string.IsNullOrWhiteSpace(bsa.Text));
            }
            pc.SelectionChanged += (_, _) => Validate();
            options["PackAssets"].Click += (_, _) => Validate();
            esm.TextChanged += (_, _) => Validate();
            bsa.TextChanged += (_, _) => Validate();
            panel.Children.Add(author);
            panel.Children.Add(description);
            foreach (var option in options.Where(p => p.Key != "PackAssets")) panel.Children.Add(option.Value);
            foreach (var path in new[] { "Xbox 360 / Data", "July prototype / Data", "PC / Data / Sound",
                "Dialogue / New Vegas review.csv", "Dialogue / Overrides.csv" }) extras.Add(path, ToolCheck(path, false));
            dumps.Header = "Dump";
            pc.Header = "PC Data";
            var form = Column(dumps, pc, master, esm, new Expander { Header = "Secondary folders and dialogue CSVs",
                Content = Column(extras.Values.ToArray()) }, options["PackAssets"], bsa, filter,
                Command("Clear log", () => { lines.Clear(); Refresh(); }), table);
            table.Height = 200;
            view.BrowserContent = JobLayout(Label("New Vegas review samples"), Scroll(form), Column(ToolBar(plan, run), status));
            Validate();
            return view;
        }

        return BatchSample(view, data, options, status);
    }
}
