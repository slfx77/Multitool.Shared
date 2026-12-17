// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Records;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record DecodedSource(string Folder, string File, DecodedCategory[] Categories);
    private sealed record DecodedCategory(string Key, string Label, DecodedRow[] Rows);
    private sealed record DecodedRow(string Key, string Name, string File, string Group, RecordSection[] Sections);
    private RecordBrowserView? _decodedRecords;

    private T? PrivateModel<T>(string name) where T : class
    {
        if (_artwork is null) return null;
        var path = Path.Combine(_artwork, "demo", "models", name + ".json");
        if (!File.Exists(path)) return null;
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web);
    }

    private static FrameworkElement MissingModel() =>
        Label("Open the gallery with MULTITOOL_DESIGN_PUBLIC set to the private design review’s public folder.");

    private (ExplorePageHeader Header, SourceToolbar Commands) SampleSource(string platform)
    {
        var bar = new SourceToolbar();
        bar.SetLocalization(_localization, "Gallery.Toolbar.Empty", sourceNameKey: "Gallery.Toolbar.Path");
        return (new ExplorePageHeader { Toolbar = bar, PlatformLabel = platform }, bar);
    }

    private static void SampleSourceMenu(AppBarButton command, IEnumerable<(string Name, Action Open)> options)
    {
        var menu = new MenuFlyout();
        foreach (var (name, open) in options)
        {
            var entry = new MenuFlyoutItem { Text = name };
            entry.Click += (_, _) => open();
            menu.Items.Add(entry);
        }
        command.Flyout = menu;
    }

    private FrameworkElement NeversoftOverview()
    {
        var hawk = PrivateModel<DecodedSource>("neversoft-data/t2");
        var spider = PrivateModel<DecodedSource>("neversoft-data/sm");
        if (hawk is null || spider is null) return MissingModel();
        var (header, bar) = SampleSource("PS1");
        var overview = new OverviewSample(_localization);
        var records = new RecordBrowserView();
        records.Initialize(_localization);
        _decodedRecords = records;
        var discFiles = PrivateModel<CdCatalog>("neversoft-files/catalog");
        records.LinkInvoked += (_, e) =>
        {
            if (e.LinkTarget is DiscTarget target) OpenDiscFile(target);
        };
        records.SelectionChanged += (_, selection) =>
        {
            if (selection is not null) records.ShowRecord(selection, selection.Record.Data as RecordDocument);
        };
        var layouts = MenuLayoutsSample(out var openMenus);
        var tabs = new DataTabHost();
        tabs.Initialize(_localization);
        tabs.SetTabs([new("Overview", "Data.Tab.Overview", () => overview.View),
            new("Records", "Data.Tab.Records", () => records), new("Layouts", "Data.Tab.Layouts", () => layouts)]);
        void Open(DecodedSource source, bool folder)
        {
            openMenus(null);
            header.PlatformLabel = "PS1";
            bar.SourcePath = folder ? source.Folder : source.File;
            header.SourceLabel = source == hawk ? "Tony Hawk’s Pro Skater 2" : "Spider-Man";
            var links = folder && discFiles is not null ? new DecodedDisc(discFiles, source == hawk ? "t2" : "sm") : null;
            var counts = new List<OverviewCount>();
            var groups = new List<RecordNode>();
            foreach (var category in source.Categories)
            {
                var rows = category.Rows.Where(r => folder || r.File == source.File).ToArray();
                if (rows.Length == 0) continue;
                counts.Add(new(DocumentText.Raw(category.Label), rows.Length));
                var children = new List<RecordNode>();
                foreach (var part in rows.GroupBy(r => r.Group))
                {
                    var leaves = part.Select(row => new RecordNode(row.Key, row.Name) {
                        Detail = row.File, Data = new RecordDocument(row.Name, row.File, links?.Link(row.Sections) ?? row.Sections)
                    }).ToArray();
                    if (part.Key.Length == 0) children.AddRange(leaves);
                    else children.Add(new RecordNode(category.Key + "/" + part.Key, part.Key) { Count = leaves.Length, KnownChildren = leaves });
                }
                groups.Add(new RecordNode(category.Key, category.Label) { Count = rows.Length, KnownChildren = children });
            }
            overview.SetSource([new OverviewFact(DocumentText.Raw("Source"), bar.SourcePath)],
                [new OverviewGroup(DocumentText.Raw("Decoded records"), counts)]);
            records.SetRecords(groups);
        }
        const string thugFolder = "Tony Hawk's Underground 2/Game/Data";
        void OpenMenus(string source)
        {
            var folder = source == "folder";
            bar.SourcePath = folder ? thugFolder : $"scripts/game/menu/{source}.qb";
            header.SourceLabel = "Tony Hawk's Underground 2";
            header.PlatformLabel = "PC";
            overview.SetSource([new OverviewFact(DocumentText.Raw("Source"), bar.SourcePath)], []);
            records.SetRecords([]);
            openMenus(source);
            tabs.TrySelect("Layouts");
        }
        var fileCommand = bar.AddCommand("Gallery.Toolbar.File", "Decoded.OpenFile", new SymbolIcon(Symbol.OpenFile));
        var folderCommand = bar.AddCommand("Gallery.Toolbar.Folder", "Decoded.OpenFolder", new SymbolIcon(Symbol.Folder));
        AutomationProperties.SetAutomationId(fileCommand, "NMT.Data.OpenFile");
        AutomationProperties.SetAutomationId(folderCommand, "NMT.Data.OpenFolder");
        SampleSourceMenu(fileCommand, new[] { hawk, spider }.Select(s => (s.File, (Action)(() => Open(s, false))))
            .Concat(new[] { "gamemenu_options", "gamemenu_pause" }.Select(file => (file + ".qb", (Action)(() => OpenMenus(file))))));
        SampleSourceMenu(folderCommand, new[] { hawk, spider }.Select(s => (s.Folder, (Action)(() => Open(s, true))))
            .Append((thugFolder, () => OpenMenus("folder"))));
        Open(hawk, true);
        tabs.TrySelect("Overview");
        return WithToolbar(header, tabs);
    }
}
