// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Bethesda's actors: NPCs and creatures from a plugin, with one of them on the stage.</summary>
internal sealed class WorkspaceBethesdaActors(string site) : WorkspaceActorSource(site)
{
    private static readonly string[] Special = ["Strength", "Perception", "Endurance", "Charisma", "Intelligence", "Agility", "Luck"];
    private readonly Dictionary<string, StackPanel> _pages = new() { ["Display"] = new(), ["Statistics"] = new(), ["Inventory"] = new(), ["Render"] = new(), ["Model"] = new() };

    internal override string Sheet => Path.Combine(Site, "actors", "portraits.webp");
    internal override string Still => "actor";
    internal override string SearchHint => "Search NPCs";
    internal override IReadOnlyList<WorkspaceChoice> Kinds => [new("NPC", "Workspace.Npcs"), new("Creature", "Workspace.Creatures")];
    internal override IReadOnlyList<string> Checked => [SampleNames.Get("actor.id")];
    internal override IReadOnlyList<string> Cameras => ["Front", "Isometric", "Side", "Back", "Top"];
    internal override bool BrowsesClips => true;
    internal override IReadOnlyList<UIElement> Display => [Toggle("Full body", true), Toggle("Armor", true), Toggle("Weapon", true), Toggle("Idle pose", true)];
    internal override UIElement Filters => new StackPanel { Children = { WorkspaceTool.Check("Named only", on: true), WorkspaceTool.Check("Show Editor ID") } };
    internal override IReadOnlyList<WorkspacePage> Pages => [.. _pages.Select(page => new WorkspacePage(page.Key, "Workspace." + page.Key, page.Value))];

    internal override async Task LoadAsync()
    {
        await base.LoadAsync();
        var data = await WorkspaceTool.ReadAsync(Site, "actors", "actors.json");
        int cell = data.GetProperty("cell").GetInt32(), columns = data.GetProperty("cols").GetInt32();
        Rows =
        [
            .. data.GetProperty("rows").EnumerateArray().Select(row => new WorkspaceActor
            {
                Reference = Text(row, "id"), DisplayName = Text(row, "name"), Kind = Text(row, "kind"), Data = row,
                Captions = ("0x" + Text(row, "id"), Text(row, "editor") + " · 0x" + Text(row, "id")),
                Origin = $"FalloutNV.esm · {(Text(row, "kind") == "NPC" ? "NPC_" : "CREA")} 0x{Text(row, "id")}",
                Words = [Text(row, "editor"), "0x" + Text(row, "id"), Text(row, "race")],
                Art = int.TryParse(Text(row, "art"), out int art) ? Cell(art, columns, cell, cell) : null
            })
        ];
    }

    internal override void Show(WorkspaceActor actor)
    {
        var row = actor.Data;
        var identity = Section(row, "Identity");
        if (actor.Kind != "NPC")
        {
            Fill(_pages["Display"], PanelSection.Untitled(PanelRow.Facts(("Editor ID", Text(row, "editor")), ("Type", "Creature"))));
            Fill(_pages["Statistics"], Nothing("No statistics."));
        }
        else if (identity.Length > 0)
        {
            Fill(_pages["Display"], PanelSection.Untitled(PanelRow.Facts([.. identity, .. Section(row, "Appearance"), .. Section(row, "AI & Scripts")])),
                new PanelSection("Head parts", PanelRow.Facts(Section(row, "Head Parts"))));
            Fill(_pages["Statistics"], PanelSection.Untitled(PanelRow.Facts([("Level", Text(row, "level")), .. identity.Where(fact => fact.Label == "Actor Flags")])),
                new PanelSection("SPECIAL", PanelRow.Facts(Section(row, "SPECIAL"))), new PanelSection("Skills", PanelRow.Facts(Section(row, "Skills"))),
                new PanelSection("Factions", PanelRow.Facts(Section(row, "Factions"))), new PanelSection("AI packages", PanelRow.Facts(Section(row, "AI Packages"))));
        }
        else
        {
            Fill(_pages["Display"], PanelSection.Untitled(PanelRow.Facts(("Form ID", "0x" + actor.Reference), ("Editor ID", Text(row, "editor")), ("Race", Text(row, "race")),
                ("Class", Text(row, "cls")), ("Level", Text(row, "level")), ("Health", Text(row, "health")))));
            Fill(_pages["Statistics"], PanelSection.Untitled(PanelRow.Facts(("Level", Text(row, "level")), ("Health", Text(row, "health")), ("Class", Text(row, "cls")))),
                new PanelSection("SPECIAL", PanelRow.Facts([.. Special.Select((name, index) => (name, Value(row, index)))])));
        }
        ShowInventory(row);
        Fill(_pages["Render"], Render(actor));
        Fill(_pages["Model"], Model(actor, [new("Mesh"), new("Skinned", 52, AlignsRight: true), new("Triangles", 60, AlignsRight: true), new("Maps", 34, AlignsRight: true)],
            Command("Export as GLB…", main: true), Command("Export as Blender (.blend)…")));
    }

    private static string Value(JsonElement row, int index) =>
        row.TryGetProperty("special", out var special) && special.ValueKind == JsonValueKind.Array ? special[index].ToString() : string.Empty;

    private static PanelSection Nothing(string text) => PanelSection.Untitled(PanelRow.Note(text));

    private static (string Label, string Value)[] Section(JsonElement row, string title) => !row.TryGetProperty("sections", out var sections) ? []
        : [.. sections.EnumerateArray().Where(section => section[0].GetString() == title)
            .SelectMany(section => section[1].EnumerateArray()).Select(field => (field[0].GetString()!, field[1].GetString()!))];

    private void ShowInventory(JsonElement row)
    {
        var items = Section(row, "Inventory");
        if (items.Length == 0)
        {
            Fill(_pages["Inventory"], Nothing("No inventory data."));
            return;
        }
        var table = new PanelTable(new PanelTableColumn("Item"), new PanelTableColumn("Count", 60, AlignsRight: true), new PanelTableColumn("Plugin", 84));
        table.Show(items.Select(item => new[]
        {
            item.Label + "\n" + (item.Label.StartsWith("WithAmmo", StringComparison.Ordinal) ? "Leveled" : "Authored"), item.Value.TrimStart('x'), "FalloutNV.esm"
        }));
        Fill(_pages["Inventory"],
            new PanelSection("Preview", PanelRow.Entry("Level", Number(double.NaN, 1, 65535)), PanelRow.Entry("Seed", Number(1, 0, uint.MaxValue)),
                WorkspaceTool.Row(WorkspaceTool.Command("Generate preview"), WorkspaceTool.Command("Show authored"))),
            new PanelSection("Items", table));
    }

    private UIElement[] Render(WorkspaceActor actor)
    {
        var parts = new Grid { ColumnSpacing = 8 };
        string[] names = ["Full body", "Armor", "Weapon", "Idle pose"];
        for (int i = 0; i < names.Length; i++)
        {
            if (i < 2) parts.ColumnDefinitions.Add(new ColumnDefinition());
            if (i < 2) parts.RowDefinitions.Add(new RowDefinition());
            var check = WorkspaceTool.Check(names[i], on: true);
            Grid.SetColumn(check, i % 2);
            Grid.SetRow(check, i / 2);
            parts.Children.Add(check);
        }
        var sample = new Border
        {
            Style = (Style)Application.Current.Resources["WorkspaceStageStyle"], Height = 300,
            Child = actor.Reference == Checked[0] ? new Image { Source = new BitmapImage(new Uri(Path.Combine(Site, "actors", "render-front.webp"))) } : PanelRow.Note("No preview.")
        };
        return
        [
            new PanelSection("Display", parts),
            new PanelSection("Render PNG", Command("Capture current native viewport…"), PanelRow.Note("Software sprite views"),
                PanelRow.Entry("Perspective", WorkspaceTool.Choice("Front (single view)", "Isometric (4 views)", "Side (4 views)", "Trimetric (4 views)")),
                PanelRow.Entry("Elevation: 0°", new Slider { Minimum = -90, Maximum = 90 }), PanelRow.Entry("Resolution (px)", Number(512, 64, 4096)),
                sample, PanelRow.Note("1 file · 512 px · 0°"), Command("Export as PNG…")),
            .. Batch("Actors to include", ["Checked in view", "All NPCs"], ["PNG", "GLB (.glb)", "Blender (.blend)"], "1 NPC · 1 PNG file · 512 px",
                "Export selected as PNG…", "Review actors", SampleNames.Get("actor.row"))
        ];
    }

    private static NumberBox Number(double value, double minimum, double maximum) => new() { Value = value, Minimum = minimum, Maximum = maximum };
}
