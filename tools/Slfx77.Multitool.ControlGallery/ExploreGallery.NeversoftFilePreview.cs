// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private void OpenFilesModel(string id)
    {
        if (_nmtMesh is null) MeshConverterSample();
        _nmtMesh?.OpenModel(id);
        _shell.Navigation.SelectedItem = _destinations.Single(link => link.Value == _samples["nmt-mesh"]).Key;
    }

    private sealed partial class NeversoftFilesPane
    {
        private readonly NativeScenePreview _scene = new() { AutomationPrefix = "Nmt.Files.Preview" };
        private readonly Direct3D12Graphics _graphics = new();
        private readonly StackPanel _commands = Column();
        private readonly ScrollViewer _other = Scroll(Column());
        private readonly PanelRailPage _render = new() { CaptionKey = "Gallery.Render", Glyph = "\uE722", AutomationId = "Nmt.Files.Render" };
        private readonly PanelRailPage _contents = new() { CaptionKey = "Gallery.Assets.Contents", Glyph = "\uE943", AutomationId = "Nmt.Files.Contents" };
        private NativeScenePresenter _presenter = null!;
        private SurfacePlayback _surfaces = null!;
        private NmtCatalog? _models;
        private bool _active = true;
        private CancellationTokenSource? _selection;
        private Task _showing = Task.CompletedTask;

        private void InitializePreview(ExploreGallery gallery)
        {
            _models = gallery.PrivateModel<NmtCatalog>("neversoft-mesh/catalog");
            _presenter = new NativeScenePresenter(_scene, _graphics, gallery._picker);
            _surfaces = new SurfacePlayback(_scene.View, "Nmt.Files");
            _picture.SetLocalization(gallery._localization);
            var pane = new SceneRenderPane
            {
                AutomationPrefix = "Nmt.Files.Render",
                Capture = _scene.RenderControls.DetachCaptureCommand(),
                Camera = _scene.DetachCameraControls(),
                Output = FourViewsPanel()
            };
            _scene.MoveCommandsOntoPicture();
            _render.Content = Scroll(Column(pane, _surfaces.Panel));
            var body = new Grid();
            body.Children.Add(_scene);
            body.Children.Add(_picture);
            body.Children.Add(_other);
            ShowBody(null);
            var footer = Scroll(_commands);
            footer.MaxHeight = 192;
            _layout.PreviewContent = JobLayout(Column(_title, _info), body, footer);
            _bytes.Initialize(gallery._localization, "Nmt.Files.Bytes", alignCommands: true);
            _contents.Content = _bytes;
            _layout.RailPages.Add(_contents);
            _layout.RailPages.Add(new PanelRailPage { CaptionKey = "Gallery.Export", Glyph = "\uE74E",
                AutomationId = "Nmt.Files.Export", Content = ExtractionPanel() });
            _layout.Initialize(gallery._localization, null, "Gallery.Neversoft.Files");
            _layout.RailPageChanged += (_, _) => UpdatePresentation();
        }

        public void SetActive(bool active)
        {
            _active = active;
            UpdatePresentation();
        }

        private bool ShowingPreview => !_closed && _active && !_layout.IsPreviewCollapsed && _layout.OpenRailPage == _layout.PreviewPage;

        private void UpdatePresentation()
        {
            if (_closed) return;
            bool render = _layout.OpenRailPage == _render;
            _layout.ShowPreviewWithPage(render);
            bool visible = _active && !_layout.IsPreviewCollapsed;
            bool model = visible && (ShowingPreview || render) && _scene.Visibility == Visibility.Visible;
            _presenter.SetPresentationActive(model);
            _surfaces.SetActive(model);
            _bytes.SetPresentationActive(visible && _layout.OpenRailPage == _contents);
            if (!ShowingPreview) _player?.Pause();
        }

        private void ShowBody(FrameworkElement? body)
        {
            _picture.Visibility = body == _picture ? Visibility.Visible : Visibility.Collapsed;
            _scene.Visibility = body == _scene ? Visibility.Visible : Visibility.Collapsed;
            _other.Visibility = body == _other ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Preview(CdTile? tile)
        {
            if (_closed || tile != null && _focus == tile) return;
            _selection?.Cancel();
            _focus = tile;
            StopSound();
            _surfaces.Bind(null);
            _renderSource = null;
            _title.Text = tile?.DisplayName ?? "No files";
            _info.Text = tile?.Caption ?? "";
            _picture.Clear();
            _commands.Children.Clear();
            _other.Content = null;
            ShowBody(null);
            if (tile?.Reference.Model == null) RemoveRender();
            _selection = new CancellationTokenSource();
            _showing = ShowFileAsync(_showing, tile, _root, _selection);
        }

        private void RemoveRender()
        {
            if (_layout.OpenRailPage == _render) _layout.ShowRailPage(_layout.PreviewPage);
            _layout.RailPages.Remove(_render);
        }

        private async Task ShowFileAsync(Task before, CdTile? tile, string root, CancellationTokenSource owner)
        {
            var token = owner.Token;
            try
            {
                await before;
                token.ThrowIfCancellationRequested();
                await _presenter.ClearAsync();
                token.ThrowIfCancellationRequested();
                AssetContentReader? reader = null;
                if (tile != null)
                {
                    // Embedded PNG views keep the PSX bytes and offsets under Contents.
                    var original = tile.Original.Reference;
                    var stream = new MemoryStream(_data, original.Offset, original.Size, false);
                    reader = new AssetContentReader(_ => ValueTask.FromResult<Stream>(stream), stream,
                        new AssetReference("neversoft-review", root, original.Path), original.Size, CancellationToken.None);
                }
                await _bytes.SetReaderAsync(reader);
                token.ThrowIfCancellationRequested();
                if (tile is null) return;
                var row = tile.Reference;
                AddActions(tile);
                if (row.Model is { } model)
                {
                    ShowBody(_scene);
                    UpdatePresentation();
                    try
                    {
                        if (await ShowModelAsync(row, model, token)) return;
                    }
                    catch (Exception) when (!token.IsCancellationRequested) { /* Use the saved render below. */ }
                    token.ThrowIfCancellationRequested();
                    RemoveRender();
                    _info.Text += " · 3D unavailable · Saved render";
                    _picture.SetSource(Decode(row, token));
                    ShowBody(_picture);
                }
                else if (tile.CanRequestThumbnail) ShowImage(row);
                else
                {
                    ShowBody(_other);
                    if (row.Sounds is { Length: > 0 }) ShowBank(row);
                    else if (row.Kind == "Archive")
                    {
                        var members = _all.Where(t => t.Reference.Parent == row.Path).ToArray();
                        var list = Column(Label($"{members.Length} members", "ExploreMetadataStyle"));
                        foreach (var item in members)
                            list.Children.Add(Command(item.DisplayName, () => Enter(row.Path, item)));
                        _other.Content = list;
                    }
                    else
                    {
                        var bytes = _data.AsSpan(row.Offset, Math.Min(row.Size, 96)).ToArray();
                        _other.Content = Column(Label(string.Join("\n", bytes.Chunk(8).Select(block => BitConverter.ToString(block).Replace('-', ' ')))),
                            Command("View contents", () => _layout.ShowRailPage(_contents)));
                    }
                }
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!owner.IsCancellationRequested) _info.Text = e.Message; }
            finally
            {
                if (ReferenceEquals(_selection, owner))
                {
                    _selection = null;
                    UpdatePresentation();
                }
                owner.Dispose();
            }
        }

        private async Task<bool> ShowModelAsync(CdEntry row, string id, CancellationToken token)
        {
            var file = _models?.Files.FirstOrDefault(f => f.Id == id);
            if (file?.Outputs.GetValueOrDefault("glb")?.Path is not string relative) return false;
            PsxSurfaces? surfaces = null;
            var path = Path.Combine(_path, "..", "neversoft-mesh", relative);
            var ok = await _presenter.TryShowAsync(cancel => Task.Run<NativeScenePresentation?>(async () =>
            {
                surfaces = PsxSurfaces.Read(await NmtMeshPane.ReadAsync(path, cancel), row.Name, cancel);
                var doc = surfaces.Document;
                return new NativeScenePresentation(doc, doc, (bounds, aspect) => FrameReviewModel(bounds, aspect, [-.8f, .65f, .85f]), doc.DefaultSceneIndex)
                {
                    SurfaceAnimation = _surfaces.Animation(surfaces), AnimationTimeline = surfaces.Timeline
                };
            }, cancel), snapshot: null, cancellationToken: token);
            token.ThrowIfCancellationRequested();
            if (!ok || surfaces == null) return false;
            _renderSource = surfaces;
            _surfaces.Bind(surfaces);
            if (!_layout.RailPages.Contains(_render)) _layout.RailPages.Add(_render);
            return true;
        }

        private void AddActions(CdTile tile)
        {
            var row = tile.Reference;
            var actions = new List<UIElement>();
            if (row.CanEnter)
                actions.Add(Command(row.Kind == "Archive" ? "Open archive" : "Browse textures", () => Enter(row.Path)));
            if (row.Name == "skhan.psx")
                actions.Add(Command("Open in Maps", () =>
                {
                    _gallery.RememberMap("t2");
                    _gallery._shell.Navigation.SelectedItem = _gallery._explore.NavigationItems.Single(i => i.Tag is "maps");
                }));
            if (row.Model is string id) actions.Add(Command("Open in Meshes", () => _gallery.OpenFilesModel(id)));
            if (row.Name == "skhan_t.trg") actions.Add(Command("Open in Script Decompiler", () => _gallery.OpenScriptFile("skhan_t", false)));
            if (tile.Container == null)
                actions.Add(Command("Save original", () => SaveBytes(row.Name, _data.AsMemory(row.Offset, row.Size))));
            if (actions.Count > 0) _commands.Children.Add(ToolBar([.. actions]));
            var original = tile.Original.Reference;
            var properties = Column(Label(original.Path), Label($"{original.Size:N0} bytes"));
            if (row.Image is { } texture) properties.Children.Add(Label("Texture hash  " + texture.Hash));
            if (original.Sha256 is { } hash)
            {
                var digest = Label(hash, "ExploreMetadataStyle");
                digest.IsTextSelectionEnabled = true;
                properties.Children.Add(Column(Label("SHA-256"), digest));
            }
            var details = new Expander { Header = "Properties", Content = properties, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetAutomationId(details, "Nmt.Files.Properties");
            _commands.Children.Add(details);
        }
    }
}
