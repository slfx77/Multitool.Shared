// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>AMT's Unused Content: what a game's containers still hold but no longer list. The scan reads a prepared list.</summary>
internal sealed class WorkspaceAweUnused : IAsyncDisposable
{
    private const int Tile = 160, TilesInRow = 8;
    private static readonly string[] Filters = ["All kinds", "Shape", "Canvas", "Wave"];
    private readonly LocalizationController _localization;
    private readonly IReadOnlyList<Found> _all;
    private readonly long _bytes;
    private readonly int _containers;
    private readonly ThumbnailLoader<string> _loader;
    private readonly BrowserFilterController<WorkspaceActor> _filter = new(static row => [row.Reference]);
    private readonly ComboBox _kind = WorkspaceTool.Choice(Filters).Named("Kind");
    private readonly CheckBox _extra = PanelRow.Check("Include duplicates and silence");
    private readonly StackPanel _details = new();
    private readonly ThumbnailGallery _gallery = new();
    private readonly ContentControl _table = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Grid _picture = new();
    private readonly ModelStage _stage;
    private readonly ScanWorkspace _page;
    private readonly Button _exportAll = WorkspaceTool.Command("Export all");
    private readonly string _site;
    private WorkspaceToolTable? _rows;
    private bool _updating;

    private WorkspaceAweUnused(string site, LocalizationController localization, JsonElement[] sources, string? archive, double scale)
    {
        (_site, _localization) = (site, localization);
        // The sheet holds a picture of everything that is neither a duplicate nor silent.
        _all = [.. Read(sources)];
        var held = sources.Where(source => archive is null || source.GetProperty("path").GetString() == archive).ToArray();
        if (archive is not null) _all = [.. _all.Where(found => found.Path == archive)];
        (_bytes, _containers) = (held.Sum(source => source.GetProperty("unreferenced").GetInt64()), held.Length);
        _loader = new ThumbnailLoader<string>(DispatcherQueue.GetForCurrentThread(), (int)Math.Round(128 * scale), scale);
        _stage = new ModelStage(_picture, [[new Button { Content = "Frame" }, WorkspaceActorSource.Toggle("Wireframe", false)]]);
        _page = new ScanWorkspace(localization, new ScanWorkspaceParts { Table = _table, Gallery = _gallery, Stage = _stage, Details = _details, SearchHint = _ => "Search unused content" }, "Unused");
        _kind.Width = 130;
        _page.AddField("Source", _ => "Look in", new TextBox { Text = archive ?? "DATA1", IsReadOnly = true, MinWidth = 0 }, archive is null ? [WorkspaceTool.Command("File…"), WorkspaceTool.Command("Folder…")] : []);
        var scan = WorkspaceTool.Command("Scan", main: true);
        _extra.Margin = new Thickness(WorkspaceMetrics.Gap, 0, WorkspaceMetrics.Gap, 0);
        _page.AddField("Kind", _ => "Kind", WorkspaceTool.Line(_kind, _extra, scan));
        _page.Output.Show(localization, _ => "Output", new TextBox { Text = "TestOutput/carved", MinWidth = 0 }, WorkspaceTool.Command("Browse…"), WorkspaceTool.Command("Export selected", main: true), _exportAll);
        scan.Click += async (_, _) => await ScanAsync();
        _page.Search.TextChanged += (_, _) => Count();
        _gallery.ThumbnailRequested += (_, row) => { if (row is WorkspaceActor { CanRequestThumbnail: true } found) _loader.Request(found); };
        _gallery.ItemsView.SelectionChanged += (_, _) => { if (_gallery.ItemsView.SelectedItem is WorkspaceActor row) Show(_all.First(found => found.Id == row.Reference)); };
    }

    internal static async Task<(WorkspaceAweUnused Owner, ScanWorkspace Page)> CreateAsync(string site, LocalizationController localization, double scale, string route)
    {
        string? archive = route.StartsWith("#awe-archive", StringComparison.Ordinal) ? "omt/water.omt" : null;
        JsonElement[] sources = [.. (await WorkspaceTool.ReadAsync(site, "models", "awe-recovery", "index.json")).GetProperty("sources").EnumerateArray()];
        var owner = new WorkspaceAweUnused(site, localization, sources, archive, scale);
        string sheet = Path.GetFullPath(Path.Combine(site, "..", "native-pictures", "recovered.png"));
        if (File.Exists(sheet))
        {
            var pictures = await Task.Run(() => WorkspaceActors.Decode(sheet));
            var tiles = owner._all.Where(found => found.Picture >= 0).ToDictionary(found => found.Id, found => new Rect(found.Picture % TilesInRow * Tile, found.Picture / TilesInRow * Tile, Tile, Tile));
            owner._loader.BeginSession((id, size, token) => ImageThumbnailFitter.Fit(WorkspaceActorSource.Cut(pictures, tiles[id]), size, token));
        }
        await owner._page.InitializeAsync();
        await owner.ScanAsync();
        if (route.Contains("view=thumbnails", StringComparison.Ordinal)) owner._gallery.ViewMode = BrowserViewMode.Thumbnails;
        return (owner, owner._page);
    }

    private static List<Found> Read(JsonElement[] sources)
    {
        int tile = 0;
        List<Found> all = [];
        foreach (var source in sources)
            foreach (var row in source.GetProperty("rows").EnumerateArray()) all.Add(Found.Read(source.GetProperty("path").GetString()!, row, ref tile));
        return all;
    }

    public async ValueTask DisposeAsync()
    {
        await _loader.DisposeAsync();
        _filter.Dispose();
        if (_rows is not null) await _rows.DisposeAsync();
        await _page.DisposeAsync();
    }

    private async Task ScanAsync()
    {
        string? kind = _kind.SelectedIndex > 0 ? Filters[_kind.SelectedIndex] : null;
        Found[] found = [.. _all.Where(row => kind is null || row.Kind == kind)], shown = [.. found.Where(row => _extra.IsChecked == true || row.State == "Unique")];
        if (_rows is not null) await _rows.DisposeAsync();
        _rows = await WorkspaceToolTable.CreateAsync(_site, _localization,
            [
                new("File name", 150), new("Kind", 62), new("Offset", 96), new("Size", 64, TableColumnKind.Bytes), new("Origin", 81), new("State", 63), new("Source", 171)
            ], [.. shown.Select(row => new ToolRow(row.Id, row.Name, row.Kind, "0x" + row.Offset.ToString("X8", CultureInfo.InvariantCulture), row.Size, row.Origin, row.State, row.Path))]);
        _table.Content = _rows.View;
        _rows.Binding.SelectionChanged += (_, row) => { if (row is not null) Show(_all.First(held => held.Id == row.Id)); };
        _gallery.ItemsView.ItemsSource = _filter.VisibleItems;
        _filter.ReplaceItems(shown.Select(row => new WorkspaceActor
        {
            Reference = row.Id, DisplayName = row.Name, Kind = row.Kind, Data = default, Origin = row.Path, Words = [row.Path],
            Captions = ($"{row.State} · {WorkspaceToolTable.Size(row.Size)}", row.Path), Art = row.Picture < 0 ? null : new Rect()
        }));
        int duplicates = found.Count(row => row.State == "Duplicate"), silent = found.Count(row => row.State == "Silent");
        _page.Result = string.Create(CultureInfo.CurrentCulture, $"{shown.Length:N0} results · {_containers:N0} containers · {_bytes:N0} unreferenced bytes") +
            (_extra.IsChecked == true ? string.Empty : string.Create(CultureInfo.CurrentCulture, $" · Omitted {duplicates:N0} duplicates and {silent:N0} silent"));
        _exportAll.Content = shown.Length > 0 ? string.Create(CultureInfo.CurrentCulture, $"Export all ({shown.Length:N0})") : "Export all";
        _exportAll.IsEnabled = shown.Length > 0;
        Count();
        Show(shown.FirstOrDefault());
    }

    private void Count()
    {
        _rows!.Binding.Projection.SetSearch(_page.Search.Text);
        _filter.SetFilter(_page.Search.Text, null);
        _gallery.ShowNoMatches(_localization, _filter.VisibleItems.Count == 0);
        _page.Count = string.Create(CultureInfo.CurrentCulture, $"{_rows.Binding.Projection.Count:N0} of {_rows.Rows.Count:N0} shown");
    }

    private void Show(Found? row)
    {
        if (_updating) return;
        _updating = true;
        _rows!.Binding.SelectedItem = row is null ? null : _rows.Rows.FirstOrDefault(held => held.Id == row.Id);
        _gallery.ItemsView.SelectedItem = row is null ? null : _filter.VisibleItems.FirstOrDefault(tile => tile.Reference == row.Id);
        _updating = false;
        _details.Children.Clear();
        _picture.Children.Clear();
        _stage.ShowName(row?.Name ?? string.Empty, row?.Summary);
        if (row is null) return;
        if (WorkspaceTool.Still(_site, "recovered-stage") is { } still && row.Picture == 0)
        {
            still.Stretch = Stretch.Uniform;
            _picture.Children.Add(still);
        }
        _details.Children.Add(new PanelSection(row.Path, PanelRow.Facts(("Kind", row.Kind), ("Offset", "0x" + row.Offset.ToString("X8", CultureInfo.InvariantCulture)),
            ("Length", string.Create(CultureInfo.CurrentCulture, $"{row.Size:N0} B")), ("Origin", row.Origin), ("Duplicate", row.State == "Duplicate" ? "Yes" : "No"), ("Export", row.Format))));
        _details.Children.Add(new PanelSection("Why it is unused", PanelRow.Steps("The container's directory lists no chunk at this offset.",
            row.Origin == "Gap" ? "No chunk, the header or the directory covers these bytes." : "The directory names this block as free space. The data was left in it.")));
    }

    private sealed record Found(string Path, string Name, string Kind, long Offset, long Size, string Origin, string State, string Summary, string Format, int Picture)
    {
        internal string Id => Path + "/" + Name;

        internal static Found Read(string path, JsonElement row, ref int tile)
        {
            string kind = row.GetProperty("kind").GetString()!;
            long offset = row.GetProperty("offset").GetInt64();
            bool silent = row.TryGetProperty("silent", out var quiet) && quiet.ValueKind == JsonValueKind.True;
            string state = row.GetProperty("duplicate").GetBoolean() ? "Duplicate" : silent ? "Silent" : "Unique";
            string format = kind switch { "Canvas" => "PNG", "Wave" => "WAV", _ => "BIN" };
            string summary = kind switch
            {
                "Shape" => string.Create(CultureInfo.CurrentCulture, $"{Number("vertices"):N0} vertices · {Number("triangles"):N0} triangles"),
                "Wave" => string.Create(CultureInfo.CurrentCulture, $"{Number("rate"):N0} Hz · {Number("bits")} bit · {Number("frames"):N0} frames"),
                _ => $"{Number("width")} × {Number("height")} · {Number("depth")} bit"
            };
            return new Found(path, $"{kind.ToLowerInvariant()}_{offset:x8}.{format.ToLowerInvariant()}", kind, offset, row.GetProperty("size").GetInt64(), row.GetProperty("origin").GetString()!, state, summary, format,
                state == "Unique" ? tile++ : -1);

            int Number(string name) => row.GetProperty(name).GetInt32();
        }
    }
}
