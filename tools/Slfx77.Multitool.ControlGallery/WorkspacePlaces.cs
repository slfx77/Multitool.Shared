// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>A worldspace, a cell or a map location.</summary>
internal sealed record WorkspacePlace(string Name, string Editor, string Id, string World, string Where, int Count, bool IsInterior, int Order);

/// <summary>The lists behind the world map's commands, shown in the map's place: worldspaces, interiors, all cells and locations.</summary>
internal sealed class WorkspacePlaces(string site, LocalizationController localization) : IAsyncDisposable
{
    private JsonElement[] _cells = [], _worlds = [];
    private Dictionary<string, (string Name, string Editor, int Cells)> _names = [];
    private ItemTable? _table;

    /// <summary>The page the lists open in.</summary>
    internal MapWorkspace View { get; set; } = null!;

    /// <summary>Told when a row was chosen, with the list it came from.</summary>
    internal Action<string, WorkspacePlace> Chosen { get; set; } = static (_, _) => { };

    /// <summary>Opens one list: Worldspaces, Interiors, All Cells or Locations.</summary>
    internal async Task ShowAsync(string kind)
    {
        if (_cells.Length == 0)
        {
            var catalog = await WorkspaceTool.ReadAsync(site, "bmt-maps", "catalog.json");
            (_cells, _worlds) = ([.. catalog.GetProperty("cells").EnumerateArray()], [.. catalog.GetProperty("worlds").EnumerateArray()]);
            var cells = _cells.CountBy(static cell => cell[6].GetString()!).ToDictionary();
            _names = _worlds.ToDictionary(static world => Text(world, "id"), world => (Text(world, "name"), Text(world, "editor"), cells.GetValueOrDefault(Text(world, "id"))));
        }

        WorkspacePlace[] places = [.. Places(kind).Select(static (place, at) => place with { Order = at })];
        var table = new ItemTable();
        var binding = table.Bind(Columns(kind), new Source(places), new TableOptions { Selection = TableSelection.One }, localization,
            searchFields: static place => [place.Name, place.Editor, place.Id, place.World, place.Where]);
        string things = kind == "All Cells" ? "cells" : kind.ToLowerInvariant();
        CheckBox counted = WorkspaceTool.Check(kind == "Worldspaces" ? "Has cells" : "Has objects"), named = WorkspaceTool.Check("Named only");
        var page = new TablePane(localization, table, _ => "Search " + things, "Workspace.Places",
            kind switch { "Locations" => [], "Worldspaces" => [counted], _ => [counted, named] });
        page.Search.TextChanged += (_, _) => binding.Projection.SetSearch(page.Search.Text);
        foreach (var check in (CheckBox[])[counted, named])
        {
            check.Checked += (_, _) => Narrow();
            check.Unchecked += (_, _) => Narrow();
        }

        binding.Projection.ProjectionChanged += (_, _) => Count();
        Count();
        binding.LinkInvoked += (_, link) => Choose(link.Item);
        binding.ItemActivated += (_, place) => Choose(place);
        View.Browse(_ => kind, page);
        _table?.Dispose();
        _table = table;

        void Narrow() => binding.Projection.SetPredicate(place => (counted.IsChecked != true || place.Count > 0) && (named.IsChecked != true || place.Editor.Length > 0 || !place.Name.StartsWith("Cell ", StringComparison.Ordinal)));

        void Count() => page.SetCount(_ => $"{binding.Projection.Count:N0} {things}");

        void Choose(WorkspacePlace place)
        {
            View.CloseBrowser();
            Chosen(kind, place);
        }
    }

    public ValueTask DisposeAsync()
    {
        _table?.Dispose();
        View.Dispose();
        return ValueTask.CompletedTask;
    }

    private IEnumerable<WorkspacePlace> Places(string kind) => kind switch
    {
        "Worldspaces" => _names.OrderBy(static world => world.Value.Name, StringComparer.CurrentCulture)
            .Select(static world => new WorkspacePlace(world.Value.Name, world.Value.Editor, world.Key, string.Empty, string.Empty, world.Value.Cells, false, 0)),
        "Locations" => _worlds.First(static world => Text(world, "editor") == SampleNames.Get("world.editor")).GetProperty("marks").EnumerateArray()
            .Select(static mark => new WorkspacePlace(mark[0].GetString()!, string.Empty, mark[1].GetString()!, string.Empty, Whole(mark[2]) + ", " + Whole(mark[3]), 0, false, 0))
            .OrderBy(static place => place.Name, StringComparer.CurrentCulture),
        _ => _cells.Where(cell => kind != "Interiors" || Number(cell[5]) != 0).OrderBy(static cell => Number(cell[3])).ThenBy(static cell => Number(cell[4])).Select(Cell)
            .GroupBy(static place => place.Where).SelectMany(static group => group.OrderBy(static place => place.Name, StringComparer.CurrentCulture))
    };

    private WorkspacePlace Cell(JsonElement cell)
    {
        string editor = cell[1].GetString() ?? string.Empty, where = cell[3].ValueKind == JsonValueKind.Number ? Whole(cell[3]) + ", " + Whole(cell[4]) : string.Empty;
        string name = cell[2].GetString() is { Length: > 0 } shown ? shown : editor.Length > 0 ? editor : where.Length > 0 ? "Cell " + where : "Persistent cell";
        bool inside = Number(cell[5]) != 0;
        return new WorkspacePlace(name, editor, cell[0].GetString()!, inside ? string.Empty : _names.GetValueOrDefault(cell[6].GetString()!).Editor ?? string.Empty, where, (int)Number(cell[7]), inside, 0);
    }

    private static TableColumn<WorkspacePlace>[] Columns(string kind)
    {
        TableColumn<WorkspacePlace> editor = Wide("Editor ID", static place => place.Editor, 1), id = Fixed("Form ID", 92, static place => place.Id);
        return kind switch
        {
            "Worldspaces" => [Name("Worldspace"), editor, Amount("Cells")],
            "Locations" => [Name("Location"), id, Fixed("Position", 132, static place => place.Where)],
            "Interiors" => [Name("Cell"), editor, id, Amount("Objects")],
            _ => [Name("Cell"), editor, Wide("Worldspace", static place => place.World, 1), id, Amount("Objects")]
        };

        // A cell sorts by its place in the grid, not by the digits of its name.
        static TableColumn<WorkspacePlace> Name(string caption) => new(caption, caption, TableColumnKind.Text, static place => place.Order)
        {
            Width = 2, Star = true, MinWidth = 150, Text = static place => place.Name, IsLink = static _ => true
        };

        static TableColumn<WorkspacePlace> Wide(string caption, Func<WorkspacePlace, string> text, double share) => new(caption, caption, TableColumnKind.Text, text)
        {
            Width = share, Star = true, MinWidth = 110, Text = place => text(place) is { Length: > 0 } value ? value : "\u2014"
        };

        static TableColumn<WorkspacePlace> Fixed(string caption, double width, Func<WorkspacePlace, string> text) => new(caption, caption, TableColumnKind.Text, text) { Width = width };

        static TableColumn<WorkspacePlace> Amount(string caption) => new(caption, caption, TableColumnKind.Number, static place => place.Count)
        {
            Width = 84, Text = static place => place.Count.ToString("N0", CultureInfo.CurrentCulture)
        };
    }

    private static string Text(JsonElement item, string name) => item.GetProperty(name).GetString()!;

    private static double Number(JsonElement value) => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;

    private static string Whole(JsonElement value) => Number(value).ToString("0", CultureInfo.InvariantCulture);

    private sealed class Source(IReadOnlyList<WorkspacePlace> places) : ITableRows<WorkspacePlace>
    {
        public IReadOnlyList<WorkspacePlace> Roots { get; } = places;
        public bool CanExpand(WorkspacePlace row) => false;
        public ValueTask<IReadOnlyList<WorkspacePlace>> ChildrenAsync(WorkspacePlace row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<WorkspacePlace>>([]);
        public bool CanCheck(WorkspacePlace row) => false;
        public string? CheckBlockedReason(WorkspacePlace row) => null;
        public TableStatus? Status(WorkspacePlace row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
