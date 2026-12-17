// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Neversoft's skaters: the roster, the custom slots and the ready-made skaters of Create-A-Skater.</summary>
internal sealed class WorkspaceNeversoftActors(string site) : WorkspaceActorSource(site)
{
    private const int PortraitWidth = 62, PortraitHeight = 47, IconWidth = 54, IconHeight = 24, DeckWidth = 64, DeckHeight = 256;
    private static readonly string[] Styles = ["Vert", "Street", "All Around"];
    private static readonly string[] Stances = ["Regular", "Goofy"];
    private static readonly string[] Garments = ["Cap color", "Shirt color", "Sleeve color", "Pants color"];
    private readonly Dictionary<string, StackPanel> _pages = new() { ["Profile"] = new(), ["Decks"] = new(), ["Assemble"] = new(), ["Render"] = new(), ["Model"] = new() };
    private JsonElement _data;
    private DecodedImage? _portraits, _icons, _decks;

    internal override string Sheet => Path.Combine(Site, "nmt-actors", "tiles.webp");
    internal override string Still => "skater";
    internal override string SearchHint => "Search skaters";
    internal override IReadOnlyList<string> Checked => ["s0"];
    internal override IReadOnlyList<string> Cameras => ["Front", "Back", "Left", "Right", "Top", "Isometric"];
    internal override IReadOnlyList<UIElement> Display => [Toggle("Idle pose", true)];
    internal override IReadOnlyList<WorkspacePage> Pages => [.. _pages.Select(page => new WorkspacePage(page.Key, "Workspace.Skater." + page.Key, page.Value))];
    internal override IReadOnlyList<(string Id, string Name)> Groups =>
    [
        .. new (string Id, string Name)[] { ("all", "All skaters"), ("pro", "Pros"), ("secret", "Secret"), ("premade", "Pre-made"), ("custom", "Custom slots") }
            .Select(group => (group.Id, $"{group.Name} · {Rows.Count(row => group.Id == "all" || row.Kind == group.Id)}"))
    ];

    internal override async Task LoadAsync()
    {
        await base.LoadAsync();
        _data = await WorkspaceTool.ReadAsync(Site, "nmt-actors", "nmt-actors.json");
        var sheet = await WorkspaceTool.ReadAsync(Site, "nmt-actors", "tiles.json");
        int columns = sheet.GetProperty("cols").GetInt32(), width = sheet.GetProperty("w").GetInt32(), height = sheet.GetProperty("h").GetInt32();
        var cells = sheet.GetProperty("map");
        string folder = Path.Combine(Site, "nmt-actors");
        (_portraits, _icons, _decks) = await Task.Run(() => (WorkspaceActors.Decode(Path.Combine(folder, "portraits.png")),
            WorkspaceActors.Decode(Path.Combine(folder, "icons.png")), WorkspaceActors.Decode(Path.Combine(folder, "decks.webp"))));
        Rows =
        [
            .. _data.GetProperty("skaters").EnumerateArray().Select(Skater),
            .. _data.GetProperty("premades").EnumerateArray().Select((row, index) => new WorkspaceActor
            {
                Reference = "p" + index, DisplayName = Text(row, "name"), Kind = "premade", Data = row, Art = Art("p" + index),
                Captions = (Text(row, "hometown"), Text(row, "hometown")), Origin = $"SLUS_010.66 · pre-made {index}",
                Words = [Text(row, "hometown"), Text(row, "stem")]
            })
        ];

        Rect? Art(string id) => cells.TryGetProperty(id, out var cell) ? Cell(cell.GetInt32(), columns, width, height) : null;

        WorkspaceActor Skater(JsonElement row)
        {
            string id = "s" + Text(row, "index"), model = row.GetProperty("models")[0].GetString()!;
            string kind = model == "error" ? "custom" : row.GetProperty("available").GetBoolean() ? "pro" : "secret";
            string caption = kind == "custom" ? "Created in Create-A-Skater"
                : $"{(kind == "secret" ? "Secret · " : "")}{Styles[row.GetProperty("style").GetInt32()]} · {Stances[row.GetProperty("stance").GetInt32()]}";
            return new WorkspaceActor
            {
                Reference = id, DisplayName = Text(row, "name"), Kind = kind, Data = row, Art = Art(id), Captions = (caption, caption),
                Origin = $"SLUS_010.66 · skater row {Text(row, "index")}" + (kind == "custom" ? "" : $" · {model}.psx"), Words = [Text(row, "short"), model]
            };
        }
    }

    internal override void Show(WorkspaceActor actor)
    {
        bool made = actor.Kind == "premade";
        Fill(_pages["Profile"], made ? Made(actor.Data) : Profile(actor));
        Fill(_pages["Decks"], PanelSection.Untitled(made ? PanelRow.Note("No decks.") : Decks(actor.Data)));
        Fill(_pages["Assemble"], made ? Assemble(actor) : [PanelSection.Untitled(StartFrom(0), WorkspaceTool.Command("Open " + Text(Premades[0], "name"), main: true))]);
        Fill(_pages["Render"], [
            new PanelSection("Display", WorkspaceTool.Check("Idle pose", on: true)),
            new PanelSection("Original hardware", WorkspaceTool.Check("Warped textures", on: false), WorkspaceTool.Check("Reduced colors", on: false)),
            new PanelSection("Render PNG", Command("Capture current native viewport…"),
                PanelRow.Entry("Tile size (px)", new NumberBox { Value = 256, Minimum = 1, Maximum = 1024 })),
            .. Batch("Skaters to include", ["Checked in view", "All skaters with a model"], ["PNG tile", "GLB (.glb)", "Blender (.blend)"],
                "1 skater · 1 PNG file · 256 px", "Export selected as PNG…", "Review skaters", SampleNames.Get("skater.row"))
        ]);
        List<UIElement> exports = [Command("Export as GLB…", main: true), Command("Export as Blender (.blend)…")];
        if (made) exports.Add(Command("Export as PlayStation model (.psx + .psh)…"));
        else exports.Add(Link($"Open {actor.Data.GetProperty("models")[0].GetString()}.psx in Assets"));
        Fill(_pages["Model"], Model(actor, [new("Body part"), new("Source")], [.. exports]));
    }

    private JsonElement[] Premades => [.. _data.GetProperty("premades").EnumerateArray()];

    private UIElement[] Profile(WorkspaceActor actor)
    {
        var row = actor.Data;
        string outfits = actor.Kind == "custom" ? "Built in Create-A-Skater" : string.Join(", ",
            row.GetProperty("models").EnumerateArray().Select(model => model.GetString()!).Where(model => !model.EndsWith("_L", StringComparison.OrdinalIgnoreCase)));
        var names = _data.GetProperty("abilities").EnumerateArray().Select(name => name.GetString()!);
        var sections = new List<UIElement>
        {
            PanelSection.Untitled(Portrait(row, row.GetProperty("face").GetInt32()), PanelRow.Facts(("Short name", Text(row, "short")),
                ("Available at start", row.GetProperty("available").GetBoolean() ? "Yes" : "No (secret)"), ("Portrait", Text(row, "portrait")), ("Outfits", outfits))),
            new PanelSection("Abilities", Stack(names.Zip(row.GetProperty("abilities").EnumerateArray(), (name, value) => PanelRow.Meter(name, value.GetInt32(), 10))))
        };
        string[] lines = [.. row.GetProperty("bio").EnumerateArray().Select(line => line.GetString()!)];
        var open = Link("Open in Records");
        if (lines.Length == 0) sections.Add(PanelSection.Untitled(open));
        else sections.Add(new PanelSection("Biography", Plain(string.Join('\n', lines)), open));
        return [.. sections];
    }

    private UIElement[] Made(JsonElement row)
    {
        int[] hues = Hues(row);
        var edit = WorkspaceTool.Command("Edit in Assemble");
        return
        [
            PanelSection.Untitled(Portrait(row, face: 0), PanelRow.Facts(("Name", Text(row, "name")), ("Hometown", Text(row, "hometown")),
                ("Age", Text(row, "age")), ("Weight", Text(row, "weight") + " lb"))),
            new PanelSection("Parts", PanelRow.Facts(("Head", Head(row)), ("Shirt", Part("shirts", row, "torso")), ("Logo", Part("shirts", row, "logo")),
                ("Legs", Part("legs", row, "legs")), ("Socks", Part("socks", row, "socks")), ("Shoes", Part("shoes", row, "shoes")))),
            new PanelSection("Colors", Stack(Garments.Select((name, slot) => PanelRow.Key(Swatch(hues[slot], slot), name, hues[slot] == 0 ? "No change" : $"Color {hues[slot] + 1}"))), edit)
        ];
    }

    private UIElement[] Assemble(WorkspaceActor actor)
    {
        var row = actor.Data;
        int[] hues = Hues(row);
        var body = new List<UIElement>
        {
            PanelRow.Entry("Head", WorkspaceTool.Choice(Head(row))), PanelRow.Entry("Shirt", WorkspaceTool.Choice(Part("shirts", row, "torso"))),
            PanelRow.Entry("Logo", WorkspaceTool.Choice(Part("shirts", row, "logo")))
        };
        foreach (string part in (string[])["legs", "socks", "shoes"]) body.Add(PanelRow.Entry(char.ToUpperInvariant(part[0]) + part[1..], Parts(part, row.GetProperty(part).GetInt32())));
        int[] weights = [.. Enumerable.Range(0, 16).Select(step => 70 + step * 5)];
        var weight = WorkspaceTool.Choice([.. weights.Select(pounds => pounds + " lb")]);
        weight.SelectedIndex = Array.IndexOf(weights, row.GetProperty("weight").GetInt32());
        return
        [
            PanelSection.Untitled(StartFrom(int.Parse(actor.Reference.AsSpan(1), CultureInfo.InvariantCulture))),
            new PanelSection("Body", [.. body]),
            new PanelSection("Colors", [.. Garments.Select((name, slot) => new ColorField(name, Colors(slot), hues[slot]))]),
            new PanelSection("Skater", PanelRow.Entry("Name", new TextBox { Text = actor.DisplayName, MaxLength = 15 }),
                PanelRow.Entry("Hometown", new TextBox { Text = Text(row, "hometown"), MaxLength = 15 }),
                PanelRow.Entry("Age", new NumberBox { Value = row.GetProperty("age").GetInt32(), Minimum = 5, Maximum = 55 }), PanelRow.Entry("Weight", weight),
                PanelRow.Entry("Style", Segments(Styles, 0, row.GetProperty("style").GetInt32())), PanelRow.Entry("Stance", Segments(Stances, 3, row.GetProperty("stance").GetInt32())),
                new Button { Content = "Reset to " + actor.DisplayName, IsEnabled = false })
        ];
    }

    private Grid StartFrom(int index)
    {
        var names = WorkspaceTool.Choice([.. Premades.Select(row => Text(row, "name"))]);
        names.SelectedIndex = index;
        return PanelRow.Entry("Start from", names);
    }

    private ComboBox Parts(string list, int selected)
    {
        var choice = WorkspaceTool.Choice([.. _data.GetProperty("parts").GetProperty(list).EnumerateArray().Select(part => Text(part, "label"))]);
        choice.SelectedIndex = selected;
        return choice;
    }

    private string Part(string list, JsonElement row, string name) =>
        row.GetProperty(name).ValueKind == JsonValueKind.Number ? Text(_data.GetProperty("parts").GetProperty(list)[row.GetProperty(name).GetInt32()], "label") : "None";

    private string Head(JsonElement row)
    {
        if (row.GetProperty("head").ValueKind != JsonValueKind.Number) return Text(_data.GetProperty("codeHeads")[row.GetProperty("codeHead").GetInt32()], "label");
        var head = _data.GetProperty("parts").GetProperty("heads")[row.GetProperty("head").GetInt32()];
        return $"{Text(head, "label")} · skin tone {Text(head, "tone")}" + (head.GetProperty("hidden").GetBoolean() ? " · staff face" : "");
    }

    private static int[] Hues(JsonElement row) => [.. row.GetProperty("hues").EnumerateArray().Select(hue => hue.GetInt32())];

    private Color Swatch(int hue, int slot)
    {
        uint code = uint.Parse(_data.GetProperty("swatches")[hue][slot].GetString().AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return Color.FromArgb(255, (byte)(code >> 16), (byte)(code >> 8), (byte)code);
    }

    private ColorChoice[] Colors(int slot) => [.. _data.GetProperty("hues").EnumerateArray().Select((hue, index) => index == 0
        ? new ColorChoice("No change", Swatch(0, slot))
        : new ColorChoice($"Color {index + 1}", Swatch(index, slot), string.Create(CultureInfo.CurrentCulture,
            $"Color {index + 1} · {hue[0].GetInt32()}°, saturation ×{hue[1].GetInt32() / 128.0:0.00}, value ×{hue[2].GetInt32() / 128.0:0.00}")))];

    private Grid Portrait(JsonElement row, int face)
    {
        int style = row.GetProperty("style").GetInt32(), stance = row.GetProperty("stance").GetInt32();
        var icons = new StackPanel
        {
            Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { Icon(style, Styles[style]), Icon(3 + stance, Stances[stance]) }
        };
        Grid.SetColumn(icons, 1);
        return new Grid
        {
            ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
            Children = { Picture(_portraits!, new Rect(face * PortraitWidth, 0, PortraitWidth, PortraitHeight), PortraitWidth * 2, PortraitHeight * 2, 3), icons }
        };
    }

    private StackPanel Icon(int index, string? name)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap, Children = { Picture(_icons!, new Rect(index * IconWidth, 0, IconWidth, IconHeight), IconWidth, IconHeight, 0) } };
        if (name is not null) line.Children.Add(new TextBlock { Text = name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        return line;
    }

    private StackPanel Segments(string[] names, int firstIcon, int selected)
    {
        var group = new StackPanel { Spacing = WorkspaceMetrics.Gap };
        for (int i = 0; i < names.Length; i++)
        {
            var button = new ToggleButton
            {
                Content = Icon(firstIcon + i, names[i]), IsChecked = i == selected, Padding = new Thickness(4, 3, 10, 3), HorizontalAlignment = HorizontalAlignment.Left
            };
            button.Click += (_, _) =>
            {
                foreach (var other in group.Children.OfType<ToggleButton>()) other.IsChecked = other == button;
            };
            group.Children.Add(button);
        }
        return group;
    }

    private Grid Decks(JsonElement row)
    {
        var page = new Grid { ColumnSpacing = 10, RowSpacing = 10, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
        int count = 0;
        foreach (var deck in row.GetProperty("decks").EnumerateArray())
        {
            var name = new TextBlock { Text = Text(deck, "name"), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], FontSize = 13 };
            var note = PanelRow.Note($"Deck {count + 1} · {Text(deck, "graphic")}");
            note.FontSize = 11;
            name.HorizontalAlignment = note.HorizontalAlignment = HorizontalAlignment.Center;
            var card = new StackPanel
            {
                Children = { Picture(_decks!, new Rect(deck.GetProperty("art").GetInt32() * DeckWidth, 0, DeckWidth, DeckHeight), 48, 192, 4), name, note }
            };
            name.Margin = new Thickness(0, 6, 0, 0);
            if (count % 2 == 0) page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(card, count % 2);
            Grid.SetRow(card, count / 2);
            page.Children.Add(card);
            count++;
        }
        return page;
    }

    private static Border Picture(DecodedImage sheet, Rect part, double width, double height, double radius) => new()
    {
        Width = width, Height = height, CornerRadius = new CornerRadius(radius), HorizontalAlignment = HorizontalAlignment.Center,
        Background = new ImageBrush { ImageSource = WorkspaceActors.Bitmap(ImageThumbnailFitter.Fit(Cut(sheet, part), (int)Math.Max(Math.Max(width, height), Math.Max(part.Width, part.Height)))), Stretch = Stretch.Fill }
    };

    private static Border Plain(string text) => new Border
    {
        Padding = new Thickness(12, 8, 12, 8), BorderThickness = new Thickness(1),
        Child = new TextBlock { Text = text, FontFamily = new FontFamily("Consolas"), FontSize = 13, LineHeight = 19, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
    }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreSceneBrush");

    private static HyperlinkButton Link(string text) => WorkspaceTool.Link(text);

    private static StackPanel Stack(IEnumerable<UIElement> rows)
    {
        var page = new StackPanel();
        foreach (var row in rows) page.Children.Add(row);
        return page;
    }
}
