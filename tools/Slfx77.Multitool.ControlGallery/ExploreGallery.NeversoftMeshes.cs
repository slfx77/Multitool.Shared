// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;
internal sealed partial class ExploreGallery
{
    private static CameraNavigationState FrameReviewModel(Bounds3 bounds, float aspect, float[]? direction)
    {
        var eye = direction is { Length: 3 } ? new Vector3(direction[0], direction[1], direction[2]) : new Vector3(.45f, .28f, -.85f);
        var view = CameraFraming.Perspective(bounds, eye, Vector3.UnitY, MathF.PI / 3, aspect, minimumRadius: .01);
        var radius = Math.Max(.01, bounds.Radius);
        var distance = Math.Max(Vector3.Distance(view.Pose.Position, bounds.Center) * 20d, radius * 40d);
        var lens = CameraLens.Perspective(view.Lens.VerticalExtent, (float)(radius * .001), (float)(distance + radius * 2));
        return new CameraNavigationState(view.Pose.Position, bounds.Center, Vector3.UnitY, lens, new CameraNavigationLimits(radius * .01, distance, (float)(radius * .01), (float)(radius * 40)));
    }

    private NmtMeshPane? _nmtMesh;
    private FrameworkElement MeshConverterSample()
    {
        if (_nmtMesh is not null) return _nmtMesh.View;
        if (!HasArtwork || PrivateModel<NmtCatalog>("neversoft-mesh/catalog") is not { } catalog)
            return MissingModel();
        _nmtMesh = new(this, catalog, PrivateModel<NmtArtCatalog>("neversoft-mesh-art/index") ?? new([]));
        return _nmtMesh.View;
    }

    private sealed partial class NmtMeshPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly NmtCatalog _catalog;
        private readonly NmtArtCatalog _media;
        private readonly string _root;
        private readonly GalleryBrowserView _browser = new();
        private readonly NativeScenePreview _preview = new()
        {
            AutomationPrefix = "NMT.Mesh.Preview"
        };
        private readonly Direct3D12Graphics _graphics = new();
        private readonly NativeScenePresenter _presenter;
        private readonly SurfacePlayback _surfaces;
        private readonly BrowserFilterController<NmtMeshRow> _list = new(row => [row.PathLabel, row.Badge, row.StateLabel]);
        private readonly ThumbnailLoader<string> _images;
        private readonly ExplorePageHeader _header = new();
        private readonly TextBlock _count = Label(""), _title = Label("Mesh preview", "ExploreSectionHeadingStyle"), _summary = Label(""), _feedback = Label("");
        private readonly StackPanel _options = Column(), _output = Column();
        private readonly ComboBox _format = Options("NMT.Mesh.Format", "Filter by format", ["All formats"]);
        private readonly ResponsiveSelectorBar _modes = new();
        private readonly CheckBox _glb = new()
        {
            Content = "Export GLB",
            IsChecked = true
        }, _blend = new()
        {
            Content = "Export Blender (.blend)"
        };
        private readonly CheckBox _include = new()
        {
            Content = "Include animations"
        };
        private readonly Button _convert = new()
        {
            Content = "Convert files"
        }, _cancel = new()
        {
            Content = "Cancel",
            Visibility = Visibility.Collapsed
        };
        private readonly ProgressBar _progress = new()
        {
            Visibility = Visibility.Collapsed
        };
        private readonly Button _diagnostics = new()
        {
            Content = "Diagnostics",
            Visibility = Visibility.Collapsed
        };
        private readonly List<string> _errors = [];
        private readonly HashSet<string> _checked = [];
        private readonly Task _initialized;
        private CancellationTokenSource? _selection, _job;
        private Task _showing = Task.CompletedTask, _working = Task.CompletedTask;
        private NmtMeshRow[] _rows = [];
        private NmtScope? _scope;
        private int _sort;
        private bool _descending, _updating, _closed;
        private NmtMeshRow? Current => _browser.Gallery.ItemsView.SelectedItem as NmtMeshRow;
        public FrameworkElement View => _browser;

        public NmtMeshPane(ExploreGallery gallery, NmtCatalog catalog, NmtArtCatalog media)
        {
            _gallery = gallery;
            _catalog = catalog;
            _media = media;
            _discovery = gallery.PrivateModel<NmtDiscovery>("neversoft-mesh-discovery/catalog") ?? new([], []);
            _root = Path.Combine(gallery._artwork!, "demo", "models");
            _presenter = new NativeScenePresenter(_preview, _graphics, gallery._picker);
            _surfaces = new SurfacePlayback(_preview.View, "NMT.Mesh");
            _images = new ThumbnailLoader<string>(_browser.DispatcherQueue, 192, 2);
            _browser.Gallery.ThumbnailRequested += (_, item) =>
            {
                if (item is NmtMeshRow { CanRequestThumbnail: true } row)
                    _images.Request(row);
            };
            var toolbar = new SourceToolbar();
            toolbar.SetLocalization(gallery._localization, "Gallery.Toolbar.Empty", sourceNameKey: "Gallery.Toolbar.Path");
            toolbar.AddCommand("Gallery.Toolbar.File", "NMT.Mesh.OpenFile", new SymbolIcon(Symbol.OpenFile), (sender, _) => PickSource((FrameworkElement)sender, false));
            toolbar.AddCommand("Gallery.Toolbar.Folder", "NMT.Mesh.OpenFolder", new SymbolIcon(Symbol.Folder), (sender, _) => PickSource((FrameworkElement)sender, true));
            _header.Toolbar = toolbar;
            _browser.Header = _header;
            var listHeader = new Grid
            {
                Padding = new Thickness(4, 2, 4, 2),
                ColumnSpacing = 6,
                MinWidth = 605
            };
            int[] widths = [28, 165, 80, 60, 60, 78, 90];
            foreach (var width in widths)
                listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            string[] columns = ["File name", "Format", "Objects", "Meshes", "Triangles", "Status"];
            for (int i = 0; i < columns.Length; i++)
            {
                var index = i;
                var b = new Button
                {
                    Content = columns[i],
                    Margin = new Thickness(0),
                    Padding = new Thickness(4, 2, 4, 2),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                b.Click += (_, _) =>
                {
                    _descending = _sort == index && !_descending;
                    _sort = index;
                    RefreshOrder();
                };
                Grid.SetColumn(b, i + 1);
                listHeader.Children.Add(b);
            }

            _browser.Gallery.ListHeader = listHeader;
            _browser.Gallery.ListItemTemplate = (DataTemplate)new NmtMeshRows()["MeshListRow"];
            _browser.Gallery.ItemsView.ItemsSource = _list.VisibleItems;
            _browser.Gallery.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_updating && !_closed)
                    _browser.DispatcherQueue.TryEnqueue(() => { if (!_updating && !_closed) SelectionChanged(); });
            };
            _browser.Toolbar.SearchChanged += (_, _) => Filter();
            _format.SelectionChanged += (_, _) => Filter();
            _browser.Toolbar.Filters = _format;
            _browser.Toolbar.SelectionCommandsVisible = true;
            _browser.Toolbar.SelectAllRequested += (_, _) => CheckVisible(true);
            _browser.Toolbar.SelectNoneRequested += (_, _) => CheckVisible(false);
            _browser.BrowserFooter = _count;
            _browser.Workspace.PreviewHeader = Column(_title, _summary);
            _browser.Workspace.PreviewContent = _preview;
            _browser.Workspace.InspectorHeader = _modes;
            _browser.Workspace.InspectorContent = new ScrollViewer
            {
                Content = Column(_options, _output),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _previewWire = _preview.RenderControls.DetachWireframeToggle();
            _previewCapture = _preview.RenderControls.DetachCaptureCommand();
            foreach (var name in new[]
            {
                "Animations",
                "Display settings",
                "Batch export",
                "Render"
            }

            )
            {
                var item = new SelectorBarItem
                {
                    Text = name
                };
                AutomationProperties.SetAutomationId(item, "NMT.Mesh.Panel." + name.Replace(" ", ""));
                _modes.Items.Add(item);
            }

            _modes.SelectedItem = _modes.Items[2];
            _modes.SelectionChanged += (_, _) => Panel();
            _glb.Click += (_, _) => Sync();
            _blend.Click += (_, _) => Sync();
            _convert.Style = StyleFor("AccentButtonStyle");
            _convert.Click += (_, _) => Start(ConvertAsync);
            _cancel.Click += (_, _) => _job?.Cancel();
            _diagnostics.Click += (_, _) =>
            {
                var fly = new Flyout
                {
                    Content = new ScrollViewer
                    {
                        MaxHeight = 360,
                        Content = Label(string.Join(Environment.NewLine, _errors))
                    }
                };
                fly.ShowAt(_diagnostics);
            };
            foreach (var e in new FrameworkElement[]
            {
                _progress,
                _feedback,
                _cancel,
                _diagnostics
            }

            )
                _output.Children.Add(e);
            AutomationProperties.SetAutomationId(_browser.Gallery.ItemsView, "NMT.Mesh.Files");
            AutomationProperties.SetAutomationId(_title, "NMT.Mesh.Title");
            AutomationProperties.SetAutomationId(_count, "NMT.Mesh.Count");
            AutomationProperties.SetAutomationId(_convert, "NMT.Mesh.Convert");
            AutomationProperties.SetAutomationId(_feedback, "NMT.Mesh.Status");
            _initialized = _browser.InitializeAsync(gallery._localization, "Gallery.Meshes", "SceneInspection.Details", "NMT.Mesh");
            _browser.Loaded += OpenInitialSource;

            void OpenInitialSource(object sender, RoutedEventArgs args)
            {
                _browser.Loaded -= OpenInitialSource;
                _browser.DispatcherQueue.TryEnqueue(() =>
                {
                    if (!_closed && _scope is null) Open(catalog.Sources[0]);
                });
            }
        }

        private void PickSource(FrameworkElement anchor, bool folder)
        {
            var menu = new MenuFlyout();
            foreach (var scope in _catalog.Sources.Where(s => (s.Kind == "folder") == folder))
            {
                var item = new MenuFlyoutItem
                {
                    Text = scope.Path
                };
                item.Click += (_, _) => Open(scope);
                menu.Items.Add(item);
            }

            if (folder)
            {
                var rigs = new MenuFlyoutItem { Text = RigFolder, IsEnabled = _job == null };
                AutomationProperties.SetAutomationId(rigs, "NMT.Mesh.RigFolder");
                rigs.Click += (_, _) => OpenRigs();
                menu.Items.Add(rigs);
            }
            menu.ShowAt(anchor);
        }

        public void OpenModel(string id)
        {
            var source = _catalog.Sources.FirstOrDefault(s => s.Files.Contains(id));
            if (source is null) return;
            if (source != _scope || _restoreMeshes != null) Open(source, id);
            else
            {
                _browser.Toolbar.Query = "";
                _format.SelectedIndex = 0;
                Filter();
                _browser.Gallery.ItemsView.SelectedItem = _rows.FirstOrDefault(r => r.Reference == id);
            }
        }

        private void Open(NmtScope scope, string? model = null)
        {
            _restoreMeshes?.Invoke();
            _job?.Cancel();
            _scope = scope;
            _updating = true;
            _checked.Clear();
            _banks.Clear();
            _include.IsChecked = false;
            _errors.Clear();
            _feedback.Text = "";
            _header.Toolbar!.SourcePath = scope.Path;
            _header.SourceLabel = scope.Game;
            _header.PlatformLabel = scope.Platform;
            _rows = scope.Files.Select(id => _catalog.Files.First(f => f.Id == id)).Select(file => new NmtMeshRow { Reference = file.Id, File = file, Art = _media.Rows.GetValueOrDefault(file.Id), DisplayName = file.Name }).ToArray();
            foreach (var row in _rows)
            {
                if (row.File.Checked)
                    _checked.Add(row.Reference);
                row.SetStatus(row.File.Status);
                row.BindExportCheck(() => _checked.Contains(row.Reference), value =>
                {
                    if (value)
                        _checked.Add(row.Reference);
                    else
                        _checked.Remove(row.Reference);
                    row.RefreshExportCheck();
                    Sync();
                });
            }

            _images.BeginSession((id, size, token) =>
            {
                if (_media.Rows.GetValueOrDefault(id)?.Thumbnail is not { } path)
                    return null;
                using var input = File.OpenRead(Path.Combine(_root, "neversoft-mesh-art", path));
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(input, 4096 * 4096, 4096, token), size, token);
            });
            _format.ItemsSource = new[]
            {
                "All formats"
            }.Concat(_rows.Select(r => r.Badge).Distinct()).ToArray();
            _format.SelectedIndex = 0;
            _browser.Toolbar.Query = "";
            _list.SetFilter("");
            _sort = 0;
            _descending = false;
            RefreshOrder();
            _browser.Gallery.ItemsView.SelectedItem = _rows.FirstOrDefault(r => r.Reference == model) ?? _rows.FirstOrDefault();
            _updating = false;
            SelectionChanged();
            Sync();
        }

        private void Filter()
        {
            if (_updating || _closed)
                return;
            var selected = Current;
            _list.SetFilter(_browser.Toolbar.Query, row => _format.SelectedIndex <= 0 || row.Badge == _format.SelectedItem as string);
            if (selected is not null && _list.VisibleItems.Contains(selected))
                _browser.Gallery.ItemsView.SelectedItem = selected;
            Sync();
        }

        private void RefreshOrder()
        {
            object Key(NmtMeshRow r) => _sort switch
            {
                1 => r.Badge,
                2 => Count(r.Objects),
                3 => Count(r.Meshes),
                4 => Count(r.Triangles),
                5 => r.StateLabel,
                _ => r.PathLabel
            };
            static int Count(string v) => int.TryParse(v, out var n) ? n : 0;
            var selected = Current;
            _list.ReplaceItems(_descending ? _rows.OrderByDescending(Key) : _rows.OrderBy(Key));
            if (selected is not null && _list.VisibleItems.Contains(selected))
                _browser.Gallery.ItemsView.SelectedItem = selected;
            Filter();
        }

        private void CheckVisible(bool value)
        {
            foreach (var row in _list.VisibleItems)
            {
                if (value)
                    _checked.Add(row.Reference);
                else
                    _checked.Remove(row.Reference);
                row.RefreshExportCheck();
            }

            Sync();
        }

        private void Sync()
        {
            int hidden = _checked.Count - _list.VisibleItems.Count(r => _checked.Contains(r.Reference));
            _count.Text = $"{_list.VisibleItems.Count} visible · {_checked.Count} checked" + (hidden > 0 ? $" · {hidden} hidden" : "");
            _include.Visibility = _checked.Count == 1 && Current is { Art.Animation: not null } r && _checked.Contains(r.Reference) && BankFor(r)?.Checked.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _convert.IsEnabled = _job is null && _checked.Count > 0 && (_glb.IsChecked == true || _blend.IsChecked == true);
            _diagnostics.Visibility = _errors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SelectionChanged()
        {
            _selection?.Cancel();
            var owner = _selection = new CancellationTokenSource();
            var row = Current;
            _title.Text = row?.DisplayName ?? "Mesh preview";
            _summary.Text = row?.File.Format ?? "No meshes in this source.";
            _surfaces.Bind(null);
            if (Discovery(row)?.Discoverable == true || row?.Reference == "thps2-hangar-skhan-psx")
                _modes.SelectedItem = _modes.Items[0];
            _preview.SetMessage(null);
            _showing = ShowAsync(_showing, row, owner);
            Panel();
            Sync();
        }

        private string ModelPath(NmtMeshRow row) => row.Art?.Animation is { } anim ? Path.Combine(_root, "neversoft-mesh-art", anim.Model) : Path.Combine(_root, "neversoft-mesh", row.File.Outputs["glb"].Path!);
        public static async Task<byte[]> ReadAsync(string path, CancellationToken token)
        {
            using var file = File.OpenRead(path);
            using var stream = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? (Stream)new GZipStream(file, CompressionMode.Decompress) : file;
            using var bytes = new MemoryStream();
            await stream.CopyToAsync(bytes, token);
            return bytes.ToArray();
        }

        private async Task ShowAsync(Task before, NmtMeshRow? row, CancellationTokenSource owner)
        {
            try
            {
                await before;
                var token = owner.Token;
                token.ThrowIfCancellationRequested();
                await _presenter.ClearAsync();
                token.ThrowIfCancellationRequested();
                if (row is null)
                    return;
                int? clip = row.Reference == Skater ? BankFor(row)?.Active : null;
                PsxSurfaces? surfaces = null;
                var ok = await _presenter.TryShowAsync(cancel => Task.Run<NativeScenePresentation?>(async () =>
                {
                    var bytes = await PreviewBytesAsync(row, clip, cancel);
                    if (row.File.Format == "PSX") surfaces = PsxSurfaces.Read(bytes, row.PathLabel, cancel);
                    var document = surfaces?.Document ?? SceneGlbImporter.Read(bytes, row.PathLabel, cancellationToken: cancel);
                    return new NativeScenePresentation(document, document, (bounds, aspect) => FrameReviewModel(bounds, aspect, [-.8f, .65f, .85f]), document.DefaultSceneIndex)
                    {
                        SurfaceAnimation = _surfaces.Animation(surfaces), AnimationTimeline = surfaces?.Timeline
                    };
                }, cancel), snapshot: null, cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (ok) _surfaces.Bind(surfaces);
                else
                    _summary.Text = "No 3D preview for " + row.DisplayName;
            }
            catch (OperationCanceledException)when (owner.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                if (!owner.IsCancellationRequested)
                    _summary.Text = e.Message;
            }
            finally
            {
                if (ReferenceEquals(_selection, owner))
                    _selection = null;
                owner.Dispose();
            }
        }

        public void SetActive(bool active)
        {
            _meshPageActive = active;
            _presenter.SetPresentationActive(active && _restoreMeshes == null);
            _surfaces.SetActive(active && _restoreMeshes == null);
        }
        public async ValueTask DisposeAsync()
        {
            _closed = true;
            _surfaces.Bind(null);
            _selection?.Cancel();
            _job?.Cancel();
            await Task.WhenAll(_initialized, _showing, _working);
            await _images.DisposeAsync();
            await _presenter.DisposeAsync();
            _graphics.Dispose();
            _list.Dispose();
            await _browser.DisposeAsync();
        }
    }
}
