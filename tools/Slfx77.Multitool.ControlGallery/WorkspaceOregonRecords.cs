// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Oregon Trail's records: the Guide Book's pages and the dialog templates of both modules.</summary>
internal sealed class WorkspaceOregonRecords(string site) : IWorkspaceRecordSource
{
    private const string Library = "OREGON32.DLL";
    private const int FirstPage = 0x5654;
    private const int FirstTitle = 2000;
    private const int Pages = 73;
    private readonly List<WorkspaceRecord> _guide = [];
    private readonly List<WorkspaceRecord> _dialogs = [];

    public IReadOnlyList<RecordTypeFamily> Families { get; private set; } = [];
    public string First => _dialogs[0].Id;
    public IReadOnlyList<string> Orders => ["By Name", "By ID", "By Details"];
    public bool HasLinks => false;

    public async Task LoadAsync()
    {
        foreach (var dialog in (await WorkspaceTool.ReadAsync(site, "otv-tools", "dialogs.json")).EnumerateArray()) _dialogs.Add(Dialog(dialog));
        _guide.AddRange((await ReadBookAsync(site)).Select(static (page, index) => Page(index, page.Title, page.Row)));
        Families =
        [
            new("Words", [new("guide", "Guide Book entries", Pages)]), new("Engine", [new("dialogs", "Dialog templates", _dialogs.Count)])
        ];
    }

    /// <summary>The Guide Book's pages: their titles from the string table, their texts from the resources.</summary>
    internal static async Task<IReadOnlyList<(string Title, JsonElement Row)>> ReadBookAsync(string site)
    {
        var (titles, texts) = (new Dictionary<int, string>(), new Dictionary<int, JsonElement>());
        var scan = await WorkspaceTool.ReadAsync(site, "otv-tools", "assets-otwin32.json");
        foreach (var row in scan.GetProperty("rows").EnumerateArray().Where(row => Text(row, "file") == Library))
        {
            if (Text(row, "kind") == "StringTable" && row.TryGetProperty("strings", out var strings))
                foreach (var text in strings.EnumerateArray()) titles[text[0].GetInt32()] = text[1].GetString()!;
            else if (Text(row, "kind") == "RcDataText" && row.GetProperty("type") is { ValueKind: JsonValueKind.Number } type && type.GetInt32() == 10)
                texts[row.GetProperty("name").GetInt32()] = row;
        }
        return [.. Enumerable.Range(0, Pages).Select(i => (titles.GetValueOrDefault(FirstTitle + i, string.Empty), texts[FirstPage + i]))];
    }

    public string? TypeOf(string id) => id == "guide" || _guide.Any(record => record.Id == id) ? "guide"
        : id == "dialogs" || _dialogs.Any(record => record.Id == id) ? "dialogs" : null;

    public string OrderColumn(string type, int order) => order == 1 ? "ID" : type == "guide" ? "Page" : "Module";

    public string SearchHint(string type) => type == "guide" ? "Find a Guide Book entry" : "Find a dialog template";

    public (string Name, int Count) Describe(string type) => type == "guide" ? ("Guide Book entries", Pages) : ("Dialog templates", _dialogs.Count);

    public IReadOnlyList<string>? Compared(string type) => type == "guide" ? ["ID", "Page", "Text"] : ["ID", "Module", "Controls", "Bounds"];

    public Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type) =>
        Task.FromResult<IReadOnlyList<WorkspaceRecord>>(type == "guide" ? _guide : _dialogs);

    private static WorkspaceRecord Dialog(JsonElement dialog)
    {
        string id = Text(dialog, "id"), module = Text(dialog, "module"), language = Text(dialog, "language"), title = Text(dialog, "title");
        RecordField[] controls =
        [
            .. dialog.GetProperty("controls").EnumerateArray().Select(control =>
                new RecordField(Text(control, "id"), Text(control, "title") is { Length: > 0 } text ? text : Text(control, "windowClass"))
                {
                    Children = [.. Common(control), .. Optional(control, ("Window class", "windowClass"), ("Title", "title"))]
                })
        ];
        return new WorkspaceRecord(string.Join('-', module == Library ? "dll" : "exe", id, language), title.Length > 0 ? title : id, "Dialog template · " + module,
        [
            new RecordSection("Dialog template",
            [
                new("Resource name", id), new("Relative path", module), new("Resource language", language), .. Common(dialog),
                .. Optional(dialog, ("Menu", "menu"), ("Window class", "windowClass"), ("Font", "font"))
            ]),
            new RecordSection("Controls", controls) { Count = controls.Length }
        ], new Dictionary<string, string>
        {
            ["ID"] = id, ["Module"] = module, ["Controls"] = controls.Length.ToString(CultureInfo.InvariantCulture), ["Bounds"] = Bounds(dialog),
            ["Language"] = language, ["Style"] = Text(dialog, "style"), ["Extended style"] = Text(dialog, "extendedStyle")
        });
    }

    private static WorkspaceRecord Page(int index, string title, JsonElement row)
    {
        string body = row.GetProperty("text")[1].GetString()!.Split('\0')[0], id = $"0x{FirstPage + index:X4}", place = $"Page {index + 1} of {Pages}";
        string line = string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return new WorkspaceRecord($"page-{FirstPage + index}", title.Length > 0 ? title : place, "Guide Book entry · " + place,
        [
            new RecordSection("Guide Book entry", [new(string.Empty, "View in Layouts") { LinkTarget = "layout" }, new(string.Empty, body)]),
            new RecordSection("Source",
            [
                new("Relative path", Library), new("Resource name", "RT_RCDATA " + id), new("Resource language", $"0x{row.GetProperty("lang").GetInt32():X4}")
            ])
        ], new Dictionary<string, string>
        {
            ["ID"] = id, ["Page"] = (index + 1).ToString(CultureInfo.InvariantCulture), ["Text"] = line.Length > 48 ? line[..47] + "…" : line,
            ["Title string"] = (FirstTitle + index).ToString(CultureInfo.InvariantCulture), ["Bytes"] = row.GetProperty("size").GetInt32().ToString("N0", CultureInfo.InvariantCulture)
        });
    }

    private static RecordField[] Common(JsonElement item) =>
        [new("Bounds in dialog units", Bounds(item)), new("Style", Text(item, "style")), new("Extended style", Text(item, "extendedStyle"))];

    private static IEnumerable<RecordField> Optional(JsonElement item, params (string Label, string Name)[] fields) =>
        fields.Select(field => new RecordField(field.Label, Text(item, field.Name))).Where(field => field.Value.Length > 0);

    private static string Bounds(JsonElement item)
    {
        var at = item.GetProperty("bounds");
        return $"({at[0]}, {at[1]}) {at[2]} × {at[3]}";
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
