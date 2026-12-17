// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record WorldCell(string Id, string Editor, string Name, int? X, int? Y, bool Interior, string World,
        int Placed, int Navigation)
    {
        public string GridText => Interior ? "Interior" : $"{X}, {Y}";
        public string Title => Name.Length > 0 ? Name : Editor.Length > 0 ? Editor : "Cell " + GridText;
    }

    private sealed record WorldPoint(string Id, string Name, int X, int Y, int Z, string Category, bool Disabled = false,
        int Symbol = -1, string? Type = null);

    private sealed record WorldArea(string Id, string Name, string Editor, ReviewGrid? Land, ReviewGrid Extent,
        double Low, double High, WorldPoint[] Marks, int ObjectCount, WorldCell[] Cells);

    private sealed record AtlasIndex(WorldArea Main, WorldArea[] Areas, WorldCell[] Cells, Dictionary<string, WorldPoint[]> Objects,
        Dictionary<uint, string> Categories)
    {
        public static AtlasIndex Load(string folder)
        {
            using var file = File.OpenRead(Path.Combine(folder, "catalog.json"));
            using var json = JsonDocument.Parse(file);
            var data = json.RootElement;
            static int? Coord(JsonElement value) => value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;
            var cells = data.GetProperty("cells").EnumerateArray().Select(c => new WorldCell(c[0].GetString()!,
                c[1].GetString()!, c[2].GetString()!, Coord(c[3]), Coord(c[4]), c[5].GetInt32() != 0, c[6].GetString()!,
                c[7].GetInt32(), c[8].GetInt32())).ToArray();
            var groups = cells.ToLookup(c => c.World);
            var areas = data.GetProperty("worlds").EnumerateArray().Select(w =>
            {
                string id = w.GetProperty("id").GetString()!;
                var group = groups[id].ToArray();
                var extent = new ReviewGrid(group.Min(c => c.X!.Value), group.Max(c => c.X!.Value),
                    group.Min(c => c.Y!.Value), group.Max(c => c.Y!.Value));
                ReviewGrid? land = w.TryGetProperty("bounds", out var b)
                    ? new ReviewGrid(b[0].GetInt32(), b[1].GetInt32(), b[2].GetInt32(), b[3].GetInt32()) : null;
                var marks = w.GetProperty("marks").EnumerateArray().Select(m => new WorldPoint(m[1].GetString()!,
                    m[0].GetString()!, m[2].GetInt32(), m[3].GetInt32(), m[4].GetInt32(), "Map Marker",
                    Symbol: m[5].GetInt32())).ToArray();
                bool range = w.TryGetProperty("range", out var r);
                return new WorldArea(id, w.GetProperty("name").GetString()!, w.GetProperty("editor").GetString()!, land,
                    extent, range ? r[0].GetDouble() : 0, range ? r[1].GetDouble() : 0, marks,
                    w.GetProperty("sampledObjects").GetInt32(), group);
            }).ToArray();
            // The private snapshot predates BMT's current ObjectBoundsIndex category rules.
            // Use the same correction table for its named samples and packed overview points.
            var corrections = Path.Combine(folder, "..", "new-vegas-map-categories.json");
            var categories = (File.Exists(corrections)
                ? JsonSerializer.Deserialize<Dictionary<string, uint[]>>(File.ReadAllBytes(corrections))! : [])
                .SelectMany(group => group.Value.Select(id => (Id: id, Name: group.Key)))
                .ToDictionary(entry => entry.Id, entry => entry.Name);
            string Category(JsonElement obj) => categories.GetValueOrDefault(
                Convert.ToUInt32(obj[0].GetString(), 16), obj[7].GetString()!);
            var objects = data.GetProperty("objects").EnumerateObject().ToDictionary(p => p.Name, p =>
                p.Value.EnumerateArray().Select(o => new WorldPoint(o[0].GetString()!, o[1].GetString()!, o[3].GetInt32(),
                    o[4].GetInt32(), o[5].GetInt32(), Category(o), o[6].GetBoolean(), Type: o[2].GetString())).ToArray());
            return new(areas.Single(a => a.Id == data.GetProperty("main").GetString()), areas, cells, objects, categories);
        }
    }

    private sealed partial class BethesdaMapSample
    {
        private sealed partial class Atlas
        {
            private sealed record Entry(string Name, string Editor, string Id, string Grid, int? Count, object Target);
            private enum ListKind { Worlds, Interiors, Cells, Locations }
            private readonly TextBox _query = new() { PlaceholderText = "Search name, editor ID, form ID or grid", MinWidth = 0 };
            private readonly CheckBox _named = ToolCheck("Named only", false), _populated = ToolCheck("With objects", false);
            private readonly TextBlock _matches = Label("", "ExploreMetadataStyle");
            private readonly Grid _browser = new() { Visibility = Visibility.Collapsed, Padding = new Thickness(8) };
            private readonly ScriptRows<Entry> _rows = new();
            private readonly ItemTable _table = new();
            private ItemTableBinding<Entry> _selection = null!;
            private Entry[] _entries = [];
            private ListKind _kind;
            private Button? _opener;

            private static TableColumn<Entry>[] Columns(string countKey) =>
                [
                    new("name", "Gallery.Column.Name", TableColumnKind.Text, e => e.Name) { Star = true, MinWidth = 156 },
                    new("editor", "Gallery.Column.EditorID", TableColumnKind.Text, e => e.Editor) { Width = 166 },
                    new("id", "Gallery.Column.FormID", TableColumnKind.Text, e => e.Id) { Width = 100 },
                    new("grid", "Gallery.World.Grid", TableColumnKind.Text, e => e.Grid) { Width = 98 },
                    new("count", countKey, TableColumnKind.Text, e => e.Count?.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) ?? "") { Width = 88 }
                ];

            private void SetupBrowser()
            {
                AutomationProperties.SetAutomationId(_query, "Map.Search");
                AutomationProperties.SetAutomationId(_table, "Map.Catalog");
                _selection = _table.Bind<Entry>(Columns("Gallery.World.Placed"), _rows, new TableOptions(), _app._localization);
                var go = Command("Open", OpenSelected);
                go.IsEnabled = false;
                AutomationProperties.SetAutomationId(go, "Map.Open");
                _selection.SelectionChanged += (_, row) => go.IsEnabled = row != null;
                _table.DoubleTapped += (_, _) => OpenSelected();
                _query.TextChanged += (_, _) => Filter();
                _named.Click += (_, _) => Filter();
                _populated.Click += (_, _) => Filter();
                var close = Command("Close", CloseBrowser);
                _browser.Children.Add(JobLayout(Column(_query, ToolBar(_named, _populated)), _table, ToolBar(go, close, _matches)));
                _browser.KeyDown += (_, e) =>
                {
                    if (e.Key == Windows.System.VirtualKey.Escape) { CloseBrowser(); e.Handled = true; }
                    if (e.Key == Windows.System.VirtualKey.Enter && (_query.FocusState != FocusState.Unfocused ||
                        _table.FocusState != FocusState.Unfocused)) { OpenSelected(); e.Handled = true; }
                };
            }

            private void Browse(ListKind kind, Button opener)
            {
                if (_index is null || _area is null) return;
                if (_browser.Visibility == Visibility.Visible && kind == _kind) { CloseBrowser(); return; }
                _opener = opener;
                _kind = kind;
                _selection.SetColumns(Columns(kind == ListKind.Worlds ? "Gallery.World.Cells" : "Gallery.World.Placed"));
                _selection.SetColumnVisible("count", kind != ListKind.Locations);
                _selection.SetColumnVisible("editor", kind != ListKind.Locations);
                _selection.SetColumnVisible("grid", kind != ListKind.Worlds);
                bool cells = kind is ListKind.Interiors or ListKind.Cells;
                _named.Visibility = cells ? Visibility.Visible : Visibility.Collapsed;
                _populated.Visibility = kind == ListKind.Locations ? Visibility.Collapsed : Visibility.Visible;
                _named.IsChecked = _populated.IsChecked = false;
                _populated.Content = kind == ListKind.Worlds ? "With cells" : "With objects";
                _entries = kind switch
                {
                    ListKind.Worlds => _index.Areas.Select(a => new Entry(a.Name, a.Editor, a.Id, "", a.Cells.Length, a)).ToArray(),
                    ListKind.Locations => _area.Marks.Select(m => new Entry(m.Name, "", m.Id,
                        $"{m.X >> 12}, {m.Y >> 12}", null, m)).ToArray(),
                    _ => _index.Cells.Where(c => kind == ListKind.Cells || c.Interior)
                        .Select(c => new Entry(c.Title, c.Editor, c.Id, c.GridText, c.Placed, c)).ToArray()
                };
                _query.Text = "";
                Filter();
                _browser.Visibility = Visibility.Visible;
                SetMode();
                _query.Focus(FocusState.Programmatic);
            }

            private void Filter()
            {
                string q = _query.Text.Trim();
                bool named = _named.IsChecked == true, populated = _populated.IsChecked == true;
                bool Has(string text) => text.Contains(q, StringComparison.OrdinalIgnoreCase);
                var matches = _entries.Where(e => (!named || e.Target is not WorldCell { Name.Length: 0, Editor.Length: 0 }) &&
                    (!populated || e.Count > 0) && (q.Length == 0 || Has(e.Name) || Has(e.Editor) || Has(e.Id) || Has(e.Grid))).ToArray();
                _rows.Set(matches);
                _selection.SelectedItem = matches.FirstOrDefault();
                _matches.Text = $"{matches.Length:N0} results";
            }

            private void CloseBrowser()
            {
                _browser.Visibility = Visibility.Collapsed;
                SetMode();
                _opener?.Focus(FocusState.Programmatic);
            }

            private void OpenSelected()
            {
                var item = _selection.SelectedItem;
                if (item == null || _closed) return;
                CloseBrowser();
                switch (item.Target)
                {
                    case WorldArea world: Choose(world); break;
                    case WorldCell cell:
                        var parent = _index!.Areas.FirstOrDefault(a => a.Id == cell.World);
                        if (parent != null && parent != _area) Choose(parent, cell);
                        else Inspect(cell, null, true);
                        break;
                    case WorldPoint point: Inspect(CellAt(point.X, point.Y), point, true); break;
                }
            }
        }
    }
}
