// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class CartridgePane
    {
        private sealed partial class TerrainPane : IAsyncDisposable
        {
            private readonly CartridgePane _owner;
            private readonly NativeScenePreview _preview = new() { AutomationPrefix = "Maps.GBA.Terrain", Visibility = Visibility.Collapsed };
            private readonly NativeScenePresenter _presenter;
            private readonly Direct3D12Graphics _graphics = new();
            private readonly CheckBox _tint = new() { Content = "Color by material" };
            private readonly CheckBox _walls = new() { Content = "Show boundary walls" };
            private readonly ToggleButton _entities, _rails;
            private readonly TextBlock _entityLabel, _railLabel;
            private readonly TextBlock _summary = Label("", "ExploreMetadataStyle"), _description = Label("");
            private readonly TextBlock _grid = Label(""), _source = Label("", "ExploreMetadataStyle"), _location = Label("");
            private readonly StackPanel _details = new(), _imageInfo = new();
            private readonly Button _save = new() { Content = "Export terrain as GLB", IsEnabled = false };
            private CancellationTokenSource? _selection;
            private Task _presenting = Task.CompletedTask;
            private CartridgeRow? _presented;
            private AdvanceTerrainModel? _model;
            private (int Node, int Face)? _inspected;

            public bool Showing { get; private set; }
            public StackPanel Display { get; }
            public StackPanel Export { get; }
            public StackPanel Source { get; }

            public TerrainPane(CartridgePane owner, StackPanel imageControls, StackPanel imageExport)
            {
                _owner = owner;
                imageControls.Children.Add(_imageInfo);
                _entities = MapOverlayButton("Entities", "#ffb852", "Maps.GBA.Entities", false, out _entityLabel);
                _rails = MapOverlayButton("Rails", "#46e5ff", "Maps.GBA.Rails", true, out _railLabel);
                _presenter = new NativeScenePresenter(_preview, _graphics, owner._gallery._picker);
                _presenter.SetPresentationActive(false);
                _preview.View.StateChanged += Inspect;
                var modes = new SelectorBar();
                var flat = new SelectorBarItem { Text = "2D" };
                var orbit = new SelectorBarItem { Text = "3D" };
                AutomationProperties.SetAutomationId(flat, "Maps.GBA.Flat");
                AutomationProperties.SetAutomationId(orbit, "Maps.GBA.Orbit");
                modes.Items.Add(flat);
                modes.Items.Add(orbit);
                modes.SelectedItem = flat;
                AutomationProperties.SetAutomationId(modes, "Maps.GBA.Mode");
                AutomationProperties.SetName(modes, "Map view");
                owner._heading.HorizontalAlignment = HorizontalAlignment.Center;
                owner.View.Workspace.PreviewHeader = owner._heading;
                var content = new Grid { RowSpacing = 6 };
                content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                content.RowDefinitions.Add(new RowDefinition());
                content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var commands = new Grid { ColumnSpacing = 6 };
                commands.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                commands.ColumnDefinitions.Add(new ColumnDefinition());
                var camera = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Visibility = Visibility.Collapsed
                };
                camera.Children.Add(Command("Frame", () => Frame(false)));
                camera.Children.Add(Command("Top", () => Frame(true)));
                _location.HorizontalAlignment = HorizontalAlignment.Right;
                _location.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(camera, 1);
                Grid.SetColumn(_location, 1);
                commands.Children.Add(modes);
                commands.Children.Add(camera);
                commands.Children.Add(_location);
                content.Children.Add(commands);
                Grid.SetRow(owner._map, 1);
                Grid.SetRow(_preview, 1);
                Grid.SetRow(_summary, 2);
                content.Children.Add(owner._map);
                content.Children.Add(_preview);
                content.Children.Add(_summary);
                _summary.Visibility = Visibility.Collapsed;
                owner.View.Workspace.PreviewContent = content;

                Display = Column(Label("Rendering", "ExploreSectionHeadingStyle"), _tint,
                    _preview.RenderControls.DetachWireframeToggle(), _walls,
                    Label("Overlays", "ExploreSectionHeadingStyle"), _entities, _rails,
                    Label("Terrain", "ExploreSectionHeadingStyle"), new ExplorePropertyRow("Grid", _grid), _details);
                Export = Column(RenderPanel(), Label("Current terrain", "ExploreSectionHeadingStyle"), _description, _save,
                    _preview.RenderControls.DetachCaptureCommand(),
                    Label("GLB includes the original artwork, visible overlays and boundary setting. Save the current view as PNG to keep material colors or wireframe.",
                        "ExploreMetadataStyle"));
                Source = Column(Label("Source", "ExploreSectionHeadingStyle"), ExplorePropertyRow.Text("Platform", "Game Boy Advance"),
                    ExplorePropertyRow.Text("Game", "THPS2"), _source);
                Display.Visibility = Export.Visibility = Visibility.Collapsed;
                modes.SelectionChanged += (_, _) =>
                {
                    Showing = modes.SelectedItem == orbit;
                    _selection?.Cancel();
                    _location.Visibility = imageControls.Visibility = imageExport.Visibility = owner._map.Visibility =
                        Showing ? Visibility.Collapsed : Visibility.Visible;
                    _summary.Visibility = camera.Visibility = Display.Visibility = Export.Visibility = _preview.Visibility =
                        Showing ? Visibility.Visible : Visibility.Collapsed;
                    ResetRender();
                    owner.SetActive(owner._active);
                    owner.Refresh();
                };
                _tint.Click += (_, _) => owner.Refresh();
                _walls.Click += (_, _) => owner.Refresh();
                _entities.Click += (_, _) => owner.Refresh();
                _rails.Click += (_, _) => owner.Refresh();
                _save.Click += (_, _) =>
                {
                    if (_model is { } model && _presented is { } row && owner._writing.IsCompleted)
                    {
                        var name = row.Level.States[0].Stem + "-terrain.glb";
                        owner._writing = owner.SaveAsync(name, "glTF binary", ".glb",
                            token => model.BuildGlb(row.DisplayName, false, token));
                    }
                };
            }

            public void ClearImage() => _imageInfo.Children.Clear();

            public void ShowImage(CartridgePlane image, string label)
            {
                ClearImage();
                _imageInfo.Children.Add(Label("Image", "ExploreSectionHeadingStyle"));
                _imageInfo.Children.Add(ExplorePropertyRow.Text("Size", $"{image.Width} × {image.Height}"));
                _imageInfo.Children.Add(ExplorePropertyRow.Text("Content", label));
                _imageInfo.Children.Add(ExplorePropertyRow.Text("Grid", _grid.Text));
            }

            public void SetLevel(CartridgeLevel level)
            {
                _source.Text = _owner.Game?.File ?? "";
                _location.Text = level.States[0].Name;
                _grid.Text = $"{level.Columns} × {level.Rows}";
                _entityLabel.Text = $"Entities ({level.Entities.Length})";
                _railLabel.Text = $"Rails ({level.RailCells} cells)";
                AutomationProperties.SetName(_entities, _entityLabel.Text);
                AutomationProperties.SetName(_rails, _railLabel.Text);
                _entities.IsEnabled = level.Entities.Length > 0;
                _rails.IsEnabled = level.Rails.Length > 0;
            }

            public void SetActive(bool active) => _presenter.SetPresentationActive(active && Showing);
            public void SetExportEnabled(bool enabled)
            {
                _save.IsEnabled = enabled && Showing && _model is not null;
                UpdateRender(enabled);
            }

            private void Frame(bool top)
            {
                if (_model is { } model && _preview.View.ActualWidth > 0 && _preview.View.ActualHeight > 0)
                {
                    var aspect = (float)(_preview.View.ActualWidth / _preview.View.ActualHeight);
                    _presenter.TryApplyCamera(model.Frame(aspect, top));
                }
            }

            private void Inspect(object? sender, EventArgs args)
            {
                if (!Showing || _model is not { } model)
                {
                    return;
                }
                var hit = _preview.View.Inspection;
                if (hit.SelectedNodeIndex is int node && hit.CurrentResult?.TriangleIndex is int face)
                {
                    if (_inspected != (node, face))
                    {
                        _inspected = (node, face);
                        ShowPick(model.Inspect(node, face));
                    }
                }
                else if (_inspected is not null)
                {
                    _inspected = null;
                    ShowPick(null);
                }
            }

            private void ShowPick(AdvanceTerrainModel.Pick? pick)
            {
                var rows = _details.Children;
                rows.Clear();
                if (pick is null)
                {
                    rows.Add(Label("Click the surface to inspect a cell.", "ExploreMetadataStyle"));
                    return;
                }
                if (pick.Label.Length > 0)
                {
                    rows.Add(Label(pick.Label));
                }
                if (pick.Coordinates is not null && pick.Material is int material && pick.Heights is not null)
                {
                    rows.Add(ExplorePropertyRow.Text("Cell", pick.Coordinates));
                    rows.Add(ExplorePropertyRow.Text("Material", $"{material}"));
                    rows.Add(ExplorePropertyRow.Text("Height", pick.Heights));
                    rows.Add(Label(pick.Boundary ? "Boundary wall" : "Heights in world units", "ExploreMetadataStyle"));
                }
            }

            public void Show(CartridgeRow row, int request)
            {
                var previousSelection = _selection;
                previousSelection?.Cancel();
                _selection = CancellationTokenSource.CreateLinkedTokenSource(_owner._lifetime.Token);
                ResetRender();
                _model = null;
                _inspected = null;
                _save.IsEnabled = false;
                _details.Children.Clear();
                _summary.Text = _description.Text = "Preparing " + row.DisplayName + "…";
                _presenting = PresentAsync(_presenting, previousSelection, row, request, _selection.Token);
            }

            private async Task PresentAsync(Task previous, CancellationTokenSource? retired, CartridgeRow row,
                int request, CancellationToken token)
            {
                try
                {
                    using (retired)
                    {
                        await previous;
                    }
                    token.ThrowIfCancellationRequested();
                    var name = row.DisplayName;
                    var level = row.Level;
                    var image = level.States[0].Art;
                    bool tint = _tint.IsChecked == true, walls = _walls.IsChecked == true;
                    bool entities = _entities.IsEnabled && _entities.IsChecked == true;
                    bool rails = _rails.IsEnabled && _rails.IsChecked == true;
                    AdvanceTerrainModel? prepared = null;
                    var ok = await _presenter.TryShowAsync(cancel => Task.Run<NativeScenePresentation?>(() =>
                    {
                        var png = _owner.Read(image);
                        using var stream = new MemoryStream(png, false);
                        var decoded = ImageThumbnailDecoder.Decode(stream, 16 * 1024 * 1024, 16384, cancel);
                        if (decoded.Width != image.Width || decoded.Height != image.Height)
                        {
                            throw new InvalidDataException("The artwork dimensions do not match the selected level.");
                        }
                        var model = new AdvanceTerrainModel(level, decoded, png, walls, entities, rails, cancel);
                        prepared = model;
                        var bytes = model.BuildGlb(name, tint, cancel);
                        var doc = SceneGlbImporter.Read(bytes, name + ".glb", cancellationToken: cancel);
                        return new NativeScenePresentation(doc, model.Bounds, doc, (_, aspect) => model.Frame(aspect, false),
                            doc.DefaultSceneIndex);
                    }, cancel), snapshot: null, preserveCamera: _presented == row, cancellationToken: token);
                    if (token.IsCancellationRequested || request != _owner._request)
                    {
                        return;
                    }
                    _presented = row;
                    _model = prepared;
                    _description.Text = name + " · " + (walls ? "With boundary walls" : "No boundary walls");
                    SetExportEnabled(_owner._writing.IsCompleted);
                    if (ok && prepared is not null)
                    {
                        _summary.Text = $"{prepared.Triangles:N0} triangles · {level.States[0].Name}";
                        ShowPick(null);
                    }
                    else
                    {
                        _summary.Text = "3D preview unavailable. Switch to 2D to view the artwork.";
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    if (request == _owner._request && !token.IsCancellationRequested)
                    {
                        _summary.Text = _description.Text = ex.Message;
                    }
                }
            }

            public async ValueTask DisposeAsync()
            {
                _preview.View.StateChanged -= Inspect;
                await _presenting;
                await _presenter.DisposeAsync();
                _selection?.Dispose();
                _graphics.Dispose();
            }
        }
    }
}
