// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Neversoft's records: skaters with their abilities as bars, parts, levels, tricks, gaps and texts.</summary>
internal sealed class WorkspaceNeversoftRecords(string site) : IWorkspaceRecordSource
{
    private static readonly string[] FamilyOrder = ["Characters", "Objects", "Places", "Moves", "Words", "Rules", "Logic", "Engine"];
    private static readonly Dictionary<string, string[]> Columns = new()
    {
        ["Skaters"] = ["Style", "Stance", "Air", "Hang time", "Ollie", "Speed", "Spin", "Landing", "Switch", "Rail balance", "Lip balance", "Manuals"],
        ["Presets"] = ["Hometown", "Age", "Weight (lb)", "Style", "Stance"], ["CreateParts"] = ["Part", "File", "Index", "Geometry group"],
        ["Levels"] = ["Location", "Competition", "Initially locked", "Goals"], ["Tricks"] = ["Authored point values", "Animation slots", "Complete record"],
        ["Gaps"] = ["Category", "Base points", "Gap ID"], ["Text"] = ["Index"]
    };
    private readonly Dictionary<string, (string Name, List<WorkspaceRecord> Rows)> _types = [];
    private readonly Dictionary<string, string> _typeOf = [];
    private JsonElement _textures;
    private JsonElement _sheets;
    private JsonElement _tiles;

    public IReadOnlyList<RecordTypeFamily> Families { get; private set; } = [];
    public string First => "Skaters/0/0";
    public IReadOnlyList<string> Orders => ["By Name", "By Index", "By File"];

    public async Task LoadAsync()
    {
        var assets = await WorkspaceTool.ReadAsync(site, "nmt-assets", "nmt-assets.json");
        (_textures, _sheets) = (assets.GetProperty("textures"), assets.GetProperty("sheets"));
        _tiles = await WorkspaceTool.ReadAsync(site, "nmt-actors", "tiles.json");
        var families = FamilyOrder.ToDictionary(name => name, _ => new List<RecordTypeItem>());
        foreach (var root in (await WorkspaceTool.ReadAsync(site, "nmt-data", "thps2-records.json")).GetProperty("records").EnumerateArray())
        {
            string name = Text(root, "name"), family = name switch { "Gaps" => "Rules", "Text" => "Words", _ => name };
            var groups = root.GetProperty("children").EnumerateArray().ToArray();
            foreach (var group in groups.Any(child => child.TryGetProperty("document", out _)) ? [root] : groups)
            {
                string type = Text(group, "key");
                var rows = new List<WorkspaceRecord>();
                Walk(group, null, rows);
                foreach (var row in rows) _typeOf[row.Id] = type;
                _typeOf[type] = type;
                _types[type] = (Text(group, "name"), rows);
                families[family].Add(new RecordTypeItem(type, Text(group, "name"), rows.Count));
            }
        }
        Families = [.. families.Where(family => family.Value.Count > 0).Select(family => new RecordTypeFamily(family.Key, family.Value))];
    }

    public string? TypeOf(string id) => _typeOf.GetValueOrDefault(id);

    public string OrderColumn(string type, int order) => order == 1 ? "Index" : "File";

    public string SearchHint(string type) => "Find in " + _types[type].Name;

    public (string Name, int Count) Describe(string type) => (_types[type].Name, _types[type].Rows.Count);

    public IReadOnlyList<string>? Compared(string type) => Columns.GetValueOrDefault(type);

    public Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type) => Task.FromResult<IReadOnlyList<WorkspaceRecord>>(_types[type].Rows);

    public UIElement[] Commands(WorkspaceRecord record) => Actor(record) is null ? [] : [new Button { Content = "Open in Actors" }];

    public UIElement? Portrait(WorkspaceRecord record)
    {
        if (Actor(record) is not { } actor || !_tiles.GetProperty("map").TryGetProperty(actor, out var at)) return null;
        int columns = _tiles.GetProperty("cols").GetInt32(), width = _tiles.GetProperty("w").GetInt32(), height = _tiles.GetProperty("h").GetInt32();
        var (row, column) = Math.DivRem(at.GetInt32(), columns);
        return SheetPicture.Cut(Path.Combine(site, "nmt-actors", "tiles.webp"), columns * width, new Rect(column * width, row * height, width, height), 62d / height);
    }

    public FrameworkElement? Picture(RecordField field)
    {
        if (field.LinkTarget is not string path || !_textures.TryGetProperty(path, out var at)) return null;
        double width = at[3].GetInt32(), height = at[4].GetInt32(), side = Math.Max(width, height);
        // A small bitmap grows by a whole number, so its pixels stay square.
        double scale = side <= 128 ? Math.Floor(128 / side) : Math.Min(1, 256 / side);
        var sheet = _sheets[at[0].GetInt32()];
        var picture = SheetPicture.Cut(Path.Combine(site, "nmt-assets", sheet[0].GetString()!), sheet[1].GetInt32(),
            new Rect(at[1].GetInt32(), at[2].GetInt32(), width, height), scale);
        return SheetPicture.Framed(picture, $"{width} × {height}" + scale switch
        {
            > 1 => $" · shown at {scale}×",
            < 1 => $" · shown at {Math.Round(width * scale)} × {Math.Round(height * scale)}",
            _ => string.Empty
        });
    }

    private static string? Actor(WorkspaceRecord record) => record.Id.Split('/') switch
    {
        ["Skaters", _, var index] => "s" + index,
        ["Presets", _, var index] => "p" + index,
        _ => null
    };

    // A type's rows are every record under its group; a group inside it, such as the parts' Heads, is a column.
    private void Walk(JsonElement node, string? part, List<WorkspaceRecord> rows)
    {
        foreach (var child in node.GetProperty("children").EnumerateArray())
        {
            if (child.TryGetProperty("document", out var document)) rows.Add(Record(child, document, part, Text(node, "name")));
            else Walk(child, Text(child, "name"), rows);
        }
    }

    private WorkspaceRecord Record(JsonElement node, JsonElement document, string? part, string type)
    {
        var fields = new Dictionary<string, string>();
        string id = Text(node, "key"), detail = Text(node, "detail"), caption = Text(document, "caption");
        if (part is not null) fields["Part"] = part;
        var sections = new List<RecordSection>();
        foreach (var section in document.GetProperty("sections").EnumerateArray())
        {
            string title = Text(section, "title");
            int? count = section.TryGetProperty("count", out var number) && number.ValueKind == JsonValueKind.Number ? number.GetInt32() : null;
            var rows = section.GetProperty("fields").EnumerateArray().Select(field => Field(field, title)).ToArray();
            sections.Add(new RecordSection(title, rows) { Count = count });
            if (count is { } total) fields[title] = total.ToString(CultureInfo.InvariantCulture);
            else
                foreach (var field in rows.Where(field => field is { Name.Length: > 0, Value.Length: > 0 and <= 48, Children.Count: 0 } && !field.Value.Contains('\n')))
                    fields[field.Name] = field.Value;
        }
        fields.TryAdd("Index", id[(id.LastIndexOf('/') + 1)..]);
        if (detail.Length > 0) fields["File"] = detail;
        return new WorkspaceRecord(id, Text(node, "name"), string.Join(" · ", new[] { part ?? type, caption }.Where(text => text.Length > 0)), sections, fields);
    }

    private RecordField Field(JsonElement row, string section)
    {
        string name = Text(row, "name"), value = Text(row, "value");
        RecordField[] children = row.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Array
            ? [.. fields.EnumerateArray().Select(field => Field(field, section))] : [];
        // A nameless field that holds others, such as a deck, is named by its value.
        if (name.Length == 0 && children.Length > 0) (name, value) = (value, string.Empty);
        string bitmap = "CD/" + value.ToLowerInvariant();
        string? target = Text(row, "link") is { Length: > 0 } link ? link
            : value.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) && _textures.TryGetProperty(bitmap, out _) ? bitmap : null;
        bool picture = target is not null && _textures.TryGetProperty(target, out _);
        return new RecordField(name, value)
        {
            Children = children, LinkTarget = target, LinkToolTip = target, HasDetail = picture,
            IsExpandedByDefault = picture || row.TryGetProperty("expanded", out var open) && open.ValueKind == JsonValueKind.True,
            Meter = section == "Abilities" && int.TryParse(value, out int amount) ? (amount, 10) : null
        };
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
