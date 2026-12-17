// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Maps;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record CartridgePlane(int Width, int Height, int Start, int Length, string Sha256);
    private sealed record CartridgeState(string Name, string Stem, CartridgePlane Art, CartridgePlane Collision, CartridgePlane? Overlay = null)
    {
        public CartridgePlane Plane(int layer) => layer switch
        {
            0 => Art,
            1 => Collision,
            2 when Overlay is not null => Overlay,
            _ => throw new InvalidDataException("The requested cartridge layer is unavailable.")
        };

        public string FileName(int layer) => Stem + (layer switch
        {
            1 => Overlay is null ? "_collision-diagnostic" : "_heightfield",
            2 => "_overlay",
            _ => ""
        }) + ".png";
    }
    private sealed record CartridgeLevel(string Name, string Kind, CartridgeState[] States) : AdvanceTerrainSource;
    private sealed record CartridgeGame(string File, string Title, CartridgeLevel[] Levels);
    private sealed record CartridgeIndex(CartridgeGame[] Games);
    private CartridgePane? _cartridge, _advance;

    private readonly HashSet<string> _levelFolders = [];

    private static string LevelFolder(string code) => code switch
    {
        "t2" => "THPS2/Levels",
        "thaw" => "THAW / DATAP",
        "gba2" => "THPS2 / Game Boy Advance",
        _ => $"THPS{code[^1]} / Game Boy Color"
    };

    private bool HasWorldzone() => HasArtwork && new[] { "day", "night" }
        .All(key => File.Exists(Path.Combine(_artwork!, WorldzonePane.Folder, key + ".png")));

    private bool LevelMapPicker(FrameworkElement anchor, bool folder, Func<Task> browse)
    {
        if (_pathBeforeMap is null || _application != PreviewApp.Neversoft || _mapPicker is not { } picker)
        {
            return false;
        }
        var menu = new MenuFlyout();
        void Add(string code, string name)
        {
            var item = new MenuFlyoutItem { Text = folder ? LevelFolder(code) : name };
            AutomationProperties.SetAutomationId(item, "Levels.Open." + code);
            item.Click += (_, _) =>
            {
                if (folder)
                {
                    _levelFolders.Add(code);
                }
                else
                {
                    _levelFolders.Remove(code);
                }
                picker.SelectedIndex = Array.IndexOf(MapCodes, code);
                ShowMapSource(true);
            };
            menu.Items.Add(item);
        }

        Add("t2", "SKHAN.PSX");
        if (HasWorldzone()) Add("thaw", "DATAP.WAD · Santa Monica");
        if (HasArtwork && PrivateModel<CartridgeIndex>("neversoft-gbc/index") is { Games.Length: 3 } color)
        {
            for (var i = 0; i < color.Games.Length; i++)
            {
                Add($"gbc{i + 1}", color.Games[i].File);
            }
        }
        if (HasArtwork && PrivateModel<CartridgeIndex>("neversoft-gba/index") is { Games.Length: 1 } advance)
        {
            Add("gba2", advance.Games[0].File);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        var other = new MenuFlyoutItem { Text = folder ? "Browse for folder…" : "Browse for file…" };
        other.Click += async (_, _) => await browse();
        menu.Items.Add(other);
        menu.ShowAt(anchor);
        return true;
    }

    private sealed class CartridgeRow : ThumbnailItem<CartridgePlane>
    {
        public required CartridgeLevel Level { get; init; }
        public override string Caption => $"{Reference.Width} × {Reference.Height}";
        public override string AutomationKey => DisplayName;
        public override string Badge => Level.States[0].Overlay is null ? "GBC" : "GBA";
    }

    private sealed partial class CartridgePane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly string _file;
        private readonly MapPreviewControl _map = new();
        private readonly ThumbnailLoader<CartridgePlane> _images;
        private readonly ComboBox _layer;
        private readonly Button _batch = new() { Content = "Export checked as ZIP", IsEnabled = false };
        private readonly ComboBox _state = Options("Maps.GBC.State", "Map state", []);
        private readonly TextBlock _status = Label(""), _dimensions = Label(""), _heading = Label("", "ExploreSectionHeadingStyle");
        private readonly TextBlock _count = Label(""), _stateTitle = Label("Map state"), _result = Label("");
        private readonly TextBlock _scope = Label("", "ExploreMetadataStyle");
        private readonly StackPanel _plan = new() { Spacing = 8 };
        private readonly StackPanel _imageInfo = new() { Spacing = 4 };
        private readonly Button _save = new() { Content = "Export render as PNG" };
        private readonly CancellationTokenSource _lifetime = new();
        private readonly Dictionary<int, (MapPoint Center, double Scale)> _cameras = [];
        private readonly HashSet<CartridgeRow> _checked = [];
        private readonly Dictionary<CartridgeRow, (int Layer, int State)> _choices = [];
        private readonly Task _initialized;
        private readonly HashSet<Task> _pending = [];
        private Task _writing = Task.CompletedTask;
        private CartridgeRow[] _rows = [], _shown = [];
        private CartridgeRow? _selected;
        private CartridgePlane? _displayed;
        private int _request, _displayedLayer;
        private bool _changing, _active;
        private readonly TerrainPane? _terrain;
        public CartridgeGame? Game { get; private set; }
        public GalleryBrowserView View { get; } = new();

        public CartridgePane(ExploreGallery gallery, string file, bool advance = false)
        {
            _gallery = gallery;
            _file = file;
            var prefix = advance ? "Maps.GBA" : "Maps.GBC";
            AutomationProperties.SetAutomationId(_status, prefix + ".ImageStatus");
            AutomationProperties.SetAutomationId(_scope, prefix + ".CheckedScope");
            AutomationProperties.SetAutomationId(_batch, prefix + ".SaveChecked");
            _layer = advance
                ? Options("Maps.GBA.Layer", "Image layer", ["Artwork", "Collision heightfield", "Collision over artwork"])
                : Options("Maps.GBC.Layer", "Image layer", ["Artwork", "Collision diagnostic"]);
            _images = new ThumbnailLoader<CartridgePlane>(View.DispatcherQueue, 192, 1);
            View.Gallery.ThumbnailRequested += (_, item) =>
            {
                if (item is CartridgeRow row)
                {
                    _images.Request(row);
                }
            };
            View.Toolbar.SelectionCommandsVisible = true;
            View.Toolbar.SelectAllRequested += (_, _) => Check(_shown, true);
            View.Toolbar.SelectNoneRequested += (_, _) => Check(_rows, false);
            View.Toolbar.SearchChanged += (_, _) =>
            {
                if (!_changing)
                {
                    Filter();
                }
            };
            View.Gallery.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_changing && View.Gallery.ItemsView.SelectedItem is CartridgeRow row)
                {
                    Select(row);
                }
            };
            View.BrowserFooter = _count;
            var panels = new SelectorBar();
            var display = new SelectorBarItem { Text = "Display" };
            var export = new SelectorBarItem { Text = "Export" };
            panels.Items.Add(display);
            panels.Items.Add(export);
            panels.SelectedItem = display;
            var imageControls = advance
                ? Column(Label("Image layer"), _layer, _stateTitle, _state, _status)
                : Column(Label("Image layer"), _layer, _stateTitle, _state, Command("Fit map", () => _map.ResetView()), _status);
            var imageExport = Column(Label("Current image", "ExploreSectionHeadingStyle"), _dimensions, _save);
            if (advance)
            {
                _terrain = new TerrainPane(this, imageControls, imageExport);
                _batch.Content = "Export checked images as ZIP";
            }
            else
            {
                View.Workspace.PreviewHeader = _heading;
                View.Workspace.PreviewContent = _map;
            }
            var options = _terrain is null ? Column(imageControls, _imageInfo) : Column(imageControls, _terrain.Display, _terrain.Source);
            AutomationProperties.SetAutomationId(display, prefix + ".Display");
            AutomationProperties.SetAutomationId(export, prefix + ".Export");
            var checkedImages = Column(Label(advance ? "Checked levels · 2D images" : "Checked levels",
                "ExploreSectionHeadingStyle"), _scope, _plan, _batch, _result);
            var save = _terrain is null ? Column(imageExport, checkedImages)
                : Column(imageExport, _terrain.ConversionPanel(), _terrain.Export, checkedImages);
            _batch.Click += (_, _) =>
            {
                if (_writing.IsCompleted && _checked.Count > 0)
                {
                    _writing = SaveCheckedAsync();
                }
            };
            var body = new ScrollViewer { Content = options };
            panels.SelectionChanged += (_, _) => body.Content = panels.SelectedItem == export ? save : options;
            View.Workspace.InspectorHeader = panels;
            View.Workspace.InspectorContent = body;
            _save.Click += (_, _) =>
            {
                if (_writing.IsCompleted && _displayed is { } image)
                {
                    var name = _selected!.Level.States[_state.SelectedIndex].FileName(_displayedLayer);
                    _writing = SaveAsync(name, "PNG image", ".png", _ => Read(image));
                }
            };
            _layer.SelectionChanged += (_, _) => Refresh();
            _state.SelectionChanged += (_, _) => Refresh();
            _initialized = View.InitializeAsync(gallery._localization, "Gallery.Levels", "SceneInspection.Details", advance ? "Maps.GBA" : "Maps.GBC");
        }

        public void SetActive(bool visible)
        {
            _active = visible;
            _map.SetPresentationActive(visible && _terrain?.Showing != true);
            _terrain?.SetActive(visible);
        }

        public void Open(CartridgeGame game)
        {
            SetActive(true);
            if (ReferenceEquals(Game, game))
            {
                return;
            }
            Game = game;
            _checked.Clear();
            _choices.Clear();
            _selected = null;
            _changing = true;
            View.Toolbar.Query = "";
            _changing = false;
            _images.BeginSession((image, size, token) => ImageThumbnailFitter.Fit(Decode(image, token), size, token));
            _rows = game.Levels.Select(level =>
            {
                var row = new CartridgeRow { DisplayName = level.Name, Level = level, Reference = level.States[0].Art };
                row.BindExportCheck(() => _checked.Contains(row), value => Check([row], value));
                return row;
            }).ToArray();
            Filter();
            Select(_shown.FirstOrDefault() ?? _rows[0]);
        }

        private void Check(CartridgeRow[] rows, bool value)
        {
            foreach (var row in rows)
            {
                if (value)
                {
                    _checked.Add(row);
                }
                else
                {
                    _checked.Remove(row);
                }
                row.RefreshExportCheck();
            }
            _batch.IsEnabled = _checked.Count > 0 && _writing.IsCompleted;
            _terrain?.UpdateRender(_writing.IsCompleted);
            _count.Text = $"{_shown.Length} visible · {_checked.Count} checked";
            ShowCheckedImages();
        }

        private IEnumerable<(CartridgeRow Row, string Label, string Name, CartridgePlane Image)> CheckedImages()
        {
            foreach (var row in _rows.Where(_checked.Contains))
            {
                var (layer, index) = _choices.GetValueOrDefault(row);
                var state = row.Level.States[index];
                var label = layer switch { 0 => "Artwork", 2 => "Collision over artwork", _ => row.Level.Kind };
                yield return (row, $"{state.Name} · {label}", state.FileName(layer), state.Plane(layer));
            }
        }

        private void ShowCheckedImages()
        {
            _plan.Children.Clear();
            var hidden = _checked.Count - _shown.Count(_checked.Contains);
            _scope.Text = _checked.Count == 0 ? "Check levels to export their last viewed images."
                : $"{_checked.Count} of {_rows.Length} checked" + (hidden > 0 ? $" · {hidden} hidden by search" : "");
            foreach (var entry in CheckedImages())
            {
                var title = ExplorePropertyRow.Text(entry.Row.DisplayName, $"{entry.Image.Width} × {entry.Image.Height}");
                ToolTipService.SetToolTip(title, entry.Name);
                _plan.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children = { title, Label(entry.Label, "ExploreMetadataStyle") }
                });
            }
        }

        private void Filter()
        {
            _shown = _rows.Where(r => r.DisplayName.Contains(View.Toolbar.Query.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            _changing = true;
            View.Gallery.ItemsView.ItemsSource = _shown;
            View.Gallery.ItemsView.SelectedItem = _shown.FirstOrDefault(r => r == _selected) ?? _shown.FirstOrDefault();
            _changing = false;
            if (View.Gallery.ItemsView.SelectedItem is CartridgeRow row && row != _selected)
            {
                Select(row);
            }
            Check([], false);
        }

        private void Select(CartridgeRow row)
        {
            if (row == _selected)
            {
                return;
            }
            _selected = row;
            _terrain?.SetLevel(row.Level);
            _changing = true;
            var previous = _choices.GetValueOrDefault(row);
            _layer.SelectedIndex = previous.Layer;
            _state.ItemsSource = row.Level.States.Select(s => s.Name).ToArray();
            _state.SelectedIndex = previous.State;
            _state.Visibility = _stateTitle.Visibility = row.Level.States.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            _changing = false;
            _cameras.Clear();
            _displayed = null;
            _map.Clear();
            Refresh();
        }

        private void Refresh()
        {
            if (_changing || _selected is null || _state.SelectedIndex < 0 || _lifetime.IsCancellationRequested)
            {
                return;
            }
            int layer = _layer.SelectedIndex;
            if (_map.ViewState is { } camera && _displayed is not null)
            {
                _cameras[_displayedLayer] = (camera.Center, camera.Scale);
            }
            var row = _selected;
            _choices[row] = (layer, _state.SelectedIndex);
            ShowCheckedImages();
            _imageInfo.Children.Clear();
            var state = row.Level.States[_state.SelectedIndex];
            var image = state.Plane(layer);
            _displayed = null;
            _save.IsEnabled = false;
            _result.Text = "";
            _status.Visibility = Visibility.Visible;
            _status.Text = "Loading…";
            _dimensions.Text = "";
            _terrain?.ClearImage();
            _terrain?.UpdateRender(_writing.IsCompleted);
            if (_terrain is { Showing: true })
            {
                _heading.Text = row.DisplayName;
                _terrain.Show(row, ++_request);
                return;
            }
            _heading.Text = _terrain is null ? row.DisplayName + " · 2D" : row.DisplayName;
            _pending.RemoveWhere(task => task.IsCompletedSuccessfully);
            _pending.Add(PresentAsync(++_request, row, layer, state, image));
        }

        private async Task PresentAsync(int request, CartridgeRow row, int layer, CartridgeState state, CartridgePlane image)
        {
            var token = _lifetime.Token;
            try
            {
                var pixels = await Task.Run(() => Decode(image, token), token);
                if (token.IsCancellationRequested || request != _request)
                {
                    return;
                }
                var bounds = new MapRectangle(0, 0, image.Width, image.Height);
                var domain = new InspectionDomain(this, request, row, state, image, 0);
                var label = layer switch { 0 => "Artwork", 2 => "Collision over artwork", _ => row.Level.Kind };
                var raster = new Slfx77.Multitool.Core.Maps.MapLayer("level", label, [new MapRaster(pixels, bounds)], []);
                _map.SetDocument(new MapDocument(domain, new MapCoordinateSpace(image.Sha256, null, "pixels"), bounds, [raster]));
                if (_cameras.TryGetValue(layer, out var camera))
                {
                    _map.TrySetView(camera.Center, camera.Scale);
                }
                else
                {
                    _map.ResetView();
                }
                _status.Text = $"{label} · {image.Width} × {image.Height}";
                _dimensions.Text = $"{row.DisplayName} · {state.Name}\n{_status.Text}";
                if (_terrain is not null)
                {
                    _terrain.ShowImage(image, label);
                    _status.Visibility = Visibility.Collapsed;
                }
                else
                {
                    var imageTitle = Label("Image", "ExploreSectionHeadingStyle");
                    AutomationProperties.SetAutomationId(imageTitle, "Maps.GBC.Image");
                    AutomationProperties.SetName(imageTitle, $"{row.DisplayName} · {state.Name} · {label}");
                    _imageInfo.Children.Add(imageTitle);
                    _imageInfo.Children.Add(ExplorePropertyRow.Text("Size", $"{image.Width} × {image.Height}"));
                    _imageInfo.Children.Add(ExplorePropertyRow.Text("Content", label));
                    _imageInfo.Children.Add(ExplorePropertyRow.Text("States", row.Level.States.Length.ToString(System.Globalization.CultureInfo.CurrentCulture)));
                    if (layer != 0)
                    {
                        _imageInfo.Children.Add(Label(label switch
                        {
                            "Height profile" => "Each column marks one height sample.",
                            "Collision masks" => "These tiles show the stored shape and plane data.",
                            _ => "Each color represents one terrain value. The grid has its own coordinates."
                        }, "ExploreMetadataStyle"));
                    }
                    _imageInfo.Children.Add(Label("Source", "ExploreSectionHeadingStyle"));
                    _imageInfo.Children.Add(ExplorePropertyRow.Text("Platform", "Game Boy Color"));
                    _imageInfo.Children.Add(Label(Game?.File ?? "", "ExploreMetadataStyle"));
                    _status.Visibility = Visibility.Collapsed;
                }
                _displayed = image;
                _displayedLayer = layer;
                _save.IsEnabled = _writing.IsCompleted;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (request == _request && !token.IsCancellationRequested)
                {
                    _map.Clear();
                    _status.Text = ex.Message;
                }
            }
        }

        private byte[] Read(CartridgePlane image)
        {
            using var stream = File.OpenRead(_file);
            stream.Position = image.Start;
            var bytes = new byte[image.Length];
            stream.ReadExactly(bytes);
            if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != image.Sha256)
            {
                throw new InvalidDataException("This map does not match its source.");
            }
            return bytes;
        }

        private DecodedImage Decode(CartridgePlane image, CancellationToken token)
        {
            using var stream = new MemoryStream(Read(image), false);
            return ImageThumbnailDecoder.Decode(stream, 16 * 1024 * 1024, 16384, token);
        }

        private async Task SaveCheckedAsync()
        {
            var token = _lifetime.Token;
            var request = _request;
            DisableExportButtons();
            try
            {
                // Capture each row's own last layer and state before opening the picker.
                var plan = CheckedImages().Select(entry => (entry.Name, entry.Image)).ToArray();
                var path = await _gallery._picker.PickSaveFileAsync("Cartridge maps.zip", "ZIP archive", [".zip"], token);
                if (path is null)
                {
                    return;
                }
                await StagedStreamExport.WriteGeneratedAsync(path, (output, cancel) => Task.Run(() =>
                {
                    using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
                    foreach (var entry in plan)
                    {
                        cancel.ThrowIfCancellationRequested();
                        var bytes = Read(entry.Image);
                        using var stream = zip.CreateEntry(entry.Name, CompressionLevel.NoCompression).Open();
                        stream.Write(bytes);
                    }
                }, cancel), overwrite: true, cancellationToken: token);
                if (_request == request)
                {
                    _result.Text = $"Saved {plan.Length} maps to {Path.GetFileName(path)}";
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (_request == request)
                {
                    _result.Text = ex.Message;
                }
            }
            finally { RestoreExportButtons(); }
        }

        private void RestoreExportButtons()
        {
            _terrain?.SetExportEnabled(true);
            _save.IsEnabled = _displayed is not null;
            _batch.IsEnabled = _checked.Count > 0;
        }

        private void DisableExportButtons()
        {
            _terrain?.SetExportEnabled(false);
            _save.IsEnabled = _batch.IsEnabled = false;
        }

        private async Task SaveAsync(string name, string description, string extension, Func<CancellationToken, byte[]> generate)
        {
            DisableExportButtons();
            var token = _lifetime.Token;
            int request = _request;
            try
            {
                var path = await _gallery._picker.PickSaveFileAsync(name, description, [extension], token);
                if (path is null)
                {
                    return;
                }
                var bytes = await Task.Run(() => generate(token), token);
                await StagedStreamExport.WriteGeneratedAsync(path, (output, cancel) =>
                    output.WriteAsync(bytes, cancel).AsTask(), overwrite: true, cancellationToken: token);
                if (_request == request)
                {
                    _result.Text = "Saved " + Path.GetFileName(path);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (_request == request)
                {
                    _result.Text = ex.Message;
                }
            }
            finally { RestoreExportButtons(); }
        }

        public async ValueTask DisposeAsync()
        {
            await _lifetime.CancelAsync();
            await Task.WhenAll(_pending.Append(_initialized).Append(_writing));
            if (_terrain is not null)
            {
                await _terrain.DisposeAsync();
            }
            await _images.DisposeAsync();
            _map.Dispose();
            await View.DisposeAsync();
            _lifetime.Dispose();
        }
    }
}
