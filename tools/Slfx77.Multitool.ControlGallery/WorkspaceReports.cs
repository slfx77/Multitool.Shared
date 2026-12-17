// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Presentation.Reports;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Reports;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Reports tab over the concepts' report samples; exports write nothing.</summary>
internal sealed class WorkspaceReports : IAsyncDisposable
{
    private readonly BrowserSession _session = new();
    private readonly ReportsView _view;

    private WorkspaceReports(LocalizationController localization) =>
        _view = new ReportsView(localization, static (_, _, _) => Task.CompletedTask, useReader: true) { ExportFocusedWhenUnchecked = true };

    internal static async Task<(WorkspaceReports Owner, ReportsView View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var owner = new WorkspaceReports(localization);
        switch (route.Split('?')[0].Split('/'))
        {
            case [_, "jimmy", .. var game]:
                await owner.ShowFolderAsync(site, localization, game.FirstOrDefault() ?? "boy-genius");
                return (owner, owner._view);
            case [_, "ot", ..]:
                await owner.ShowOregonAsync(site);
                return (owner, owner._view);
        }
        string folder = Path.Combine(site, "bmt-tools");
        var sizes = await ReadAsync(Path.Combine(folder, "plugin-nv.json"));
        var texts = await ReadAsync(Path.Combine(folder, "plugin-nv-reports.json"));
        await owner._session.ReplaceAsync(new FolderAssetSource(folder));
        List<ReportEntry> entries = [];
        foreach (var report in sizes.GetProperty("reports").EnumerateArray())
        {
            string name = report[0].GetString()!;
            string[] text = texts.TryGetProperty(name, out var held) ? [held[0].GetString()!] : [];
            entries.Add(new ReportEntry(name, name, report[1].GetString()!, (writer, _) => Array.ForEach(text, writer.Write))
            {
                SizeBytes = report[2].GetInt64()
            });
        }
        await owner._view.SetReportsAsync(owner._session.Current, entries, entries.First(entry => entry.FileName == "summary.txt"));
        owner._view.SetPresentationActive(true);
        return (owner, owner._view);
    }

    // AMT names the output folder and the file format on the page itself.
    private async Task ShowFolderAsync(string site, LocalizationController localization, string folder)
    {
        var source = (await ReadAsync(Path.Combine(site, "amt-tools", "folders.json"))).GetProperty("sources").EnumerateArray().First(entry => entry.GetProperty("id").GetString() == folder);
        var texts = await ReadAsync(Path.Combine(site, "models", "reports", $"awe-{folder}.json"));
        var output = new OutputBar { IsAtTop = true };
        var format = WorkspaceTool.Choice("Text", "JSON where available").Named("Format");
        format.Width = 177;
        output.Show(localization, static _ => "Output folder", new TextBox { PlaceholderText = "Choose or enter an output folder", MinWidth = 0 }, WorkspaceTool.Command("Browse…"), format,
            PanelRow.Check("Overwrite existing files"));
        _view.Options = output;
        await ShowAsync(Path.Combine(site, "amt-tools"), [.. source.GetProperty("reports").EnumerateArray().Select(report =>
            Entry(report.GetProperty("key").GetString()!, report.GetProperty("name").GetString()!, report.GetProperty("kind").GetString()!, null, texts))], null);
    }

    private async Task ShowOregonAsync(string site)
    {
        string folder = Path.Combine(site, "models", "reports");
        var reports = (await ReadAsync(Path.Combine(folder, "catalog.json"))).GetProperty("oregon-folder");
        var texts = await ReadAsync(Path.Combine(folder, "oregon.json"));
        await ShowAsync(folder, [.. reports.EnumerateArray().Select(report =>
            Entry(report.GetProperty("name").GetString()!, report.GetProperty("name").GetString()!, report.GetProperty("type").GetString()!, report.GetProperty("size").GetInt64(), texts))], "resource-summary.csv");
    }

    private async Task ShowAsync(string folder, ReportEntry[] entries, string? open)
    {
        await _session.ReplaceAsync(new FolderAssetSource(folder));
        await _view.SetReportsAsync(_session.Current, entries, entries.FirstOrDefault(entry => entry.FileName == open));
        _view.SetPresentationActive(true);
    }

    private static ReportEntry Entry(string key, string name, string type, long? size, JsonElement texts)
    {
        string text = !texts.TryGetProperty(key, out var held) ? string.Empty : held.ValueKind == JsonValueKind.String ? held.GetString()! : held[0].GetString()!;
        return new ReportEntry(key, name, type, (writer, _) => writer.Write(text)) { SizeBytes = size };
    }

    public async ValueTask DisposeAsync()
    {
        await _view.DisposeAsync();
        await _session.DisposeAsync();
    }

    private static async Task<JsonElement> ReadAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        using var json = await JsonDocument.ParseAsync(stream);
        return json.RootElement.Clone();
    }
}
