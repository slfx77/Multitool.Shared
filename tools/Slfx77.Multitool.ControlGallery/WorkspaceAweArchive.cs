// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The records of one AMT archive, by type, with check boxes and an Export page that writes nothing.</summary>
internal sealed class WorkspaceAweArchive(string site, LocalizationController localization) : IWorkspaceRecordSource, IAsyncDisposable
{
    private const string All = "all", Readable = "readable", Renamed = "renamed";
    private readonly BrowserSession _session = new();
    private readonly List<WorkspaceRecord> _records = [];
    private readonly Dictionary<string, (string Kind, long Size, bool Readable, bool Renamed)> _facts = [];
    private readonly CheckMenu _filters = new(localization,
        [new CheckMenuItem(Readable, _ => "Within the original-read limit", IsOn: false), new CheckMenuItem(Renamed, _ => "Export name conflicts", IsOn: false)], "Records.Filters");
    private readonly TextBlock _checked = new() { Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"] }, _state = PanelRow.Note(string.Empty);
    private readonly TextBox _folder = new() { PlaceholderText = "Choose or enter an output folder", MinWidth = 0 };
    private readonly Button _export = WorkspaceTool.Command("Export originals…", main: true), _clear = new() { Content = "Clear selection" };
    private TableChecks<WorkspaceRecord>? _checks;

    public IReadOnlyList<RecordTypeFamily> Families { get; private set; } = [];
    public string First => _records[0].Id;
    public IReadOnlyList<string> Orders => ["By Name", "By Identity"];
    public bool HasLinks => false;
    public bool HasChecks => true;
    public UIElement ToolbarCommand => _filters;
    public IReadOnlyList<WorkspacePage> Pages { get; private set; } = [];

    public IReadOnlyList<TableColumn<WorkspaceRecord>> Keys =>
    [
        new("size", "Size", TableColumnKind.Bytes, record => _facts[record.Id].Size) { Width = double.NaN, Text = record => WorkspaceToolTable.Size(_facts[record.Id].Size) },
        new("identity", "Identity", TableColumnKind.Text, record => "records/" + record.Id) { Width = double.NaN },
        new("path", "Export path", TableColumnKind.Text, record => record.Fields["Export path"]) { Width = double.NaN, Visible = false }
    ];

    public async Task LoadAsync()
    {
        foreach (var entry in (await WorkspaceTool.ReadAsync(site, "amt-tools", "archive-water.json")).GetProperty("entries").EnumerateArray())
        {
            string id = Text(entry, "id").Split('/')[^1], kind = Text(entry, "kind");
            _facts[id] = (kind, entry.GetProperty("size").GetInt64(), entry.GetProperty("readable").GetBoolean(), entry.GetProperty("renamed").GetBoolean());
            _records.Add(new WorkspaceRecord(id, Text(entry, "originalPath"), $"{kind} · {Text(entry, "caption")}",
                [.. entry.GetProperty("detail").GetProperty("sections").EnumerateArray().Select(section => new RecordSection(Text(section, "title"),
                    [.. section.GetProperty("fields").EnumerateArray().Select(field => new RecordField(Text(field, "label"), field.GetProperty("value").ToString()))]))],
                new Dictionary<string, string> { ["Type"] = Text(entry, "chunkType"), ["Export path"] = Text(entry, "exportName") }));
        }
        Families =
        [
            new("Archive", [new(All, "All records", _records.Count)]),
            new("Types", [.. _facts.Values.GroupBy(fact => fact.Kind).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => new RecordTypeItem(group.Key, group.Key, group.Count()))])
        ];
        Pages = [new WorkspacePage("Export", "Workspace.ModelExport", Export())];
        await _session.ReplaceAsync(new FolderAssetSource(Path.Combine(site, "amt-tools")));
    }

    public string? TypeOf(string id) => _facts.ContainsKey(id) || id == All ? All : _facts.Values.Any(fact => fact.Kind == id) ? id : null;

    public string OrderColumn(string type, int order) => "identity";

    public string SearchHint(string type) => "Find a record";

    public (string Name, int Count) Describe(string type) => (type == All ? "All records" : type, _records.Count(record => type == All || _facts[record.Id].Kind == type));

    public IReadOnlyList<string> Compared(string type) => ["Type"];

    public Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type) => Task.FromResult<IReadOnlyList<WorkspaceRecord>>(_records);

    public bool Shows(string type, WorkspaceRecord record)
    {
        var fact = _facts[record.Id];
        return (type == All || fact.Kind == type) && (!_filters.IsOn(Readable) || fact.Readable) && (!_filters.IsOn(Renamed) || fact.Renamed);
    }

    public void Attach(RecordTable<WorkspaceRecord> table, Action refilter)
    {
        _filters.Changed += (_, _) => refilter();
        string source = _session.Current!.Source!.Id;
        _checks = table.Binding.AttachChecks(_session.Current, record => new AssetReference(source, record.Id));
        _checks.Changed += (_, _) => Count();
        Count();
    }

    public ValueTask DisposeAsync() => _session.DisposeAsync();

    private PanelSection Export()
    {
        var browse = new Button { Content = "Browse…" };
        browse.Click += (_, _) => _folder.Text = "Exports/water";
        Grid.SetColumn(browse, 1);
        var path = new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { _folder, browse }
        };
        _clear.Click += (_, _) => _checks?.SelectNone();
        _export.Click += (_, _) =>
        {
            if (_folder.Text.Length == 0) _folder.Text = "Exports/water";
            _state.Text = string.Create(CultureInfo.CurrentCulture, $"Exported {_checks!.SelectedCount:N0} original records.");
        };
        return new PanelSection("Original records", PanelRow.Entry("Checked", _checked), PanelRow.Above("Output folder", path),
            new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap, Children = { _export, _clear } }, _state) { Hint = "Each checked record is written as it was stored." };
    }

    private void Count()
    {
        int count = _checks!.SelectedCount;
        _checked.Text = string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? "record" : "records")}");
        (_export.IsEnabled, _clear.IsEnabled) = (count > 0, count > 0);
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;
}
