// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Reads the concept's record files: 77 types with their counts and the first records of each.</summary>
internal sealed partial class WorkspaceRecordData(string site) : IWorkspaceRecordSource
{
    private static readonly Dictionary<string, string[]> ComparedFields = new()
    {
        ["WEAP"] = ["Damage", "Clip Size", "Shots / Sec", "Value", "Weight", "Skill"], ["NPC_"] = ["Level", "Class", "Race", "Voice Type", "Factions"],
        ["CREA"] = ["Type", "Level", "Attack Damage", "Aggression", "Confidence"], ["ARMO"] = ["Equipment Type", "Damage Threshold", "Value", "Weight", "Health"],
        ["AMMO"] = ["Short Name", "Value", "Weight", "Clip Rounds"], ["ALCH"] = ["Value", "Weight", "Effects", "Addiction Chance"],
        ["SCPT"] = ["Script Type", "Variable Count", "Ref Object Count", "Compiled Size"], ["GLOB"] = ["Type Name", "Value"],
        ["TERM"] = ["Difficulty", "Menu Items", "World Placements"], ["QUST"] = ["Priority", "Script", "Objectives", "Variables"]
    };
    private static readonly (string Name, string[] Types)[] FamilyNames =
    [
        ("Characters", ["NPCs", "Creatures", "Classes", "Races", "Factions", "Reputations"]),
        ("Objects", ["Weapons", "Weapon Mods", "Ammo", "AMEF", "Projectiles", "Explosions", "Armor", "Consumables", "Ingredients", "Misc Items", "Keys", "Casino Chips", "Containers"]),
        ("Places", ["Worldspaces", "Regions", "Casinos"]),
        ("Moves", ["Perks", "Spells", "Base Effects", "Enchantments"]),
        ("Words", ["Dialogue Topics", "Dialogue Responses", "Terminals", "Notes", "Books", "Messages", "Load Screens"]),
        ("Rules", ["Globals", "Game Settings", "Actor Value Info", "Challenges", "Recipes", "Leveled Lists", "Form Lists"]),
        ("Logic", ["Quests", "Scripts", "AI Packages", "Combat Styles"])
    ];
    private static readonly Dictionary<string, string> Names = new()
    {
        ["AMEF"] = "Ammo Effects", ["GRAS"] = "Grass", ["IMGS"] = "Image Spaces", ["IDLM"] = "Idle Markers",
        ["REFR"] = "Placed Objects", ["ACHR"] = "Placed NPCs", ["ACRE"] = "Placed Creatures"
    };
    private readonly string _folder = Path.Combine(site, "bmt-tools", "records");
    private readonly Dictionary<string, (string Signature, string File, int Count)> _types = new();
    private readonly Dictionary<string, string> _typeOf = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _editors = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, int[]> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _portraits = new(StringComparer.OrdinalIgnoreCase);
    private int _sheet;

    public IReadOnlyList<RecordTypeFamily> Families { get; private set; } = [];
    public string First => SampleNames.Get("record.id");
    public IReadOnlyList<string> Orders => ["By Name", "By Editor ID", "By Form ID"];

    public IReadOnlyList<TableColumn<WorkspaceRecord>> Keys { get; } =
    [
        new("editor", "Editor ID", TableColumnKind.Text, record => record.Editor) { Width = double.NaN, Visible = false },
        new("form", "Form ID", TableColumnKind.Text, record => record.Id) { Width = double.NaN, Visible = false, Monospace = true }
    ];

    public string OrderColumn(string type, int order) => order == 1 ? "editor" : "form";

    public string SearchHint(string type) => "Find in " + Names.GetValueOrDefault(type, type);

    public IReadOnlyList<string>? Compared(string type) => ComparedFields.GetValueOrDefault(_types[type].Signature);

    public UIElement[] Commands(WorkspaceRecord record) => TypeOf(record.Id) switch
    {
        "NPCs" or "Creatures" => [new Button { Content = "Open in Actors" }, new Button { Content = "View in World" }],
        "Terminals" or "Notes" or "Books" or "Messages" or "Load Screens" => [new Button { Content = "View in Layouts" }],
        _ => []
    };

    public UIElement? Portrait(WorkspaceRecord record)
    {
        const int cell = 62, columns = 10;
        if (!_portraits.TryGetValue(record.Id, out int index)) return null;
        var (row, column) = Math.DivRem(index, columns);
        return SheetPicture.Cut(Path.Combine(site, "actors", "portraits.webp"), cell * columns, new Rect(column * cell, row * cell, cell, cell), 1);
    }

    // A picture under 64 px grows by a whole number, so its pixels stay square.
    public FrameworkElement? Picture(RecordField field)
    {
        if (!_pictures.TryGetValue(field.Value, out int[]? at)) return null;
        int zoom = Math.Max(at[2], at[3]) < 64 ? 128 / Math.Max(at[2], at[3]) : 1;
        return SheetPicture.Framed(SheetPicture.Cut(Path.Combine(site, "bmt-tools", "record-art.webp"), _sheet, new Rect(at[0], at[1], at[2], at[3]), zoom),
            $"{at[4]} × {at[5]}" + (at[4] > at[2] ? $" · shown at {at[2]} × {at[3]}" : zoom > 1 ? $" · shown at {zoom}×" : string.Empty));
    }

    private async Task LoadPicturesAsync()
    {
        foreach (var row in (await WorkspaceTool.ReadAsync(site, "actors", "actors.json")).GetProperty("rows").EnumerateArray())
            if (row.TryGetProperty("art", out var art) && art.ValueKind == JsonValueKind.Number)
                _portraits["0x" + row.GetProperty("id").GetString()] = art.GetInt32();
        var pictures = await WorkspaceTool.ReadAsync(site, "bmt-tools", "record-art.json");
        _sheet = pictures.GetProperty("sheet")[0].GetInt32();
        foreach (var picture in pictures.GetProperty("pictures").EnumerateObject())
            _pictures[picture.Name] = [.. picture.Value.EnumerateArray().Take(6).Select(number => number.GetInt32())];
    }

    /// <summary>The record an editor ID names, for the links in scripts.</summary>
    public CodeLink? Link(string word) => _editors.GetValueOrDefault(word) is { } id ? new CodeLink(id, id) : null;

    public string? TypeOf(string id) => _typeOf.GetValueOrDefault(id);

    public (string Name, int Count) Describe(string type) => (_types[type].Signature, _types[type].Count);

    public async Task LoadAsync()
    {
        await LoadPicturesAsync();
        await using var stream = File.OpenRead(Path.Combine(_folder, "index.json"));
        using var json = await JsonDocument.ParseAsync(stream);
        foreach (var type in json.RootElement.GetProperty("types").EnumerateArray())
        {
            string label = type.GetProperty("label").GetString()!;
            _types[label] = (Text(type, "sig"), type.GetProperty("file").GetString()!, type.GetProperty("count").GetInt32());
            foreach (var row in type.GetProperty("rows").EnumerateArray())
            {
                _typeOf[row[0].GetString()!] = label;
                if (row[1].GetString() is { Length: > 0 } editor) _editors[editor] = row[0].GetString()!;
            }
        }
        var placed = FamilyNames.SelectMany(family => family.Types).ToHashSet();
        Families =
        [
            .. FamilyNames.Append(("Engine", [.. _types.Keys.Where(type => !placed.Contains(type))])).Select(family => new RecordTypeFamily(family.Item1,
                [.. family.Item2.Where(_types.ContainsKey).Select(type => new RecordTypeItem(type, Names.GetValueOrDefault(type, type),
                    _types[type].Count, _types[type].Signature))]))
        ];
    }

    public async Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type)
    {
        await using var stream = File.OpenRead(Path.Combine(_folder, _types[type].File + ".json"));
        using var json = await JsonDocument.ParseAsync(stream);
        var data = json.RootElement.GetProperty("types").GetProperty(type);
        var records = data.GetProperty("records");
        return
        [
            .. data.GetProperty("rows").EnumerateArray().Select(row =>
            {
                string id = row.GetProperty("formId").GetString()!, editor = Text(row, "editorId"), name = Text(row, "label");
                bool held = records.TryGetProperty(id, out var record);
                var sections = held ? record.GetProperty("sections").EnumerateArray().Select(Section).ToList() : [];
                string kind = held ? Text(record.GetProperty("header"), "kindLine") : type;
                return new WorkspaceRecord(id, name.Length > 0 ? name : editor.Length > 0 ? editor : id, $"{kind} · {id}", sections, Compare(sections)) { Editor = editor };
            })
        ];
    }

    private static Dictionary<string, string> Compare(IReadOnlyList<RecordSection> sections)
    {
        var fields = new Dictionary<string, string>();
        foreach (var section in sections.Where(section => section.Title != "Source"))
        {
            if (section.Count is { } count) fields[section.Title] = count.ToString(CultureInfo.InvariantCulture);
            foreach (var field in section.Count is null ? section.Fields : [])
                if (field is { IsCode: false, Children.Count: 0, Name.Length: > 0, Value.Length: <= 48 } && !field.Value.Contains('\n'))
                    fields[field.Name] = field.Value;
        }
        if (!fields.ContainsKey("Level") && fields.TryGetValue("Level Multiplier (stored)", out string? share)) fields["Level"] = $"×{share} player";
        return fields;
    }

    private static RecordSection Section(JsonElement section)
    {
        string title = section.TryGetProperty("advanced", out _) ? "Source" : Text(section, "title");
        if (!section.TryGetProperty("headingList", out var list))
            return new RecordSection(title, [.. section.GetProperty("rows").EnumerateArray().Select(row => Field(row, listed: false, title))]);
        var items = list.GetProperty("subItems").EnumerateArray().Select(row => Field(row, listed: true, title)).ToList();
        return new RecordSection(title, items) { Count = list.TryGetProperty("totalCount", out var total) ? total.GetInt32() : items.Count };
    }

    private static RecordField Field(JsonElement row, bool listed, string section)
    {
        string name = Text(row, "name"), value = Text(row, "value");
        string[]? cells = null;
        if (row.TryGetProperty("col1", out _))
        {
            name = Text(row, "col1");
            value = Text(row, "col2");
            cells = [name, value, Text(row, "col3"), Text(row, "col4")];
        }
        string? target = row.TryGetProperty("link", out var link) && link.TryGetProperty("formId", out var id) ? id.GetString() : null;
        bool nameLink = listed && target is not null && name.Length > 0 && value.Length > 0 && !FormId().IsMatch(value);
        if (listed && target is not null && !nameLink && (value.Length == 0 || FormId().IsMatch(value))) (name, value) = (string.Empty, name);
        bool code = row.TryGetProperty("code", out _), picture = target is null && value.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);
        bool special = section == "SPECIAL" && double.TryParse(value, CultureInfo.InvariantCulture, out _);
        return new RecordField(name, nameLink ? value : Shown(value))
        {
            LinkTarget = target ?? (Asset().IsMatch(value) ? value : null), LinkToolTip = target, IsNameLink = nameLink, IsCode = code, Cells = cells, HasDetail = picture,
            CodeLanguage = code && !Bytes().IsMatch(value) ? CodeLanguage.Geck : CodeLanguage.Text,
            Children = row.TryGetProperty("subItems", out var items) ? [.. items.EnumerateArray().Select(item => Field(item, !row.TryGetProperty("lineGroup", out _), section))] : [],
            IsExpandedByDefault = picture || row.TryGetProperty("expandedByDefault", out var open) && open.GetBoolean(),
            Meter = special ? (double.Parse(value, CultureInfo.InvariantCulture), 10) : null,
            Color = Rgb().IsMatch(value) ? int.Parse(value.AsSpan(1, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture) : null
        };
    }

    /// <summary>One name for a value that also carries an editor ID or a form ID.</summary>
    private static string Shown(string value) => Link().Match(value) is { Success: true } match && match.Groups[1].Length > 0 ? match.Groups[1].Value : value;

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    [GeneratedRegex(@"^[^\r\n]+\.(dds|nif|kf|spt|egm|egt|tri|psa|lip|wav|ogg|mp3)$", RegexOptions.IgnoreCase)]
    private static partial Regex Asset();

    [GeneratedRegex(@"^(?:[0-9A-F]{2}\s+)*[0-9A-F]{2}\s*$")]
    private static partial Regex Bytes();

    [GeneratedRegex("^0x[0-9A-Fa-f]{8}$")]
    private static partial Regex FormId();

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6} \(\d+, \d+, \d+\)$")]
    private static partial Regex Rgb();

    [GeneratedRegex(@"^(.*?)(?:\s*\(Editor ID: [^)]+\))?\s*[\[(]0x[0-9A-Fa-f]{8}[\])]$")]
    private static partial Regex Link();
}
