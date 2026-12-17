// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private readonly Dictionary<NavigationViewItem, (string Key, string Caption)> _panelItems = [];
    private readonly Dictionary<string, FrameworkElement> _panelSamples = [];

    private void RegisterSamples()
    {
        var menu = _shell.ExploreNavigationItem;
        foreach (var (key, name, glyph) in new[] {
            ("nmt-scripts", "Script Decompiler", "\uE943"), ("scripts", "AWE folder Data", "\uE943"), ("archive", "Bethesda Archive Extractor", "\uE8B7"),
            ("reports", "Reports", "\uE9D2"), ("awe-recovery", "OMT carving", "\uE721"),
            ("recovery", "Recovery examples", "\uE721"), ("nmt-archive", "Neversoft Archive Extractor", "\uE8B7"),
            ("hash", "Hash Reviewer", "\uE8EC"),
            ("unpack", "Game Unpacker", "\uE8B7"), ("setup", "Game setup", "\uE90F"),
            ("bmt-ddx", "DDX to DDS Converter", "\uEB9F"),
            ("bmt-models", "Model Tools", "\uE809"), ("bmt-repack", "Game Repacker", "\uE8B7"),
            ("bmt-dmp", "DMP to ESM Converter", "\uE74E"), ("bmt-batch", "Batch Dump Analysis", "\uE8B7"),
            ("bmt-diagnostics", "Diagnostics", "\uE9D9"), ("bmt-views", "Skyrim Dialogue Views", "\uE8F2"),
            ("nmt-files", "Neversoft Files", "\uE8B7"), ("nmt-mesh", "Neversoft Meshes", "\uE809"), ("nmt-overview", "Game Data Overview", "\uE80A"), ("awe-meshes", "AWE Meshes", "\uE809"),
            ("awe-textures", "AWE Textures", "\uEB9F"), ("awe-sounds", "AWE Audio", "\uE8D6"),
            ("awe-assets", "AWE Archive Assets", "\uE8B7"), ("oregon-assets", "Oregon Assets", "\uE8B7"), ("oregon-catalog", "Oregon resource catalog", "\uE8A5"),
            ("bmt-overview", "Bethesda Data Overview", "\uE80A"), ("bmt-coverage", "Bethesda File Carver", "\uE721") })
        {
            var item = new NavigationViewItem { Content = name, Icon = new FontIcon { Glyph = glyph } };
            AutomationProperties.SetAutomationId(item, "Gallery.Panel." + key);
            menu.MenuItems.Insert(1 + _panelItems.Count, item);
            _panelItems.Add(item, (key, name));
        }
    }

    private bool SelectSample(object? selection)
    {
        var sample = selection is NavigationViewItem item ? _panelItems.GetValueOrDefault(item) : default;
        string? key = sample.Key;
        if (key != "document-files") { _documentPause?.Invoke(); }
        ActivateTool(key);
        _nmtMesh?.SetActive(key == "nmt-mesh");
        if (key != "nmt-files") _pendingDiscTarget = null;
        _neversoftFiles?.SetActive(key == "nmt-files");
        _scripts?.SetActive(key == "nmt-scripts");
        _aweMeshes?.SetActive(key == "awe-meshes");
        _aweTextures?.SetActive(key == "awe-textures");
        _aweSounds?.SetActive(key == "awe-sounds");
        _cabinet?.SetActive(key == "awe-assets");
        _oregonAssets?.SetActive(key == "oregon-assets");
        _aweScripts?.SetActive(key == "scripts");
        _recoveryHex?.SetPresentationActive(key == "bmt-coverage");
        if (key != "oregon-catalog") _catalogExport?.Cancel();
        if (key != "nmt-archive") _preJob?.Cancel();
        if (key != "archive") { _bsaJob?.Cancel(); }
        _omtRecovery?.SetActive(key == "awe-recovery");
        if (key != "bmt-ddx") _ddxJob?.Cancel();
        _catalogContents?.SetPresentationActive(key == "oregon-catalog");
        if (_operationPage != key) _operationPlayback.Cancel();
        _operationPage = key;
        if (key != null)
        {
            if (!_panelSamples.ContainsKey(key))
            {
                var view = key switch {
                    "document-files" => DocumentFiles(),
                    "document-wiki" => DocumentWiki(),
                    "nmt-scripts" => ScriptSample(),
                    "scripts" => AweScriptsSample(),
                    "unpack" => UnpackSample(),
                    "setup" => SetupSample(),
                    "bmt-ddx" => DdxSample(),
                    "bmt-models" or "bmt-repack" or "bmt-dmp" or "bmt-batch" or "bmt-diagnostics" => ToolView(key),
                    "nmt-mesh" => MeshConverterSample(),
                    "nmt-overview" => NeversoftOverview(),
                    "oregon-catalog" => OregonOverview(),
                    "awe-meshes" => AweMedia("meshes"),
                    "awe-textures" => AweMedia("textures"),
                    "awe-sounds" => AweMedia("sounds"),
                    "awe-assets" => AweCabinet(),
                    "nmt-files" => NeversoftFiles(),
                    "nmt-archive" => PreExtraction(),
                    "archive" => BethesdaArchiveSample(),
                    "awe-recovery" => OmtRecoverySample(),
                    "hash" => HashReview(),
                    "oregon-assets" => OregonAssets(),
                    "bmt-overview" => BethesdaFileSample(false),
                    "bmt-coverage" => BethesdaFileSample(true),
                    _ => TableSample(key, sample.Caption)
                };
                _pages.Children.Add(view);
                _panelSamples.Add(key, view);
            }
        }
        foreach (var pair in _panelSamples)
            pair.Value.Visibility = pair.Key == key ? Visibility.Visible : Visibility.Collapsed;
        if (key == "oregon-catalog" && _pendingTrailPage is { } page)
        {
            _pendingTrailPage = null;
            _openTrailPage?.Invoke(page);
        }
        if (key == "nmt-files") RevealPendingFile();
        foreach (var pane in _reportPanes) pane.SetPageActive(pane.Page == key || pane.Page == "data" && ReferenceEquals(selection, DataItem));
        return key != null;
    }

    private BrowserWorkspace TableSample(string key, string caption)
    {
        var tables = Read<Dictionary<string, Table[]>>("ExplorePanels")
            .Where(pair => pair.Key.StartsWith(key + "/", StringComparison.Ordinal))
            .SelectMany(pair => pair.Value.Select(table => key == "recovery"
                ? table with { Label = (pair.Key.EndsWith("/nv", StringComparison.Ordinal) ? "Bethesda" : "AWE") + " · " + table.Label }
                : table)).ToArray();
        return Records(tables, key, caption);
    }

    private void InspectSample(BrowserWorkspace view, string key, Table table, Row row)
    {
        view.InspectorHeader = Label(row.Title, "ExploreSectionHeadingStyle");
        var details = Column(Label(row.Subtitle, "ExploreMetadataStyle"));
        foreach (var pair in row.Fields) details.Children.Add(ExplorePropertyRow.Text(pair[0], pair[1]));
        var data = Label(JsonSerializer.Serialize(table.Columns.Zip(row.Cells).ToDictionary(p => p.First, p => p.Second),
            new JsonSerializerOptions { WriteIndented = true }));
        data.IsTextSelectionEnabled = true;
        data.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
        var status = Label("", "ExploreMetadataStyle");
        var scope = Options("Sample.ExportScope", "Rows to save", ["Selected row", "Entire sample"]);
        var save = new Button { Content = "Save CSV" };
        save.Click += async (_, _) =>
        {
            save.IsEnabled = false;
            try
            {
                var file = await _picker.PickSaveFileAsync(table.Label + ".csv", "CSV", [".csv"]);
                if (file == null) return;
                var rows = scope.SelectedIndex == 0 ? new[] { row } : table.Rows;
                static string Csv(string[] values) => string.Join(",", values.Select(v => "\"" + v.Replace("\"", "\"\"") + "\""));
                await File.WriteAllLinesAsync(file, rows.Select(r => Csv(r.Cells)).Prepend(Csv(table.Columns)));
                status.Text = "Saved " + Path.GetFileName(file);
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { save.IsEnabled = true; }
        };
        var export = Column(Label("Sample data only. CSV contains the listed metadata.", "ExploreMetadataStyle"),
            scope, save, status);
        view.InspectorContent = new ExploreInspector("Inspect selection", "Gallery." + key + ".Inspector",
            ("Details", details), ("Contents", Column(Label("Sample fields", "BodyStrongTextBlockStyle"), data)),
            ("Export", export));
    }
}
