// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Operations;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ScriptCatalog(ScriptSource[] Sources, ScriptFile[] Files);
    private sealed record ScriptSource(string Id, string Game, string Platform, string Path, string Kind, string[] Files);
    private sealed record ScriptFile(string Id, string Name, string Path, string Format, int Count, string Status,
        string Model, string? Bytes, long Size, string? Output, string OutputName);
    private sealed record ScriptModel(ScriptDoc Detail, ScriptNode[] Nodes);
    private sealed record ScriptNode(int Index, string IndexDisplay, string Type, string Summary, ScriptDoc Detail);
    private sealed record ScriptDoc(string Title, string? Caption, ScriptSection[] Sections);
    private sealed record ScriptSection(string Title, ScriptField[] Fields, string? Body);
    private sealed record ScriptField(string Label, string Value, int? Target, ScriptField[]? Children);

    private sealed class ScriptRows<T> : ITableRows<T> where T : class
    {
        public IReadOnlyList<T> Roots { get; private set; } = [];
        public event EventHandler? RowsChanged;
        public void Set(IReadOnlyList<T> rows) { Roots = rows; RowsChanged?.Invoke(this, EventArgs.Empty); }
        public bool CanExpand(T row) => false;
        public ValueTask<IReadOnlyList<T>> ChildrenAsync(T row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<T>>([]);
        public bool CanCheck(T row) => false;
        public string? CheckBlockedReason(T row) => null;
        public TableStatus? Status(T row) => null;
    }

    private ScriptPane? _scripts;
    private void OpenScriptFile(string file, bool bytes)
    {
        // Resolve the same retained pane whether Layouts or the tools rail opens it first.
        GetScriptPane(openDefault: false)?.OpenFile(file, bytes);
        _shell.Navigation.SelectedItem = _destinations.Single(link => link.Value == _samples["nmt-scripts"]).Key;
    }

    private FrameworkElement ScriptSample() => GetScriptPane(openDefault: true)?.View ?? MissingModel();

    private ScriptPane? GetScriptPane(bool openDefault)
    {
        if (_scripts is not null) return _scripts;
        var catalog = PrivateModel<ScriptCatalog>("neversoft-scripts/catalog");
        return _scripts = catalog is null ? null : new ScriptPane(this, catalog, openDefault);
    }

    private sealed class ScriptPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly string _directory;
        private readonly StructuredDetailsView _details = new() { UseSharedCatalog = true };
        private readonly AssetContentView _contents = new();
        private readonly OutputFolderControl _output = new();
        private readonly Button _export = new() { Content = "Export" };
        private readonly SelectorBar _presentation = new();
        private readonly SelectorBarItem _detailTab = new() { Text = "Details" }, _byteTab = new() { Text = "Contents" };
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly ScriptRows<ScriptFile> _fileRows = new();
        private readonly ScriptRows<ScriptNode> _nodeRows = new();
        private readonly TextBox _nodeQuery;
        private readonly ItemTableBinding<ScriptFile> _files;
        private readonly ItemTableBinding<ScriptNode> _nodes;
        private readonly HashSet<Task> _reads = [];
        private ScriptFile? _current;
        private ScriptModel? _model;
        private InspectionDomain? _domain;
        private CancellationTokenSource? _read, _job;
        private Task _exportTask = Task.CompletedTask;
        private bool _active = true, _disposed;
        private int _generation;
        public FrameworkElement View { get; }

        public Action<string, bool> OpenFile { get; }

        public ScriptPane(ExploreGallery gallery, ScriptCatalog catalog, bool openDefault)
        {
            _gallery = gallery;
            _directory = Path.Combine(gallery._artwork!, "demo", "models", "neversoft-scripts");
            var sources = catalog.Sources;
            var (header, bar) = gallery.SampleSource(sources[0].Platform);
            var workspace = gallery.Workspace("ScriptDecompiler", "Files", "Inspector", 1, 1.2);
            var fileTable = Table("Files", _fileRows, [
                Col<ScriptFile>("FileName", f => f.Name, 108), Col<ScriptFile>("Format", f => f.Format, 58),
                Col<ScriptFile>("Items", f => f.Count, 48), Col<ScriptFile>("Status", f => f.Status, 66)],
                f => [f.Name, f.Format, f.Path, f.Count.ToString()], out _files, out var fileQuery);
            var nodeTable = Table("Nodes", _nodeRows, [
                Col<ScriptNode>("Index", n => n.Index, 54) with { Text = n => n.IndexDisplay },
                Col<ScriptNode>("Type", n => n.Type, 100), Col<ScriptNode>("Summary", n => n.Summary, 160)],
                n => [n.IndexDisplay, n.Type, n.Summary], out _nodes, out _nodeQuery);
            workspace.BrowserContent = WithToolbar(fileQuery, fileTable);
            workspace.PreviewHeader = Label("Nodes", "BodyStrongTextBlockStyle");
            workspace.PreviewContent = WithToolbar(_nodeQuery, nodeTable);
            _contents.Initialize(gallery._localization, "Scripts.Contents", alignCommands: true);
            _presentation.Items.Add(_detailTab);
            _presentation.Items.Add(_byteTab);
            AutomationProperties.SetAutomationId(_detailTab, "Scripts.DetailsTab");
            AutomationProperties.SetAutomationId(_byteTab, "Scripts.ContentsTab");
            var inspector = new Grid();
            inspector.Children.Add(_details);
            inspector.Children.Add(_contents);
            workspace.InspectorContent = WithToolbar(_presentation, inspector);
            _presentation.SelectionChanged += (_, _) => UpdatePresentation();
            _presentation.SelectedItem = _detailTab;
            _files.SelectionChanged += (_, file) => { if (file is not null && file != _current) Read(file); };
            _nodes.SelectionChanged += (_, node) => { if (node is not null) Show(node.Detail, node.Index); };
            _output.Initialize(gallery._localization, "Scripts.Output");
            _output.BrowseRequested += async (_, _) =>
            {
                try { await _output.PickAsync(() => gallery._picker.PickFolderAsync(), () => !_disposed && _job is null); }
                catch (Exception error) { _status.Text = error.Message; }
            };
            AutomationProperties.SetAutomationId(_export, "Scripts.Export");
            AutomationProperties.SetAutomationId(_status, "Scripts.Status");
            _export.VerticalAlignment = VerticalAlignment.Bottom;
            _export.Click += (_, _) =>
            {
                if (_job is not null) { _job.Cancel(); return; }
                if (_exportTask.IsCompleted) _exportTask = ExportAsync();
            };
            var footer = new Grid { ColumnSpacing = 8 };
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.Children.Add(_output);
            Grid.SetColumn(_export, 1); footer.Children.Add(_export);
            var fileLookup = catalog.Files.ToDictionary(f => f.Id);
            void Open(ScriptSource source, ScriptFile? single)
            {
                _generation++;
                header.SourceLabel = source.Game;
                header.PlatformLabel = source.Platform;
                bar.SourcePath = single?.Path ?? source.Path;
                fileQuery.Text = _nodeQuery.Text = "";
                var admitted = single is null ? source.Files.Select(id => fileLookup[id]).ToArray() : [single];
                _fileRows.Set(admitted);
                var first = admitted.FirstOrDefault(f => f.Id == "skhan_t") ?? admitted.First();
                _files.SelectedItem = first;
                Read(first);
            }
            var openFile = bar.AddCommand("Gallery.Toolbar.File", "Scripts.OpenFile", new SymbolIcon(Symbol.OpenFile));
            var folder = bar.AddCommand("Gallery.Toolbar.Folder", "Scripts.OpenFolder", new SymbolIcon(Symbol.Folder));
            var archives = sources.Where(s => s.Kind == "archive")
                .Select(s => (s.Path, (Action)(() => Open(s, null))));
            var individual = sources.SelectMany(source => source.Files.Select(id =>
                (fileLookup[id].Name, (Action)(() => Open(source, fileLookup[id])))));
            SampleSourceMenu(openFile, archives.Concat(individual));
            SampleSourceMenu(folder, sources.Where(s => s.Kind == "folder").Select(s => (s.Path, (Action)(() => Open(s, null)))));
            View = JobLayout(header, workspace, Column(_status, footer));
            OpenFile = (file, bytes) =>
            {
                var owner = sources.FirstOrDefault(s => s.Files.Contains(file));
                if (owner is null || !fileLookup.TryGetValue(file, out var entry))
                {
                    _status.Text = $"Missing {file}.qb in the script catalog.";
                    return;
                }
                Open(owner, entry);
                _presentation.SelectedItem = bytes && entry.Bytes is not null ? _byteTab : _detailTab;
            };
            if (openDefault) Open(sources[0], null);
        }

        private static TableColumn<T> Col<T>(string key, Func<T, object?> read, double width) where T : class =>
            new(key, "Gallery.Column." + key, TableColumnKind.Text, read) { Width = width, MinWidth = 42 };

        private ItemTable Table<T>(string name, ScriptRows<T> rows, TableColumn<T>[] columns,
            Func<T, IEnumerable<string?>> fields, out ItemTableBinding<T> binding, out TextBox search) where T : class
        {
            var table = new ItemTable();
            AutomationProperties.SetAutomationId(table, "Scripts." + name);
            var projection = binding = table.Bind(columns, rows, new TableOptions(), _gallery._localization, searchFields: fields);
            var input = search = new TextBox { PlaceholderText = "Search " + name.ToLowerInvariant(), MinWidth = 0 };
            AutomationProperties.SetAutomationId(input, "Scripts.Search" + name);
            input.TextChanged += (_, _) => projection.Projection.SetSearch(input.Text);
            _gallery._tables.Add(table);
            return table;
        }

        private void Read(ScriptFile file)
        {
            if (_disposed) return;
            _read?.Cancel();
            var lifetime = _read = new CancellationTokenSource();
            _current = file; _model = null; _domain = null;
            _details.Clear(); _nodeRows.Set([]);
            _byteTab.IsEnabled = file.Bytes is not null;
            if (!_byteTab.IsEnabled) _presentation.SelectedItem = _detailTab;
            _status.Text = "Opening " + file.Name;
            var task = LoadAsync(file, lifetime);
            _reads.Add(task);
            _ = RetireAsync();
            async Task RetireAsync()
            {
                try { await task; }
                finally { _reads.Remove(task); }
            }
        }

        private async Task LoadAsync(ScriptFile file, CancellationTokenSource lifetime)
        {
            try
            {
                AssetContentReader? reader = null;
                if (file.Bytes is { } bytes)
                {
                    var stream = File.OpenRead(Path.Combine(_directory, bytes));
                    reader = new AssetContentReader(_ => ValueTask.FromResult<Stream>(stream), stream,
                        new AssetReference("neversoft-review", file.Path, file.Id), file.Size, CancellationToken.None);
                }
                await _contents.SetReaderAsync(reader);
                lifetime.Token.ThrowIfCancellationRequested();
                await using var packed = File.OpenRead(Path.Combine(_directory, file.Model));
                using var raw = new GZipStream(packed, CompressionMode.Decompress);
                var model = await JsonSerializer.DeserializeAsync<ScriptModel>(raw, JsonSerializerOptions.Web, lifetime.Token)
                    ?? throw new InvalidDataException("The script document is empty.");
                lifetime.Token.ThrowIfCancellationRequested();
                _model = model;
                _domain = new InspectionDomain(file, _generation, model, this, "nodes", model.Nodes.Length);
                _nodeRows.Set(model.Nodes);
                Show(model.Detail);
                _status.Text = $"{file.Name} · {model.Nodes.Length:N0} items";
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception error) { if (_read == lifetime) _status.Text = error.Message; }
            finally { if (_read == lifetime) _read = null; lifetime.Dispose(); }
        }

        private void Show(ScriptDoc detail, int? index = null)
        {
            if (_domain is not { } domain) return;
            static DocumentProperty Property(ScriptField f) => new(DocumentText.Raw(f.Label), DocumentText.Raw(f.Value),
                f.Children?.Select(Property));
            var links = new List<DocumentReference>();
            var incoming = new List<DocumentReference>();
            var sections = new List<DocumentSection>();
            foreach (var section in detail.Sections)
            {
                if (section.Title is "Links" or "Referenced by")
                {
                    var references = section.Title == "Links" ? links : incoming;
                    references.AddRange(section.Fields.Select(f => new DocumentReference(DocumentText.Raw(f.Value),
                        f.Target is int i ? new InspectionTarget(domain, i) : null)));
                    continue;
                }
                sections.Add(new DocumentSection(DocumentText.Raw(section.Title), section.Fields.Select(Property),
                    section.Body is null ? null : [DocumentText.Raw(section.Body)]));
            }
            _details.SetDocument(new StructuredDocument(domain, DocumentText.Raw(detail.Title),
                index is int n ? new InspectionTarget(domain, n) : null,
                detail.Caption is null ? null : DocumentText.Raw(detail.Caption), links: links, incoming: incoming, sections: sections), target =>
            {
                if (!ReferenceEquals(domain, _domain)) return;
                var node = _model?.Nodes.FirstOrDefault(v => v.Index == target.OccurrenceIndex);
                if (node is null) return;
                _nodeQuery.Text = "";
                _nodes.SelectedItem = node;
                Show(node.Detail, node.Index);
            });
        }

        public void SetActive(bool active) { _active = active; UpdatePresentation(); }
        private void UpdatePresentation()
        {
            var bytes = _presentation.SelectedItem == _byteTab;
            _details.Visibility = bytes ? Visibility.Collapsed : Visibility.Visible;
            _contents.Visibility = bytes ? Visibility.Visible : Visibility.Collapsed;
            _details.SetPresentationActive(_active && !bytes);
            _contents.SetPresentationActive(_active && bytes);
        }

        private async Task ExportAsync()
        {
            var generation = _generation;
            var files = _fileRows.Roots.ToArray();
            using var job = _job = new CancellationTokenSource();
            try
            {
                var directory = await _output.CaptureAsync(() => _gallery._picker.PickFolderAsync(),
                    () => !_disposed && !job.IsCancellationRequested && generation == _generation);
                if (directory is null || _disposed) return;
                _output.IsEnabled = false; _export.Content = "Cancel";
                int saved = 0, errors = 0;
                string? lastError = null;
                foreach (var file in files)
                {
                    job.Token.ThrowIfCancellationRequested();
                    if (generation == _generation) _status.Text = $"Exporting {file.Name} · {saved + errors} of {files.Length}";
                    try
                    {
                        if (file.Output is null) throw new InvalidDataException(file.Status);
                        await StagedStreamExport.WriteGeneratedAsync(Path.Combine(directory, file.OutputName), async (stream, token) =>
                        {
                            await using var original = File.OpenRead(Path.Combine(_directory, file.Output));
                            await original.CopyToAsync(stream, token);
                        }, overwrite: true, cancellationToken: job.Token);
                        saved++;
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    { errors++; lastError = error.Message; }
                }
                if (generation == _generation) _status.Text = $"{saved} exported · {errors} failed" + (lastError is null ? "" : " · " + lastError);
            }
            catch (OperationCanceledException) { if (generation == _generation) _status.Text = "Export canceled"; }
            catch (Exception error) { if (generation == _generation) _status.Text = error.Message; }
            finally { _job = null; _export.Content = "Export"; _output.IsEnabled = true; }
        }

        public async ValueTask DisposeAsync()
        {
            _disposed = true; _read?.Cancel(); _job?.Cancel();
            await Task.WhenAll(_reads.ToArray()); await _exportTask;
            _details.Dispose(); await _contents.DisposeAsync();
        }
    }
}
