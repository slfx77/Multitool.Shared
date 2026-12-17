// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Oregon Trail Viewer's Overview: every source asset, its bytes and facts, and the line that extracts originals. Nothing is written.</summary>
internal sealed class WorkspaceCatalog : IAsyncDisposable
{
    private readonly IReadOnlyList<Asset> _assets;
    private readonly WorkspaceToolTable _rows;
    private readonly HexView _bytes = HexView.CreateDocumentView();
    private readonly StackPanel _details = new();
    private readonly ComboBox _kind;
    private readonly string[] _kinds;
    private readonly ReaderPane _reader;
    private readonly ScanWorkspace _page;
    private readonly Button _clear = new() { Content = "Clear checks" }, _copy = new() { Content = "Copy ID" }, _reveal = new() { Content = "Show in catalog" };
    private readonly Button _one = WorkspaceTool.Command("Extract original…"), _many = WorkspaceTool.Command("Extract checked originals…", main: true);
    private Asset? _open;

    private WorkspaceCatalog(LocalizationController localization, IReadOnlyList<Asset> assets, WorkspaceToolTable rows)
    {
        (_assets, _rows) = (assets, rows);
        var counts = assets.GroupBy(asset => asset.Kind).OrderBy(group => group.Key, StringComparer.Ordinal).ToArray();
        _kinds = [.. counts.Select(group => group.Key)];
        _kind = WorkspaceTool.Choice([string.Create(CultureInfo.CurrentCulture, $"All kinds ({assets.Count:N0})"), .. counts.Select(group => $"{group.Key} ({group.Count()})")]).Named("Kind");
        _bytes.Initialize(localization, "Overview.Bytes");
        _reader = new ReaderPane(_bytes, _reveal, _copy);
        _page = new ScanWorkspace(localization, new ScanWorkspaceParts
        {
            Table = rows.View, ListTitle = _ => "Source assets", ListCommand = _clear, Kinds = _kind, Stage = _reader, Details = _details, SearchHint = _ => "Search catalog",
            Sizes = new WorkspaceColumnSizes(List: 440, Panel: 249, Main: 374, ListMinimum: 260, MainMinimum: 260, PanelMinimum: 220)
        }, "Overview");
        var replace = PanelRow.Check("Replace existing output");
        replace.Margin = new Thickness(WorkspaceMetrics.Gap, 0, WorkspaceMetrics.Gap, 0);
        _page.Output.Show(localization, _ => "Output", new TextBox { PlaceholderText = "Choose or enter an output folder", MinWidth = 0 }, WorkspaceTool.Command("Browse…"), replace, _one, _many);
        _page.Search.TextChanged += (_, _) => Filter();
        _kind.SelectionChanged += (_, _) => Filter();
        _rows.Checks!.Changed += (_, _) => Count();
        _rows.Binding.SelectionChanged += (_, row) => { if (row is not null) Show(_assets.First(asset => asset.Id == row.Id)); };
        _clear.Click += (_, _) => _rows.Checks.SelectNone();
        _copy.Click += (_, _) => CodeView.Copy(_open!.Id);
        _reveal.Click += (_, _) =>
        {
            (_page.Search.Text, _kind.SelectedIndex) = (string.Empty, 0);
            _rows.Binding.ShowSelected();
        };
    }

    internal static async Task<(WorkspaceCatalog Owner, ScanWorkspace Page)> CreateAsync(string site, LocalizationController localization)
    {
        Asset[] assets = [.. (await WorkspaceTool.ReadAsync(site, "otv-tools", "assets-otwin32.json")).GetProperty("rows").EnumerateArray().Select(Asset.Read)];
        var rows = await WorkspaceToolTable.CreateAsync(site, localization,
            [new("Identity") { Wrap = true, Least = 120 }, new("Kind", 116), new("Size", 64, TableColumnKind.Bytes)],
            [.. assets.Select(asset => new ToolRow(asset.Id, asset.Id.Replace("&", "\u200B&", StringComparison.Ordinal), asset.Kind, asset.Size))], checks: true, order: "Identity");
        var owner = new WorkspaceCatalog(localization, assets, rows);
        owner.Filter();
        // The sample holds the first bytes of a resource and none of a loose recording.
        var first = assets.OrderBy(asset => asset.Id, StringComparer.Ordinal).First(asset => asset.Head is not null);
        owner._rows.Binding.SelectedItem = rows.Rows.First(row => row.Id == first.Id);
        owner.Show(first);
        owner._page.Loaded += (_, _) => owner._page.DispatcherQueue.TryEnqueue(() => owner._rows.Binding.ShowSelected());
        return (owner, owner._page);
    }

    public async ValueTask DisposeAsync()
    {
        await _bytes.DisposeAsync();
        await _page.DisposeAsync();
        await _rows.DisposeAsync();
    }

    private void Filter()
    {
        string? kind = _kind.SelectedIndex > 0 ? _kinds[_kind.SelectedIndex - 1] : null;
        _rows.Binding.Projection.SetPredicate(row => kind is null || (string?)row.Cells[1] == kind);
        _rows.Binding.Projection.SetSearch(_page.Search.Text);
        Count();
    }

    private void Count()
    {
        int count = _rows.Checks!.SelectedCount;
        _page.Count = string.Create(CultureInfo.CurrentCulture, $"{_rows.Binding.Projection.Count:N0} of {_assets.Count:N0} assets · {count:N0} checked");
        (_clear.IsEnabled, _many.IsEnabled) = (count > 0, count > 0);
        _reveal.Visibility = _open is null || _rows.Binding.Projection.Rows.Any(row => row.Item.Id == _open.Id) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Show(Asset asset)
    {
        if (asset == _open) return;
        _open = asset;
        _reader.ShowName(asset.Id);
        _ = asset.Head is null ? _bytes.ClearAsync() : _bytes.SetSourceAsync(new MemoryByteSource(Convert.FromBase64String(asset.Head)));
        _details.Children.Clear();
        _details.Children.Add(new PanelSection("Asset", PanelRow.Facts(("Identity", asset.Id), ("File", asset.File), ("Kind", asset.Kind),
            ("Size", string.Create(CultureInfo.CurrentCulture, $"{asset.Size:N0} B")), ("Convertible", asset.Converts ? "Yes" : "No"), ("SHA-256", asset.Hash))));
        if (asset.Type is { } type)
            _details.Children.Add(new PanelSection("Resource", PanelRow.Facts(("Type", type), ("Name", asset.Name), ("Language", "0x" + asset.Language.ToString("x4", CultureInfo.InvariantCulture)))));
        Count();
    }

    private sealed record Asset(string Id, string File, string Name, string Kind, long Size, bool Converts, string Hash, string? Type, int Language, string? Head)
    {
        internal static Asset Read(JsonElement row) => new(Text(row, "id")!, Text(row, "file") is { Length: > 0 } file ? file : Text(row, "name")!, Text(row, "name")!, Text(row, "kind")!,
            row.GetProperty("size").GetInt64(), row.TryGetProperty("convert", out var converts) && converts.ValueKind == JsonValueKind.True, Text(row, "sha256")!, Text(row, "type"),
            row.TryGetProperty("lang", out var language) ? language.GetInt32() : 0, Text(row, "head"));

        private static string? Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;
    }
}
