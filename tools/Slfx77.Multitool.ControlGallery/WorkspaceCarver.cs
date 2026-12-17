// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The File Carver over the concept's dumps: a generated one with its bytes, and one real one with totals only.</summary>
internal sealed class WorkspaceCarver : IAsyncDisposable
{
    private readonly DataTabHost _tabs = new();
    private RawWorkspace? _raw;
    private CoverageWorkspace? _coverage;
    private WorkspaceReports? _reports;

    private WorkspaceCarver()
    {
    }

    /// <summary>Opens the page an address names, for example #file/nv/dump/raw/2352.</summary>
    internal static async Task<(WorkspaceCarver Owner, FrameworkElement View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        string[] parts = route.Split('/');
        string id = parts.ElementAtOrDefault(2) ?? "dump", open = parts.ElementAtOrDefault(3) ?? "overview";
        var catalog = await WorkspaceTool.ReadAsync(site, "models", "bethesda-files", "catalog.json");
        var file = catalog.EnumerateArray().First(entry => entry.GetProperty("id").GetString() == id);
        var owner = new WorkspaceCarver();
        var source = new SourceBar(localization, "Workspace.NoSource") { SourcePath = file.GetProperty("file").GetString()! };
        source.AddCommand("Workspace.OpenFile", "Carver.OpenFile");
        source.AddCommand("Workspace.OpenFolder", "Carver.OpenFolder");
        source.AddCommand("Workspace.Analyze", "Carver.Analyze").IsEnabled = false;
        source.SetDetection("Fallout: New Vegas", file.GetProperty("platform").GetString());

        List<DataTabSpec> tabs = [new("overview", "Workspace.Overview", () => Overview(localization, file))];
        if (file.TryGetProperty("coverage", out var coverage) && coverage.ValueKind == JsonValueKind.Object)
        {
            if (file.GetProperty("bytes").GetString() is { } bytes)
            {
                owner._raw = await RawAsync(site, localization, bytes, coverage.GetProperty("regions"));
                if (open == "raw" && long.TryParse(parts.ElementAtOrDefault(4), CultureInfo.InvariantCulture, out long offset)) owner._raw.Open(offset);
                tabs.Add(new("raw", "Workspace.Raw", () => owner._raw));
            }
            owner._coverage = Coverage(localization, coverage);
            owner._coverage.GapOpened += (_, gap) =>
            {
                if (owner._raw is null) return;
                owner._tabs.TrySelect("raw");
                owner._raw.Open(gap.Offset);
            };
            tabs.Add(new("coverage", "Workspace.Coverage", () => owner._coverage));
        }
        (owner._reports, var list) = await WorkspaceReports.CreateAsync(site, localization, "#reports/nv");
        tabs.Add(new("reports", "Workspace.Reports", () => list));
        owner._tabs.Initialize(localization);
        owner._tabs.SetTabs(tabs);
        owner._tabs.TrySelect(open);
        var page = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        Grid.SetRow(owner._tabs, 1);
        page.Children.Add(source);
        page.Children.Add(owner._tabs);
        return (owner, page);
    }

    public async ValueTask DisposeAsync()
    {
        _coverage?.Dispose();
        if (_raw is not null) await _raw.DisposeAsync();
        if (_reports is not null) await _reports.DisposeAsync();
    }

    private static OverviewView Overview(LocalizationController localization, JsonElement file)
    {
        var view = new OverviewView();
        view.Initialize(localization);
        view.SetFacts([.. file.GetProperty("facts").EnumerateArray().Select(fact => new OverviewFact(
            DocumentText.Raw(fact.GetProperty("label").GetString()!), fact.GetProperty("value").GetString()!))]);
        view.SetGroups([.. file.GetProperty("groups").EnumerateArray().Select(group => new OverviewGroup(DocumentText.Raw(group.GetProperty("name").GetString()!),
            [.. group.GetProperty("rows").EnumerateArray().Select(row => new OverviewCount(DocumentText.Raw(row.GetProperty("label").GetString()!), row.GetProperty("count").GetInt64()))],
            group.GetProperty("spanning").GetBoolean()))], DocumentText.Raw(file.GetProperty("totals").GetString()!));
        return view;
    }

    private static CoverageWorkspace Coverage(LocalizationController localization, JsonElement coverage)
    {
        return new CoverageWorkspace(localization, [Totals("Coverage Summary", "summary"), Totals("Gap Classification", "classifications")],
            [.. coverage.GetProperty("gaps").EnumerateArray().Select(gap => new CoverageGap(gap.GetProperty("index").GetInt32(), gap.GetProperty("rawFileOffset").GetInt64(),
                gap.GetProperty("rawSize").GetInt64(), Text(gap, "classification")!, Text(gap, "recoverable"), Text(gap, "evidence"), Text(gap, "context")))]);

        FigureTable Totals(string title, string name)
        {
            string[][] rows = [.. coverage.GetProperty(name).EnumerateArray().Select(row => row.EnumerateArray().Select(cell => cell.GetString()!).ToArray())];
            return new FigureTable(title, rows[0], rows[1..]);
        }
    }

    private static async Task<RawWorkspace> RawAsync(string site, LocalizationController localization, string name, JsonElement regions)
    {
        var held = await WorkspaceTool.ReadAsync(site, "models", "bethesda-files", name);
        byte[] bytes = Convert.FromBase64String(held.GetProperty("base64").GetString()!);
        List<HexRegion> map = [];
        List<HexLegendEntry> legend = [];
        List<RawFile> files = [];
        foreach (var region in regions.EnumerateArray())
        {
            long offset = region.GetProperty("offset").GetInt64(), length = region.GetProperty("length").GetInt64();
            string label = Text(region, "label")!, kind = Text(region, "kind")!;
            string? file = Text(region, "filename");
            string type = Text(region, "type") ?? (file is null ? label.Split(" (")[0] : Path.GetExtension(file).TrimStart('.').ToUpperInvariant());
            var color = ArgbColor.FromArgb(0xFF000000u | uint.Parse(Text(region, "color")!.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            var area = kind == "gap" ? HexRegionKind.Gap : HexRegionKind.Data;
            map.Add(new HexRegion(offset, offset + length, file ?? label, color, area));
            var entry = new HexLegendEntry(kind == "gap" ? "Gap" : type, color, area);
            if (legend.TrueForAll(known => known.Label != entry.Label)) legend.Add(entry);
            if (kind == "asset") files.Add(new RawFile(offset, length, type, Text(region, "category") ?? "Textures", file));
        }
        var page = new RawWorkspace(localization);
        page.SaveRequested += (_, chosen) =>
        {
            page.MarkSaved(chosen);
            page.Message = "Saved " + chosen.Name;
        };
        await page.ShowAsync(new MemoryByteSource(bytes), HexRegionSet.Create(map, legend), files);
        return page;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text ? text : null;
}
