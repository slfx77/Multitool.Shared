// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.WinUI.Layout;
using Windows.System;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ZoneFile(string Name, int Length, string? Zone);
    private sealed record ZoneLibrary(ZoneGame Game, bool Folder, string Path, string Parent, Asset[] Files);
    private ZoneGame[]? _zoneCatalogs;
    private ZoneLibrary? _zoneAssets;
    private string? _revealZoneFile;
    private (Asset File, bool Explicit)? _pendingMapFile;
    private bool _fromMap;

    private ZoneGame? ZoneCatalog(string id) =>
        (_zoneCatalogs ??= PrivateModel<ZoneGame[]>("travels-maps/zones") ?? []).FirstOrDefault(g => g.Id == id);

    private void ClearZoneAssets()
    {
        if (_zoneAssets is null) return;
        _zoneAssets = null;
        _pendingMapFile = null;
        _lastMap[PreviewApp.Bethesda] = "nv";
    }

    private void OpenZoneAssets(ZoneGame game, bool folder, string? current = null)
    {
        ++_assetRequest;
        _pendingTour = _pendingCell = null;
        _pendingMapFile = null;
        _assetSource = null;
        var path = ZonePath(game.Id, folder);
        var parent = game.Id == "psp" ? "GR.ARC" : path;
        var files = game.Files.Select(file =>
        {
            var entry = game.Zones.FirstOrDefault(z => z.Id == file.Zone);
            var size = file.Length switch
            {
                < 1024 => $"{file.Length} B",
                < 1048576 => $"{file.Length / 1024d:N1} KiB",
                _ => $"{file.Length / 1048576d:N1} MiB"
            };
            return new Asset(entry is null ? "Binary" : "Map", size, parent)
            {
                DisplayName = file.Name,
                MapFile = file,
                Reference = entry?.Scene is { } scene ? "demo/models/travels-maps/" + scene : ""
            };
        }).ToArray();
        _zoneAssets = new ZoneLibrary(game, folder, path, parent, files);
        _tourFolders[game.Id] = folder;
        _lastMap[PreviewApp.Bethesda] = game.Id;
        var initial = current ?? (game.Id == "psp" ? "rhalta_2" : "azra");
        var first = files.FirstOrDefault(f => f.MapFile?.Zone == initial &&
            (game.Id == "psp" || f.DisplayName.EndsWith(".zmp", StringComparison.OrdinalIgnoreCase)));
        _revealZoneFile = first?.DisplayName;
        _resetAssets?.Invoke();
        _revealZoneFile = null;
        if (current is not null) _pendingMapFile = null;
        if (first is not null && _tiles.ItemsView.SelectedItem == first) _tiles.ItemsView.ScrollIntoView(first);
    }

    private void RestoreZoneSource()
    {
        if (!_fromMap) return;
        _fromMap = false;
        if (_mapSource is not ("shadowkey" or "psp"))
        {
            if (_zoneAssets is not null)
            {
                ClearZoneAssets();
                _lastMap[PreviewApp.Bethesda] = _mapSource;
                _resetAssets?.Invoke();
            }
            return;
        }
        var folder = _tourFolders.GetValueOrDefault(_mapSource);
        if (_zoneAssets?.Game.Id == _mapSource && _zoneAssets.Folder == folder) return;
        if (ZoneCatalog(_mapSource) is { } game && _zonePanes.TryGetValue(_mapSource, out var pane))
        {
            OpenZoneAssets(game, folder, pane.CurrentId);
        }
    }

    private void ApplyZoneSelection()
    {
        var pending = _pendingMapFile;
        _pendingMapFile = null;
        if (pending is { } request && _zoneAssets is { } source && source.Game.Id == _mapSource &&
            source.Files.Contains(request.File) && request.File.MapFile?.Zone is { } id &&
            _zonePanes.TryGetValue(_mapSource, out var pane))
        {
            pane.FromAsset(id, request.Explicit);
        }
    }

    private bool OpenZoneCommand(Asset? file)
    {
        if (_explore.SelectedView != "assets" || _application != PreviewApp.Bethesda || _zoneAssets is not { } source ||
            file?.MapFile?.Zone is null || !source.Files.Contains(file)) return false;
        _pendingMapFile = (file, true);
        _shell.Navigation.SelectedItem = _explore.NavigationItems.Single(item => item.Tag is "maps");
        return true;
    }

    private void InstallZoneShortcut()
    {
        var shortcut = new KeyboardAccelerator
        {
            Key = VirtualKey.M, Modifiers = VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift
        };
        shortcut.Invoked += (_, e) => e.Handled = OpenZoneCommand(_tiles.ItemsView.SelectedItem as Asset);
        _assets.KeyboardAccelerators.Add(shortcut);
    }

    private void AddZoneCommand(Asset file, IList<MenuFlyoutItemBase> items)
    {
        if (file.MapFile?.Zone is null || _zoneAssets?.Files.Contains(file) != true) return;
        var item = new MenuFlyoutItem
        {
            Text = "Open in Map Viewer", Icon = new SymbolIcon(Symbol.Map), KeyboardAcceleratorTextOverride = "Ctrl+Shift+M"
        };
        item.Click += (_, _) => OpenZoneCommand(file);
        items.Add(item);
    }

    private void ShowZoneCard(AssetInspectorView panel, ZoneLibrary source, Asset file, ZoneFile member)
    {
        var body = panel.Body.Children;
        var zone = source.Game.Zones.FirstOrDefault(z => z.Id == member.Zone);
        if (zone is null)
        {
            _pendingMapFile = null;
            body.Add(Label("This file has no map. The current map selection stays in place.", "ExploreMetadataStyle"));
            body.Add(Label("File information only. Original bytes are outside this review.", "ExploreMetadataStyle"));
            return;
        }
        _pendingMapFile = (file, false);
        if (zone.Scene is not null)
        {
            var image = Picture(file.Reference, zone.Name + " · Recorded zone view");
            image.MaxHeight = 220;
            body.Add(image);
        }
        body.Add(ExplorePropertyRow.Text("Zone", zone.Name));
        body.Add(ExplorePropertyRow.Text("Placements", $"{zone.Count:N0}"));
        body.Add(ExplorePropertyRow.Text("Map view", zone.Scene is not null ? "2D and recorded 3D"
            : zone.Relief is not null ? "2D tile map" : "2D positions"));
        var open = Command("Open in Map Viewer", () => OpenZoneCommand(file));
        AutomationProperties.SetAutomationId(open, "Gallery.Assets.OpenMap");
        ToolTipService.SetToolTip(open, "Open in Map Viewer (Ctrl+Shift+M)");
        body.Add(open);
        body.Add(Label("Ctrl+Shift+M", "ExploreMetadataStyle"));
    }

    private void ShowZoneExport(AssetInspectorView panel, Asset[] selection)
    {
        var body = panel.Body.Children;
        var status = Label("", "ExploreMetadataStyle");
        body.Add(Label($"{selection.Length:N0} checked · {selection.Count(f => f.MapFile?.Zone is not null):N0} linked to maps"));
        body.Add(Label("Save names, sizes and zone links. Original files are outside this review.", "ExploreMetadataStyle"));
        body.Add(SaveSample("Save selection index", "map-assets.json", status, () =>
            JsonSerializer.SerializeToUtf8Bytes(selection.Select(f => f.MapFile), JsonSerializerOptions.Web)));
        body.Add(status);
    }
}
