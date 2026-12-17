// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Records page of every application: its record types, its comparison table, and the open record with its links.</summary>
internal sealed class WorkspaceRecords : IAsyncDisposable
{
    private readonly LocalizationController _localization;
    private readonly IWorkspaceRecordSource _data;
    private readonly ItemTable _table = new();
    private readonly RecordHead _head = new();
    private readonly RecordView _details = new() { ShowsHeading = false, Inset = new Thickness(0) };
    private readonly RecordView _links = new() { ShowsHeading = false, Inset = new Thickness(WorkspaceMetrics.Inset) };
    private readonly Border _columns = new();
    private readonly List<string> _history = [];
    private int _position = -1;
    private RecordTable<WorkspaceRecord>? _rows;
    private RecordWorkspace? _view;
    private string _type = string.Empty;

    private WorkspaceRecords(IWorkspaceRecordSource data, LocalizationController localization) => (_data, _localization) = (data, localization);

    private sealed class Rows(IReadOnlyList<WorkspaceRecord> records) : ITableRows<WorkspaceRecord>
    {
        public IReadOnlyList<WorkspaceRecord> Roots { get; } = records;
        public bool CanExpand(WorkspaceRecord row) => false;
        public ValueTask<IReadOnlyList<WorkspaceRecord>> ChildrenAsync(WorkspaceRecord row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<WorkspaceRecord>>([]);
        public bool CanCheck(WorkspaceRecord row) => true;
        public string? CheckBlockedReason(WorkspaceRecord row) => null;
        public TableStatus? Status(WorkspaceRecord row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }

    /// <summary>Reads the concept's records and opens the one the address names.</summary>
    internal static async Task<(WorkspaceRecords Owner, RecordWorkspace View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        string[] address = route.Split('?')[0].Split('/');
        bool archive = address[0] == "#awe-archive";
        IWorkspaceRecordSource data = address[1] switch
        {
            _ when archive => new WorkspaceAweArchive(site, localization),
            "t2" => new WorkspaceNeversoftRecords(site),
            "ot" => new WorkspaceOregonRecords(site),
            _ => new WorkspaceRecordData(site)
        };
        await data.LoadAsync();
        var owner = new WorkspaceRecords(data, localization);
        var view = owner.Build();
        string id = archive ? address.ElementAtOrDefault(5) ?? address.ElementAtOrDefault(4) ?? string.Empty : address[1] == "ot" ? address[^1] : string.Join('/', address.Skip(2));
        await owner.OpenAsync(data.TypeOf(id) is null ? data.First : id);
        if (archive && address.Length > 5) await owner.ShowTypeAsync(address[4], address[5]);
        if (route.Contains("view=simple", StringComparison.Ordinal)) view.IsSimpleList = true;
        if (route.Contains("pane=links", StringComparison.Ordinal)) view.ShowPanel("Links");
        if (route.Contains("pane=columns", StringComparison.Ordinal)) view.ShowPanel("Columns");
        if (route.Contains("pane=export", StringComparison.Ordinal)) view.ShowPanel("Export");
        return (owner, view);
    }

    public ValueTask DisposeAsync()
    {
        _view?.Dispose();
        _table.Dispose();
        return _data is IAsyncDisposable source ? source.DisposeAsync() : ValueTask.CompletedTask;
    }

    private RecordWorkspace Build()
    {
        foreach (var view in new[] { _details, _links })
        {
            view.Initialize(_localization);
            view.LinkInvoked += async (_, args) => await OpenAsync((string)args.LinkTarget);
            view.CodeLinks = _data.Link;
            view.Details = _data.Picture;
        }
        var page = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };
        page.Children.Add(_head);
        page.Children.Add(_details);
        _view = new RecordWorkspace(_localization, new RecordWorkspaceParts
        {
            Types = _data.Families, Table = _table, Details = page, Links = _data.HasLinks ? _links : null, Columns = _columns, HasHistory = true,
            SimpleOrders = _data.Orders, Pages = _data.Pages, Commands = [_data.ToolbarCommand ?? new Button { Content = "Export CSV" }]
        });
        _view.TypeChanged += async (_, _) => await ShowTypeAsync(_view.SelectedType!, null);
        _view.SearchChanged += (_, _) =>
        {
            _rows?.Binding.Projection.SetSearch(_view.SearchText);
            Count();
        };
        _view.ViewChanged += (_, _) => ShowView();
        _view.BackRequested += async (_, _) => await GoAsync(-1);
        _view.ForwardRequested += async (_, _) => await GoAsync(1);
        return _view;
    }

    private async Task GoAsync(int step)
    {
        _position += step;
        await OpenAsync(_history[_position], remember: false);
    }

    private async Task OpenAsync(string id, bool remember = true)
    {
        if (_data.TypeOf(id) is not { } type) return;
        if (id == type)
        {
            await ShowTypeAsync(type, null);
            return;
        }
        if (remember) Remember(id);
        if (type != _type) await ShowTypeAsync(type, id);
        else Select(id);
    }

    private void Remember(string id)
    {
        if (_position >= 0 && _history[_position] == id) return;
        _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(id);
        _position++;
    }

    private async Task ShowTypeAsync(string type, string? id)
    {
        var records = await _data.ReadAsync(type);
        _type = type;
        _view!.SelectedType = type;
        _view.SearchHint = _data.SearchHint(type);
        if (_rows is null || !_data.HasChecks)
        {
            if (_rows is not null) _rows.Binding.SelectionChanged -= OnSelectionChanged;
            _rows = new RecordTable<WorkspaceRecord>(_table, Columns(type, records), new Rows(records),
                record => [record.Name, record.Editor, record.Id, .. record.Fields.Values], _localization, _data.HasChecks);
            _columns.Child = _rows.ColumnsPage;
            _rows.Binding.SelectionChanged += OnSelectionChanged;
            _data.Attach(_rows, Narrow);
            ShowView();
        }
        Narrow();
        Select(id ?? records.First(record => _data.Shows(type, record)).Id);
    }

    private void Narrow()
    {
        if (_data.HasChecks) _rows!.Binding.Projection.SetPredicate(record => _data.Shows(_type, record));
        Count();
    }

    private List<TableColumn<WorkspaceRecord>> Columns(string type, IReadOnlyList<WorkspaceRecord> records)
    {
        var names = records.SelectMany(record => record.Fields.Keys).Distinct().Where(name => name is not ("Name" or "Editor ID" or "Form ID")
            && records.Count(record => record.Fields.ContainsKey(name)) >= 0.4 * records.Count).ToList();
        string[] chosen = _data.Compared(type) is { } curated
            ? [.. curated.Where(names.Contains)]
            : [.. names.Where(name => records.Select(record => record.Fields.GetValueOrDefault(name)).Distinct().Count() >= 2).Take(5)];
        bool Numeric(string name) => records.All(record => record.Fields.GetValueOrDefault(name) is not { Length: > 0 } text
            || double.TryParse(text, CultureInfo.InvariantCulture, out _));
        return
        [
            new("name", "Name", TableColumnKind.Text, record => record.Name) { Width = double.NaN, MinWidth = 140 },
            .. chosen.Concat(names.Except(chosen)).Select(name => new TableColumn<WorkspaceRecord>(name, name,
                name == "Level" || Numeric(name) ? TableColumnKind.Number : TableColumnKind.Text,
                record => Numeric(name) && record.Fields.TryGetValue(name, out string? value) && value.Length > 0
                    ? double.Parse(value, CultureInfo.InvariantCulture) : record.Fields.GetValueOrDefault(name))
            {
                Width = double.NaN, Visible = chosen.Contains(name), Text = record => record.Fields.GetValueOrDefault(name) is { Length: > 0 } text ? text : "—"
            }),
            .. _data.Keys
        ];
    }

    private void ShowView()
    {
        if (_rows is null) return;
        if (_view!.IsSimpleList) _rows.ShowSimple(_view.SimpleOrder > 0 ? _data.OrderColumn(_type, _view.SimpleOrder) : "name");
        else _rows.ShowDetailed();
    }

    private void Select(string id)
    {
        var row = _rows!.Binding.Projection.Rows.FirstOrDefault(row => row.Item.Id == id)?.Item;
        _rows.Binding.SelectedItem = row;
        _rows.Binding.ShowSelected();
        Show(row);
    }

    private void OnSelectionChanged(object? sender, WorkspaceRecord? record)
    {
        if (record is not null) Remember(record.Id);
        Show(record);
    }

    private void Show(WorkspaceRecord? record)
    {
        _view!.SetHistory(_position > 0, _position + 1 < _history.Count);
        if (record is null) return;
        _head.Show(record.Name, record.Caption, _data.Portrait(record), _data.Commands(record));
        _details.Show(new RecordDocument(record.Name, null, record.Sections));
        _links.Show(new RecordDocument(record.Name, null, Links(record)));
        _view.ScrollDetailsToTop();
    }

    private static List<RecordSection> Links(WorkspaceRecord record)
    {
        var groups = new List<(string Name, RecordField Field)>();
        foreach (var section in record.Sections) Walk(section.Fields, section.Title, section.Title);
        return [.. groups.GroupBy(link => link.Name, link => link.Field).Select(group => new RecordSection(group.Key, [.. group]) { Count = group.Count() })];

        void Walk(IReadOnlyList<RecordField> fields, string section, string caption)
        {
            foreach (var field in fields)
            {
                if (field.LinkTarget is not null and not "0x00000000")
                    groups.Add((section is "Inventory" or "Factions" or "AI Packages" ? section : Path.HasExtension((string)field.LinkTarget) ? "Files" : "Record links",
                        field with { Name = field.IsNameLink || field.Name.Length > 0 ? field.Name : caption, Children = [], Cells = null, HasDetail = false }));
                Walk(field.Children, section, field.Name.Length > 0 ? field.Name : caption);
            }
        }
    }

    private void Count()
    {
        var (name, count) = _data.Describe(_type);
        _view!.Status = string.Create(CultureInfo.CurrentCulture, $"{_rows!.Binding.Projection.Count} shown · {name} · {count:N0} {(count == 1 ? "record" : "records")}");
    }

}
