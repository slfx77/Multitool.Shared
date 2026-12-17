// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Overview tab over the concepts' samples: a plugin, a game folder, a game's records or one archive.</summary>
internal static class WorkspaceOverview
{
    internal static Task<OverviewView> CreateAsync(string site, LocalizationController localization, string route) => route.Split('?')[0].Split('/') switch
    {
        [_, "t2", ..] => RecordsAsync(site, localization),
        ["#awe-archive", ..] => ArchiveAsync(site, localization),
        [_, "jimmy", .. var folder] => FolderAsync(site, localization, folder.FirstOrDefault() ?? "boy-genius"),
        _ => PluginAsync(site, localization)
    };

    private static async Task<OverviewView> RecordsAsync(string site, LocalizationController localization)
    {
        var data = await WorkspaceTool.ReadAsync(site, "nmt-data", "thps2-records.json");
        var counts = data.GetProperty("decodedRecords").EnumerateArray().Where(row => row.GetProperty("count").GetInt64() > 0)
            .Select(row => new OverviewCount(DocumentText.Raw(row.GetProperty("name").GetString()!), row.GetProperty("count").GetInt64()) { Target = row.GetProperty("category").GetString() });
        return View(localization, [("Source", data.GetProperty("source").GetString()!)], [new OverviewGroup(DocumentText.Raw("Decoded records"), [.. counts])]);
    }

    private static async Task<OverviewView> FolderAsync(string site, LocalizationController localization, string folder)
    {
        var source = (await WorkspaceTool.ReadAsync(site, "amt-tools", "folders.json")).GetProperty("sources").EnumerateArray().First(entry => entry.GetProperty("id").GetString() == folder);
        return View(localization, Facts(source.GetProperty("facts")), [.. source.GetProperty("groups").EnumerateArray().Select(group => new OverviewGroup(DocumentText.Raw(group.GetProperty("title").GetString()!),
            [.. group.GetProperty("rows").EnumerateArray().Select(row => new OverviewCount(DocumentText.Raw(row.GetProperty("label").GetString()!), row.GetProperty("value").GetInt64()))]))]);
    }

    private static async Task<OverviewView> ArchiveAsync(string site, LocalizationController localization)
    {
        var data = await WorkspaceTool.ReadAsync(site, "amt-tools", "archive-water.json");
        var kinds = data.GetProperty("entries").EnumerateArray().GroupBy(entry => entry.GetProperty("kind").GetString()!).ToArray();
        var view = View(localization, Facts(data.GetProperty("overview").GetProperty("facts")),
            [new OverviewGroup(DocumentText.Raw("Records by type"), [.. kinds.Select(kind => new OverviewCount(DocumentText.Raw(kind.Key), kind.Count()))])]);
        var open = WorkspaceTool.Choice(["Open records", "All records", .. kinds.Select(kind => kind.Key)]).Named("Open records");
        open.Width = 135;
        view.Commands = open;
        return view;
    }

    private static (string, string)[] Facts(JsonElement facts) => [.. facts.EnumerateArray().Select(fact => (fact.GetProperty("label").GetString()!, fact.GetProperty("value").GetString()!))];

    private static OverviewView View(LocalizationController localization, (string Label, string Value)[] facts, OverviewGroup[] groups)
    {
        var view = new OverviewView();
        view.Initialize(localization);
        view.SetFacts([.. facts.Select(fact => new OverviewFact(DocumentText.Raw(fact.Label), fact.Value))]);
        view.SetGroups(groups);
        return view;
    }

    private static async Task<OverviewView> PluginAsync(string site, LocalizationController localization)
    {
        await using var stream = File.OpenRead(Path.Combine(site, "bmt-tools", "plugin-nv.json"));
        using var json = await JsonDocument.ParseAsync(stream);
        var root = json.RootElement;
        var file = root.GetProperty("file");
        var view = new OverviewView();
        view.Initialize(localization);
        view.SetFacts([.. new[] { ("File", "name"), ("Size", "size"), ("Format", "format"), ("Endianness", "endianness") }
            .Select(fact => new OverviewFact(DocumentText.Raw(fact.Item1), file.GetProperty(fact.Item2).GetString()!))]);
        List<OverviewGroup> groups = [.. root.GetProperty("breakdown").EnumerateArray().Select(group => Group(group[0].GetString()!, group[1]))];
        if (root.TryGetProperty("other", out var other) && other.ValueKind == JsonValueKind.Array) groups.Add(Group("Other record types", other) with { SpansColumns = true });
        view.SetGroups(groups, DocumentText.Raw(root.GetProperty("totals").GetString()!));
        return view;
    }

    private static OverviewGroup Group(string title, JsonElement rows) => new(DocumentText.Raw(title),
        [.. rows.EnumerateArray().Select(row => new OverviewCount(DocumentText.Raw(row[0].GetString()!), row[1].GetInt64()))]);
}
