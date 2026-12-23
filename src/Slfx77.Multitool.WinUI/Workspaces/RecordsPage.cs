// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The Records page of every application: its record types, its comparison table, and the open record with its links.</summary>
/// <remarks>The application supplies an <see cref="IWorkspaceRecordSource" />; the page owns the table, history and panels.</remarks>
public sealed class RecordsPage : IAsyncDisposable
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
    private int _typeRequest;

    /// <summary>The most records All types shows for one search.</summary>
    private const int FindLimit = 200;
    private bool _all;
    private bool _rowsFound;
    private CancellationTokenSource? _finding;
    private DispatcherQueueTimer? _pause;

    private RecordsPage(IWorkspaceRecordSource data, LocalizationController localization) => (_data, _localization) = (data, localization);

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

    /// <summary>Reads the source, builds the page and opens a record, or the source's first one.</summary>
    /// <param name="data">The application's records.</param>
    /// <param name="localization">The window's localization controller.</param>
    /// <param name="id">The record or type to open; null or unknown opens <see cref="IWorkspaceRecordSource.First" />.</param>
    public static async Task<RecordsPage> CreateAsync(IWorkspaceRecordSource data, LocalizationController localization, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(localization);
        await data.LoadAsync();
        var page = new RecordsPage(data, localization);
        page.View = page.Build();
        await page.OpenAsync(id is not null && data.TypeOf(id) is not null ? id : data.First);
        return page;
    }

    /// <summary>The page: types, table and record panels.</summary>
    public RecordWorkspace View { get; private set; } = null!;

    /// <summary>Releases the table and the source when it is disposable.</summary>
    public async ValueTask DisposeAsync()
    {
        _pause?.Stop();
        if (_finding is not null)
        {
            await _finding.CancelAsync();
            _finding.Dispose();
        }
        _view?.Dispose();
        _table.Dispose();
        if (_data is IAsyncDisposable source)
        {
            await source.DisposeAsync();
        }
    }

    private RecordWorkspace Build()
    {
        foreach (var view in new[] { _details, _links })
        {
            view.Initialize(_localization);
            view.LinkInvoked += async (_, args) =>
            {
                if (args.LinkTarget is string id && _data.TypeOf(id) is not null)
                {
                    await OpenAsync(id);
                }
                else
                {
                    await _data.OpenLinkAsync(args.LinkTarget);
                }
            };
            view.CodeLinks = _data.Link;
            view.Details = _data.Picture;
        }
        var page = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };
        page.Children.Add(_head);
        page.Children.Add(_details);
        _view = new RecordWorkspace(_localization, new RecordWorkspaceParts
        {
            Types = _data.Families,
            HasAllTypes = _data.FindsAll,
            Table = _table,
            Details = page,
            Links = _data.HasLinks ? _links : null,
            Columns = _columns,
            HasHistory = true,
            SimpleOrders = _data.Orders,
            Pages = _data.Pages,
            Commands = ToolbarCommands()
        });
        _view.TypeChanged += async (_, _) =>
        {
            if (_view.SelectedType == RecordTypeList.AllTypesId)
            {
                await ShowAllAsync();
            }
            else
            {
                await ShowTypeAsync(_view.SelectedType!, null);
            }
        };
        // All types reads the whole source for a search, so it waits for a pause in typing.
        _pause = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _pause.Interval = TimeSpan.FromMilliseconds(250);
        _pause.IsRepeating = false;
        _pause.Tick += async (_, _) => await FindAsync();
        _view.SearchChanged += (_, _) =>
        {
            if (_all)
            {
                _pause.Stop();
                _pause.Start();
                return;
            }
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

    /// <summary>Raised after the page shows a record, or null when nothing is selected.</summary>
    public event EventHandler<WorkspaceRecord?>? RecordShown;

    /// <summary>Opens a record, or a type when the id names one, remembering it in the page's history.</summary>
    public Task OpenAsync(string id) => OpenAsync(id, remember: true);

    private async Task OpenAsync(string id, bool remember)
    {
        if (_data.TypeOf(id) is not { } type)
        {
            return;
        }
        if (id == type)
        {
            await ShowTypeAsync(type, null);
            return;
        }
        if (remember)
        {
            Remember(id);
        }
        if (type != _type)
        {
            await ShowTypeAsync(type, id);
        }
        else
        {
            Select(id);
        }
    }

    /// <summary>Reads the open type again and shows the open record as it is now, for a source whose records change later.</summary>
    /// <remarks>The table is built again, so a source with check boxes starts with none checked.</remarks>
    public async Task RefreshAsync()
    {
        if (_all)
        {
            await FindAsync();
            return;
        }
        var id = _rows?.Binding.SelectedItem?.Id;
        if (_rows is not null && _data.HasChecks)
        {
            _rows.Binding.SelectionChanged -= OnSelectionChanged;
            _rows = null;
        }
        await ShowTypeAsync(_type, id);
    }

    private void Remember(string id)
    {
        if (_position >= 0 && _history[_position] == id)
        {
            return;
        }
        _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(id);
        _position++;
    }

    /// <summary>Opens All types: the search box then finds records of every type.</summary>
    public async Task ShowAllAsync()
    {
        _all = true;
        _type = RecordTypeList.AllTypesId;
        _view!.SelectedType = RecordTypeList.AllTypesId;
        _view.SearchHint = Text("Records.FindInAll");
        await FindAsync();
    }

    private async Task FindAsync()
    {
        if (!_all)
        {
            return;
        }
        var request = ++_typeRequest;
        if (_finding is not null)
        {
            await _finding.CancelAsync();
            _finding.Dispose();
        }
        _finding = new CancellationTokenSource();
        var token = _finding.Token;
        var text = _view!.SearchText.Trim();
        IReadOnlyList<WorkspaceRecord> found;
        try
        {
            found = text.Length == 0 ? [] : await _data.FindAllAsync(text, FindLimit + 1, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        if (request != _typeRequest || !_all)
        {
            return;
        }
        IReadOnlyList<WorkspaceRecord> shown = found.Count > FindLimit ? [.. found.Take(FindLimit)] : found;
        if (_rows is not null)
        {
            _rows.Binding.SelectionChanged -= OnSelectionChanged;
        }
        _rows = new RecordTable<WorkspaceRecord>(_table,
            [
                new("name", Text("Records.Column.Name"), TableColumnKind.Text, record => record.Name) { Width = double.NaN, MinWidth = 140 },
                new("type", Text("Records.Column.Type"), TableColumnKind.Text, TypeName) { Width = double.NaN },
                .. _data.Keys
            ],
            new Rows(shown), record => [record.Name, record.Editor, record.Id], _localization, false);
        _rowsFound = true;
        _columns.Child = _rows.ColumnsPage;
        _rows.Binding.SelectionChanged += OnSelectionChanged;
        ShowView();
        var culture = _localization.Language.Culture;
        var types = shown.Select(record => _data.TypeOf(record.Id)).Distinct().Count();
        _view.Status = Status();

        string TypeName(WorkspaceRecord record) => _data.TypeOf(record.Id) is { } type ? _data.Describe(type).Name : string.Empty;

        string Status()
        {
            if (text.Length == 0)
            {
                return Text("Records.AllTypes.Empty");
            }
            if (found.Count > FindLimit)
            {
                return string.Format(culture, Text("Records.AllMatches.First"), FindLimit);
            }
            if (shown.Count == 1)
            {
                return Text("Records.AllMatches.One");
            }
            return string.Format(culture, Text(types == 1 ? "Records.AllMatches.OneType" : "Records.AllMatches.Many"), shown.Count, types);
        }
    }

    /// <summary>Shows a type's records with a text in the search box, and selects the first row the search shows.</summary>
    /// <remarks>For an address listed more than once: the person picks the occurrence, and only that pick is remembered.</remarks>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record to select, or null for the first row the search shows.</param>
    /// <param name="search">The text for the search box.</param>
    public async Task ShowTypeAsync(string type, string? id, string search)
    {
        ArgumentNullException.ThrowIfNull(search);
        _view!.SearchText = search;
        await ShowTypeAsync(type, id);
    }

    /// <summary>Shows a type's records and selects one, or the first the type shows.</summary>
    public async Task ShowTypeAsync(string type, string? id)
    {
        // Two types read at once: only the latest request shows, whichever read finishes last.
        var request = ++_typeRequest;
        _all = false;
        _pause?.Stop();
        var records = await _data.ReadAsync(type);
        if (request != _typeRequest)
        {
            return;
        }
        _type = type;
        _view!.SelectedType = type;
        _view.SearchHint = _data.SearchHint(type);
        if (_rows is null || !_data.HasChecks || _rowsFound)
        {
            _rowsFound = false;
            if (_rows is not null)
            {
                _rows.Binding.SelectionChanged -= OnSelectionChanged;
            }
            _rows = new RecordTable<WorkspaceRecord>(_table, Columns(type, records), new Rows(records),
                record => [record.Name, record.Editor, record.Id, .. record.Fields.Values], _localization, _data.HasChecks);
            _columns.Child = _rows.ColumnsPage;
            _rows.Binding.SelectionChanged += OnSelectionChanged;
            _data.Attach(_rows, Narrow);
            ShowView();
        }
        _rows.Binding.Projection.SetSearch(_view.SearchText);
        Narrow();
        // Without an address the first row the search and the source's filters show opens.
        Select(id ?? _rows.Binding.Projection.Rows.FirstOrDefault()?.Item.Id ?? records.First(record => _data.Shows(type, record)).Id);
    }

    private void Narrow()
    {
        if (_data.HasChecks)
        {
            _rows!.Binding.Projection.SetPredicate(record => _data.Shows(_type, record));
        }
        Count();
    }

    private List<TableColumn<WorkspaceRecord>> Columns(string type, IReadOnlyList<WorkspaceRecord> records)
    {
        var names = records.SelectMany(record => record.Fields.Keys).Distinct().Where(name => name is not ("Name" or "Editor ID" or "Form ID")
            && records.Count(record => record.Fields.ContainsKey(name)) >= 0.4 * records.Count).ToList();
        string[] chosen = _data.Compared(type) is { } curated
            ? [.. curated.Where(names.Contains)]
            : [.. names.Where(name => records.Select(record => record.Fields.GetValueOrDefault(name)).Distinct().Count() >= 2).Take(5)];
        TableColumn<WorkspaceRecord> FieldColumn(string name)
        {
            // Classify once for this type. Sorting and copying call Value repeatedly for individual rows.
            var numeric = records.All(record => record.Fields.GetValueOrDefault(name) is not { Length: > 0 } text
                || double.TryParse(text, CultureInfo.InvariantCulture, out _));
            return new TableColumn<WorkspaceRecord>(name, name,
                name == "Level" || numeric ? TableColumnKind.Number : TableColumnKind.Text,
                record =>
                {
                    var value = record.Fields.GetValueOrDefault(name);
                    return numeric && value is { Length: > 0 } ? double.Parse(value, CultureInfo.InvariantCulture) : value;
                })
            {
                Width = double.NaN, Visible = chosen.Contains(name), Text = record => record.Fields.GetValueOrDefault(name) is { Length: > 0 } text ? text : "—"
            };
        }

        return
        [
            new("name", Text("Records.Column.Name"), TableColumnKind.Text, record => record.Name) { Width = double.NaN, MinWidth = 140 },
            .. chosen.Concat(names.Except(chosen)).Select(FieldColumn),
            .. _data.Keys
        ];
    }

    private void ShowView()
    {
        if (_rows is null)
        {
            return;
        }
        if (_view!.IsSimpleList)
        {
            _rows.ShowSimple(_view.SimpleOrder > 0 && !_all ? _data.OrderColumn(_type, _view.SimpleOrder) : "name");
        }
        else
        {
            _rows.ShowDetailed();
        }
    }

    private void Select(string id)
    {
        var row = _rows!.Binding.Projection.Rows.FirstOrDefault(row => row.Item.Id == id)?.Item;
        if (row is null && _view!.SearchText.Length > 0)
        {
            // The record is in the type but the search hides it: opening it clears the search.
            _view.SearchText = string.Empty;
            _rows.Binding.Projection.SetSearch(string.Empty);
            Count();
            row = _rows.Binding.Projection.Rows.FirstOrDefault(row => row.Item.Id == id)?.Item;
        }
        _rows.Binding.SelectedItem = row;
        _rows.Binding.ShowSelected();
        Show(row);
    }

    private void OnSelectionChanged(object? sender, WorkspaceRecord? record)
    {
        if (record is not null)
        {
            Remember(record.Id);
        }
        Show(record);
    }

    private void Show(WorkspaceRecord? record)
    {
        _view!.SetHistory(_position > 0, _position + 1 < _history.Count);
        if (record is null)
        {
            RecordShown?.Invoke(this, null);
            return;
        }
        _head.Show(record.Name, record.Caption, _data.Portrait(record), _data.Commands(record));
        _details.Show(new RecordDocument(record.Name, null, record.Sections));
        _links.Show(new RecordDocument(record.Name, null, Links(record)));
        if (_data.Pages.Count > 0)
        {
            _view.ShowPages([.. _data.Pages.Where(page => _data.ShowsPage(record, page.Id)).Select(page => page.Id)]);
        }
        _view.ScrollDetailsToTop();
        RecordShown?.Invoke(this, record);
    }

    private List<RecordSection> Links(WorkspaceRecord record)
    {
        var groups = new List<(string Name, RecordField Field)>();
        foreach (var section in record.Sections)
        {
            Walk(section.Fields, section.Title, section.Title);
        }
        return [.. groups.GroupBy(link => link.Name, link => link.Field).Select(group => new RecordSection(group.Key, [.. group]) { Count = group.Count() })];

        void Walk(IReadOnlyList<RecordField> fields, string section, string caption)
        {
            foreach (var field in fields)
            {
                if (field.LinkTarget is not null and not "0x00000000")
                {
                    groups.Add((Group(field.LinkTarget),
                        field with { Name = field.IsNameLink || field.Name.Length > 0 ? field.Name : caption, Children = [], Cells = null, CellLinks = null, HasDetail = false }));
                }
                // A table row's other columns can link too, such as a placement's cell.
                for (var column = 1; column < (field.Cells?.Count ?? 0); column++)
                {
                    if (field.CellLink(column) is { } cellTarget and not "0x00000000")
                    {
                        groups.Add((Group(cellTarget), new RecordField(field.Name.Length > 0 ? field.Name : caption, field.Cells![column])
                        {
                            LinkTarget = cellTarget,
                            LinkToolTip = field.LinkToolTip
                        }));
                    }
                }
                Walk(field.Children, section, field.Name.Length > 0 ? field.Name : caption);
            }

            string Group(object target)
            {
                if (_data.LinkGroup(target) is { } own)
                {
                    return own;
                }
                if (section is "Inventory" or "Factions" or "AI Packages")
                {
                    return section;
                }
                return target is not string path || Path.HasExtension(path) ? Text("Records.Links.Files") : Text("Records.Links.Records");
            }
        }
    }

    private void Count()
    {
        if (_all)
        {
            return;
        }
        var (name, count) = _data.Describe(_type);
        var culture = _localization.Language.Culture;
        _view!.Status = string.Format(culture, Text(count == 1 ? "Records.Status.One" : "Records.Status.Many"), _rows!.Binding.Projection.Count, name, count);
    }

    private UIElement[] ToolbarCommands()
    {
        if (_data.ToolbarCommand is { } command)
        {
            return [command];
        }

        return _data.HasExportCsv ? [ExportCsv()] : [];
    }

    private Button ExportCsv()
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, catalog => Strings(catalog.Culture).GetString("Records.ExportCsv"));
        return button;
    }

    private string Text(string key) => Strings(_localization.Language.Culture).GetString(key);

    private IStringCatalog Strings(CultureInfo culture) => SharedStrings.Create(culture, _localization.Language.IsPseudoLocalized);
}
