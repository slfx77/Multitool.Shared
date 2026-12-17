// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ActorArtRecord(string Id, string EngineClass, string ClassCode, string ArtPath,
        string ExportName, string Bytes, string Badge, string AutomationKey, long Size, string? Sha256);
    private sealed record ActorArtSource(string Id, ActorArtRecord[] Actors);
    private sealed record ActorArtCatalog(ActorArtSource[] Sources);
    private sealed record AlternateArt(string Writer, string Reason, string? NativeModelReason, string? SurfaceFrom);
    private sealed record ActorMedia(string? Thumbnail, string? Model, string? ModelReason, float[]? CameraDirection, AlternateArt? Alternate,
        string? SourceSha256, string? ModelSha256, long? ModelBytes, string? IdlePath = null);
    private sealed record ActorMediaCatalog(Dictionary<string, Dictionary<string, ActorMedia>> Sources);

    private sealed partial class AweActorPane : IAsyncDisposable
    {
        private sealed class Row : ThumbnailItem<ActorArtRecord>
        {
            public ActorMedia? Media { get; init; }
            public bool ShowFileName { get; init; }
            public override string Caption => ShowFileName ? Path.GetFileName(Reference.ArtPath) : Reference.ClassCode;
            public override string ListCaption => Reference.ArtPath;
            public override string AutomationKey => Reference.AutomationKey;
            public override string Badge => Reference.Badge;
            public override string NoArtworkGlyph => "\uE77B";
            public override bool CanRequestThumbnail => Media?.Thumbnail is not null;
        }

        private readonly ExploreGallery _gallery;
        private readonly ActorArtCatalog _catalog;
        private readonly ActorMediaCatalog _media;
        private readonly string _mediaRoot, _originalsRoot;
        private readonly BrowserFilterController<Row> _filter = new(row => [row.DisplayName, row.Reference.ClassCode, row.ListCaption]);
        private readonly HashSet<string> _checked = [];
        private readonly Direct3D12Graphics _graphics = new();
        private readonly NativeScenePreview _scene = new() { AutomationPrefix = "Awe.Actors.Native", Visibility = Visibility.Collapsed };
        private readonly NativeScenePresenter _presenter;
        private readonly ThumbnailLoader<ActorArtRecord> _images;
        private readonly TextBlock _status = Label("Select a class artwork entry to preview it.");
        private readonly TextBlock _inspector = Label("");
        private readonly TextBlock _feedback = Label("");
        private readonly TextBlock _actorCount = Label("");
        private readonly TextBlock _fileNames = Label("");
        private readonly Expander _files = new() { HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed };
        private readonly Button _selectVisible = new() { Content = "Select visible" };
        private readonly Button _clearChecks = new() { Content = "Clear checks" };
        private readonly Button _export = new() { Content = "Export checked artwork…", IsEnabled = false };
        private readonly Button _cancel = new() { Content = "Cancel", Visibility = Visibility.Collapsed };
        private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed };
        private readonly Task _initialized;
        private CancellationTokenSource? _selection, _exporting;
        private Task _showing = Task.CompletedTask, _writing = Task.CompletedTask;
        private Row[] _rows = [];
        private bool _closed;
        private readonly bool _models;
        public GalleryBrowserView View { get; }

        public AweActorPane(ExploreGallery gallery, bool models = false)
        {
            _models = models;
            View = models ? new GalleryBrowserView() : new ActorBrowserView(useLabeledViews: false);
            _gallery = gallery;
            _catalog = gallery.PrivateModel<ActorArtCatalog>("awe-actors/catalog") ?? new([]);
            _media = gallery.PrivateModel<ActorMediaCatalog>("awe-actor-art/index") ?? new([]);
            var modelRoot = Path.Combine(gallery._artwork!, "demo", "models");
            _mediaRoot = Path.Combine(modelRoot, "awe-actor-art");
            _originalsRoot = Path.Combine(modelRoot, "awe-actors");
            _presenter = new NativeScenePresenter(_scene, _graphics, gallery._picker);
            _presenter.PresentationFailed += (_, _, _, error) => { if (!_closed) _status.Text = error.Message; };
            _images = new ThumbnailLoader<ActorArtRecord>(View.DispatcherQueue, 192, 1);
            View.Gallery.ThumbnailRequested += (_, tile) => { if (tile is Row { CanRequestThumbnail: true } row) _images.Request(row); };
            AutomationProperties.SetAutomationId(View.Gallery, "Awe.Actors.ClassArt");
            AutomationProperties.SetAutomationId(_status, "Awe.Actors.Status");
            AutomationProperties.SetAutomationId(_export, "Awe.Actors.ExportChecked");
            AutomationProperties.SetAutomationId(_feedback, "Awe.Actors.ExportStatus");
            _inspector.IsTextSelectionEnabled = true;
            _status.TextWrapping = _inspector.TextWrapping = _feedback.TextWrapping = TextWrapping.Wrap;
            View.Gallery.ItemsView.ItemsSource = _filter.VisibleItems;
            View.Gallery.ItemsView.SelectionChanged += (_, _) => ChangeSelection();
            View.Toolbar.SearchChanged += (_, _) =>
            {
                _filter.SetFilter(View.Toolbar.Query);
                if (!_models) UpdateActorFooter();
            };
            View.Toolbar.SelectionCommandsVisible = models;
            View.Toolbar.SelectAllRequested += (_, _) => CheckRows(true);
            View.Toolbar.SelectNoneRequested += (_, _) => CheckRows(false);
            _export.Click += (_, _) => { if (_exporting is null) _writing = ExportAsync(); };
            _cancel.Click += (_, _) => _exporting?.Cancel();
            if (!models) CreateActorFooter();
            var stage = new Grid { RowSpacing = 6 };
            stage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stage.RowDefinitions.Add(new RowDefinition());
            stage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stage.Children.Add(_status);
            Grid.SetRow(_scene, 1);
            stage.Children.Add(_scene);
            var job = Column(_progress, _cancel, _feedback);
            Grid.SetRow(job, 2);
            stage.Children.Add(job);
            View.Workspace.PreviewContent = stage;
            if (!models) View.Workspace.InspectorContent = _inspector;
            if (models)
            {
                View.Gallery.UseExploreTiles(124);
                View.Workspace.BrowserHeader = Label("Meshes", "BodyStrongTextBlockStyle");
                View.Toolbar.Actions = null;
                _export.Content = "Export checked originals";
                CreateModelInspector();
                _initialized = View.InitializeAsync(gallery._localization, "Explore.Assets", "SceneInspection.Details", "Awe.Meshes");
                View.Gallery.ViewMode = BrowserViewMode.Thumbnails;
            }
            else
            {
                _initialized = ((ActorBrowserView)View).InitializeAsync(gallery._localization);
            }
        }

        private void CreateActorFooter()
        {
            View.Gallery.ViewMode = BrowserViewMode.Thumbnails;
            _selectVisible.Click += (_, _) => CheckRows(true);
            _clearChecks.Click += (_, _) => CheckRows(false);
            _actorCount.TextWrapping = _fileNames.TextWrapping = TextWrapping.Wrap;
            _fileNames.IsTextSelectionEnabled = true;
            _files.Content = new ScrollViewer { Content = _fileNames, MaxHeight = 148,
                HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            AutomationProperties.SetAutomationId(_files, "Awe.Actors.CheckedFiles");
            AutomationProperties.SetAutomationId(_actorCount, "Awe.Actors.SelectionCount");
            var commands = new Grid { ColumnSpacing = 4 };
            commands.ColumnDefinitions.Add(new ColumnDefinition());
            commands.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (var button in new[] { _selectVisible, _clearChecks })
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Padding = new Thickness(4, 0, 4, 0);
                button.MinHeight = 32;
                commands.Children.Add(button);
            }
            Grid.SetColumn(_clearChecks, 1);
            View.BrowserFooter = new StackPanel { Spacing = 4, Children = { commands, _actorCount, _files, _export } };
        }

        private IEnumerable<Row> CheckedArtwork() => _rows.Where(r => _checked.Contains(r.Reference.Id))
            .DistinctBy(r => r.Reference.ArtPath, StringComparer.OrdinalIgnoreCase);

        private void UpdateActorFooter()
        {
            int hidden = _checked.Count - _filter.VisibleItems.Count(row => _checked.Contains(row.Reference.Id));
            _actorCount.Text = $"{_filter.VisibleItems.Count:N0} visible · {_checked.Count:N0} checked" +
                (hidden > 0 ? $" · {hidden:N0} hidden" : "");
            _selectVisible.IsEnabled = _filter.VisibleItems.Count > 0;
            _clearChecks.IsEnabled = _checked.Count > 0;
            _files.Visibility = _checked.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_checked.Count == 0)
            {
                _files.IsExpanded = false;
                _fileNames.Text = "";
                return;
            }
            var rows = CheckedArtwork().ToArray();
            long kib = (rows.Sum(row => row.Reference.Size) + 1023) / 1024;
            _files.Header = $"{rows.Length:N0} {(rows.Length == 1 ? "original" : "originals")} · {kib:N0} KiB";
            _fileNames.Text = string.Join(Environment.NewLine, rows.Select(row => row.Reference.ExportName));
        }

        public string[] ModelFiles() => _catalog.Sources.First(s => s.Id == "jimmy-negatron")
            .Actors.Select(r => r.ArtPath).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();

        public void Open(string? source, string? path = null)
        {
            _exporting?.Cancel();
            ResetChecks();
            SetModel(null);
            _checked.Clear();
            _filter.SetFilter("");
            View.Toolbar.Query = "";
            var entries = _catalog.Sources.FirstOrDefault(s => s.Id == source)?.Actors ?? [];
            if (_models)
            {
                entries = entries.Where(row => path is null || row.ArtPath == path)
                    .DistinctBy(row => row.ArtPath, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(row => row.ArtPath).ToArray();
            }
            var media = source is not null && _media.Sources.TryGetValue(source, out var sourceMedia)
                ? sourceMedia : new Dictionary<string, ActorMedia>();
            _rows = entries.Select(entry => new Row { Reference = entry, ShowFileName = !_models, DisplayName = _models ? Path.GetFileName(entry.ArtPath) : entry.EngineClass,
                Media = media.GetValueOrDefault(entry.ArtPath.Replace('\\','/').ToLowerInvariant()) }).ToArray();
            _images.BeginSession((record, size, token) =>
            {
                if (media.GetValueOrDefault(record.ArtPath.Replace('\\','/').ToLowerInvariant())?.Thumbnail is not { } image) return null;
                using var file = File.OpenRead(Path.Combine(_mediaRoot, image));
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(file, 4096 * 4096, 4096, token), size, token);
            });
            foreach (var row in _rows)
                row.BindExportCheck(() => _checked.Contains(row.Reference.Id), value =>
                {
                    if (value) _checked.Add(row.Reference.Id);
                    else _checked.Remove(row.Reference.Id);
                    row.RefreshExportCheck();
                    UpdateExport();
                });
            _feedback.Text = "";
            _filter.ReplaceItems(_rows);
            if (_models)
                View.Gallery.ItemsView.SelectedItem = _rows.FirstOrDefault(row => row.DisplayName == "jimmybase.grn") ?? _rows.FirstOrDefault();
            else
            {
                View.Gallery.ItemsView.SelectedItem = null;
                ChangeSelection();
            }
            UpdateExport();
        }

        private void CheckRows(bool value)
        {
            if (value)
                _checked.UnionWith(_filter.VisibleItems.Select(r => r.Reference.Id));
            else
                _checked.Clear();
            foreach (var row in _rows) row.RefreshExportCheck();
            UpdateExport();
        }
        public void SetActive(bool active)
        {
            _presenter.SetPresentationActive(active);
            if (!active && _models)
            {
                _exporting?.Cancel();
                _checking?.Cancel();
            }
        }

        private void ChangeSelection()
        {
            if (_closed) return;
            _selection?.Cancel();
            ResetChecks();
            SetModel(null);
            var owner = _selection = new CancellationTokenSource();
            _showing = ShowAsync(_showing, View.Gallery.ItemsView.SelectedItem as Row, owner);
        }
        private async Task ShowAsync(Task previous, Row? row, CancellationTokenSource owner)
        {
            try
            {
                await previous;
                owner.Token.ThrowIfCancellationRequested();
                await _presenter.ClearAsync();
                owner.Token.ThrowIfCancellationRequested();
                _scene.Visibility = Visibility.Collapsed;
                _inspector.Text = row is null ? "" : string.Join(Environment.NewLine, row.DisplayName, row.Reference.ClassCode, row.ListCaption);
                if (row?.Media?.Alternate is { } alternate)
                    _inspector.Text += Environment.NewLine + Environment.NewLine +
                        string.Join(Environment.NewLine, new[] { alternate.Writer, alternate.Reason, alternate.NativeModelReason, alternate.SurfaceFrom }
                            .Where(value => !string.IsNullOrWhiteSpace(value)));
                _status.Text = row is null
                    ? _models ? "Select a model to preview it." : "Select a class artwork entry to preview it."
                    : "Opening " + row.ListCaption;
                if (row is null) return;
                if (row.Media?.Model is not { } model)
                {
                    _status.Text = row.Media?.ModelReason ?? "3D preview unavailable.";
                    return;
                }
                _scene.Visibility = Visibility.Visible;
                ModelDocument? document = null;
                var shown = await _presenter.TryShowAsync(token => Task.Run<NativeScenePresentation?>(async () =>
                {
                    using var stream = File.OpenRead(Path.Combine(_mediaRoot, model));
                    using var input = model.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(stream, CompressionMode.Decompress) : (Stream)stream;
                    using var bytes = new MemoryStream();
                    await input.CopyToAsync(bytes, token);
                    var doc = SceneGlbImporter.Read(bytes.ToArray(), row.ListCaption, cancellationToken: token);
                    document = doc;
                    return new NativeScenePresentation(doc, doc, (bounds, aspect) => FrameReviewModel(bounds, aspect, row.Media.CameraDirection), doc.DefaultSceneIndex);
                }, token), snapshot: null, cancellationToken: owner.Token);
                owner.Token.ThrowIfCancellationRequested();
                SetModel(document);
                _status.Text = shown
                    ? "Original artwork: " + row.ListCaption : "3D preview unavailable for " + row.ListCaption;
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!owner.IsCancellationRequested) _status.Text = e.Message; }
            finally
            {
                if (ReferenceEquals(owner, _selection)) _selection = null;
                owner.Dispose();
            }
        }

        private async Task ExportAsync(ArtworkOutput[]? selection = null)
        {
            if (_closed || _exporting != null) return;
            var records = selection ?? CheckedArtwork().Select(r => Original(r, _originalsRoot)).ToArray();
            if (records.Length == 0) return;
            using var owner = new CancellationTokenSource();
            _exporting = owner;
            UpdateExport();
            try
            {
                _feedback.Text = _models ? "Choose an export folder." : "Choose a folder for the checked artwork.";
                var folder = await _gallery._picker.PickFolderAsync();
                owner.Token.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(folder))
                {
                    _feedback.Text = "Export canceled.";
                    return;
                }
                _progress.Value = 0;
                _progress.Maximum = records.Length;
                _cancel.Visibility = _progress.Visibility = Visibility.Visible;
                var completed = 0;
                var failures = new List<string>();
                foreach (var record in records)
                {
                    owner.Token.ThrowIfCancellationRequested();
                    try
                    {
                        var path = Path.GetFullPath(record.ExportName, folder);
                        var relative = Path.GetRelativePath(folder, path);
                        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar))
                            throw new InvalidDataException("Invalid export path.");
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        await StagedStreamExport.WriteGeneratedAsync(path, async (output, token) =>
                        {
                            if (record.Image is { } image)
                            {
                                await output.WriteAsync(image.CopyContent(), token);
                                return;
                            }
                            using var file = File.OpenRead(record.FilePath!);
                            using var input = new GZipStream(file, CompressionMode.Decompress);
                            await input.CopyToAsync(output, token);
                        }, overwrite: false, cancellationToken: owner.Token);
                        completed++;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failures.Add(record.ExportName + " · " + e.Message); }
                    _progress.Value++;
                }
                _feedback.Text = completed + " exported · " + failures.Count + " failed" + (failures.Count > 0 ? Environment.NewLine + string.Join(Environment.NewLine, failures) : "");
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested)
            {
                if (!_closed) _feedback.Text = "Export canceled.";
            }
            catch (Exception e)
            {
                if (!owner.IsCancellationRequested)
                    _feedback.Text = string.IsNullOrWhiteSpace(e.Message)
                        ? $"Windows could not complete the export (0x{e.HResult:X8}). Try a different output folder."
                        : e.Message;
            }
            finally
            {
                _progress.Visibility = _cancel.Visibility = Visibility.Collapsed;
                _exporting = null;
                UpdateExport();
            }
        }

        public async ValueTask DisposeAsync()
        {
            _closed = true;
            _selection?.Cancel();
            _exporting?.Cancel();
            _checking?.Cancel();
            await Task.WhenAll(_initialized, _showing, _writing, _checkTask);
            await _images.DisposeAsync();
            await _presenter.DisposeAsync();
            _graphics.Dispose();
            _filter.Dispose();
            await View.DisposeAsync();
        }
    }
}
