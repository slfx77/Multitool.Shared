// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private AweScriptsPane? _aweScripts;
    private FrameworkElement AweScriptsSample()
    {
        var catalog = PrivateModel<AweScriptCatalog>("awe-scripts/catalog");
        if (catalog is null) return MissingModel();
        if (PrivateModel<AweScriptCatalog>("awe-scripts/catalog.additions") is { } installs)
            catalog = new AweScriptCatalog([.. catalog.Sources, .. installs.Sources], [.. catalog.Files, .. installs.Files]);
        _aweScripts = new AweScriptsPane(this, catalog);
        return _aweScripts.View;
    }

    private sealed record AweScriptCatalog(AweScriptSource[] Sources, AweScriptFile[] Files);
    private sealed record AweScriptSource(string Id, string Game, string Path, string Platform, string? Kind,
        string? DefaultFile, string[] Files, string[]? Failures, ScriptOutput? TsvAll, ScriptOutput? TsvDialogue, string? Message,
        bool HasActors = false);
    private sealed record ScriptOutput(string Name, string Path, long Size, string Sha256, string? AllName);
    private sealed record AweScriptFile(string Id, string Name, string DisplayName, string Path, string Kind,
        string Summary, string[] Search, string Model, string Bytes, long Size, Dictionary<string, ScriptOutput> Outputs);
    private sealed record AweScriptModel(AweScriptDoc Detail, string[] Columns, AweItem[] Rows);
    private sealed record AweItem(int Index, string[] Cells, string[] Search, AweScriptDoc Detail);
    private sealed record AweScriptDoc(string Title, string? Caption, AweSection[] Sections);
    private sealed record AweSection(string Title, AweField[] Fields, string? Body);
    private sealed record AweField(string Label, string Value, AweTarget? Target, AweField[]? Children);
    private sealed record AweTarget(string File, int Index);

    private sealed partial class AweScriptsPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly string _directory;
        private readonly Dictionary<string, AweScriptFile> _byId;
        private readonly BrowserWorkspace _workspace;
        private readonly ExplorePageHeader _header;
        private readonly SourceToolbar _bar;
        private readonly ListView _files = new() { SelectionMode = ListViewSelectionMode.Single };
        private readonly TextBox _fileQuery = new() { PlaceholderText = "Search files", MinWidth = 0 };
        private readonly TextBox _itemQuery = new() { PlaceholderText = "Search items", MinWidth = 0 };
        private readonly Button _types = new() { Content = "Filters" };
        private readonly Expander _failures = new() { Header = "Discovery issues", Visibility = Visibility.Collapsed };
        private readonly HashSet<string> _hidden = [];
        private readonly ScriptRows<AweItem> _rows = new();
        private readonly ItemTable _table = new();
        private readonly ItemTableBinding<AweItem> _items;
        private readonly TextBlock _itemTitle = Label("Items", "BodyStrongTextBlockStyle");
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly Button _back = new() { Content = "Back", IsEnabled = false };
        private readonly List<AweTarget> _history = [];
        private readonly AssetContentView _bytes = new();
        private readonly StructuredDetailsView _document = new() { UseSharedCatalog = true };
        private readonly RecordView _record = new();
        private readonly StackPanel _voice = new() { Spacing = 6 };
        private readonly SelectorBar _tabs = new();
        private readonly SelectorBarItem _detailsTab = new() { Text = "Details" }, _contentsTab = new() { Text = "Contents" },
            _exportTab = new() { Text = "Export" };
        private readonly Grid _detailGrid = new();
        private readonly FrameworkElement _exportPanel;
        private readonly Dictionary<string, string> _kinds = new()
        {
            ["level"] = "Level scripts",
            ["script-table"] = "Script tables",
            ["dialogue-table"] = "Dialogue tables",
            ["definition"] = "Entity definitions",
            ["script"] = "Generation-4 scripts"
        };
        private AweScriptSource _source;
        private AweScriptFile[] _admitted = [];
        private AweScriptFile? _file;
        private AweItem? _item;
        private AweScriptModel? _model;
        private readonly HashSet<Task> _pending = [];
        private CancellationTokenSource? _fileLife;
        private bool _updating, _active = true, _disposed, _bytesRequested;
        public FrameworkElement View { get; }

        public AweScriptsPane(ExploreGallery gallery, AweScriptCatalog catalog)
        {
            _gallery = gallery;
            _directory = Path.Combine(gallery._artwork!, "demo", "models", "awe-scripts");
            _source = catalog.Sources[0];
            _byId = catalog.Files.ToDictionary(f => f.Id);
            (_header, _bar) = gallery.SampleSource("PC");
            var folder = _bar.AddCommand("Gallery.Toolbar.Folder", "AweScripts.OpenFolder", new SymbolIcon(Symbol.Folder));
            SampleSourceMenu(folder, catalog.Sources.Where(s => s.Kind != "archive").Select(s => (s.Path, (Action)(() => OpenSource(s)))));
            _water = gallery.PrivateModel<AweArchiveData>("awe-archive/water");
            var archive = _bar.AddCommand("Gallery.AweScripts.Openarchive", "AweScripts.OpenArchive", new SymbolIcon(Symbol.Library));
            _cabinetIndex = Path.Combine(gallery._artwork!, "demo", "models", "awe-cabinet", "index.json.gz");
            var options = new List<(string, Action)>();
            if (_water != null) options.Add((_water.Path, () => OpenArchive(_water)));
            if (File.Exists(_cabinetIndex) && File.Exists(Path.Combine(gallery._artwork!, "demo", "models", "awe-folder-dialogue", "employee.json.gz")))
                options.Add((EmployeePath, () => Track(OpenEmployeeAsync())));
            archive.IsEnabled = options.Count > 0;
            SampleSourceMenu(archive, options);
            _bar.AddCommand("Gallery.AweScripts.Refresh", "AweScripts.Refresh", new SymbolIcon(Symbol.Refresh), (_, _) =>
            {
                if (_currentArchive != null) OpenArchive(_currentArchive);
                else OpenSource(_source);
            });
            _workspace = gallery.Workspace("AweScripts", "Files", "Inspector", .65, .98);
            _files.ItemTemplate = (DataTemplate)XamlReader.Load("""
                <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                    <StackPanel Padding="4,3">
                        <TextBlock Text="{Binding DisplayName}" TextTrimming="CharacterEllipsis" />
                        <TextBlock Text="{Binding Summary}" Style="{StaticResource CaptionTextBlockStyle}" TextWrapping="Wrap" Opacity=".72" />
                    </StackPanel>
                </DataTemplate>
                """);
            AutomationProperties.SetAutomationId(_files, "AweScripts.Files");
            AutomationProperties.SetAutomationId(_fileQuery, "AweScripts.FileSearch");
            AutomationProperties.SetAutomationId(_itemQuery, "AweScripts.ItemSearch");
            AutomationProperties.SetAutomationId(_table, "AweScripts.Items");
            AutomationProperties.SetAutomationId(_back, "AweScripts.Back");
            AutomationProperties.SetAutomationId(_status, "AweScripts.Status");
            _files.SelectionChanged += (_, _) =>
            {
                if (_updating || _files.SelectedItem is not AweScriptFile file) return;
                _history.Clear(); OpenFile(file, -1);
            };
            _fileQuery.TextChanged += (_, _) => FilterFiles();
            _workspace.BrowserContent = JobLayout(Alongside(_fileQuery, _types), _files, _failures);
            _workspace.PreviewHeader = Alongside(_itemTitle, _back);
            _workspace.PreviewContent = WithToolbar(_itemQuery, _table);
            _items = _table.Bind(Columns(["Index", "Text"]), _rows, new TableOptions(), gallery._localization,
                searchFields: row => row.Search);
            gallery._tables.Add(_table);
            _items.SelectionChanged += (_, row) => { if (!_updating && row is not null) SelectItem(row); };
            _itemQuery.TextChanged += (_, _) => _items.Projection.SetSearch(_itemQuery.Text);
            _back.Click += (_, _) =>
            {
                if (_history.Count == 0) return;
                var previous = _history[^1]; _history.RemoveAt(_history.Count - 1); Jump(previous, false);
            };
            _record.Initialize(gallery._localization);
            _record.LinkInvoked += (_, e) => { if (e.LinkTarget is AweTarget target) Jump(target, true); };
            _bytes.Initialize(gallery._localization, "AweScripts.Contents", alignCommands: true);
            _document.Visibility = _record.Visibility = Visibility.Collapsed;
            _detailGrid.RowDefinitions.Add(new RowDefinition());
            _detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _detailGrid.Children.Add(_document); _detailGrid.Children.Add(_record);
            Grid.SetRow(_voice, 1); _detailGrid.Children.Add(_voice);
            _exportPanel = BuildExportPanel();
            foreach (var tab in new[] { _detailsTab, _contentsTab, _exportTab })
            {
                AutomationProperties.SetAutomationId(tab, "AweScripts." + tab.Text + "Tab");
                _tabs.Items.Add(tab);
            }
            var pages = new Grid();
            pages.Children.Add(_detailGrid); pages.Children.Add(_bytes); pages.Children.Add(_exportPanel);
            _workspace.InspectorContent = WithToolbar(_tabs, pages);
            _tabs.SelectionChanged += (_, _) => Presentation();
            _workspace.InspectorPanel.CollapsedChanged += (_, _) => Presentation();
            _tabs.SelectedItem = _detailsTab;
            _folderView = JobLayout(new Grid(), _workspace, _status);
            InitializeFolderData();
            View = WithToolbar(_header, _pageHost);
            OpenSource(_source);
        }

        private static Grid Alongside(FrameworkElement first, FrameworkElement last)
        {
            var grid = new Grid { ColumnSpacing = 6 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(first); Grid.SetColumn(last, 1); grid.Children.Add(last);
            return grid;
        }

        private static TableColumn<AweItem>[] Columns(string[] names) => names.Select((name, i) =>
            new TableColumn<AweItem>("column" + i, "Gallery.AweScripts." + name.Replace(" ", ""), TableColumnKind.Text,
                row => (i == 0 || name is "Bytes" or "Fields") && int.TryParse(row.Cells[i], out var n) ? n : row.Cells[i])
            {
                Width = i == 0 ? 86 : i == 1 ? 160 : 112,
                MinWidth = 44,
                Text = row => row.Cells[i],
                ToolTip = row => row.Cells[i]
            }).ToArray();

        private void OpenSource(AweScriptSource source)
        {
            _job?.Cancel(); _voiceSave?.Cancel(); _exportStatus.Text = ""; _fileLife?.Cancel(); RetireVoice(); _history.Clear(); _hidden.Clear();
            _archiveRequest++;
            _currentArchive = null;
            _archiveDialogue?.Open(null);
            _inArchive = false;
            if (_archiveView is not null) _archiveView.Visibility = Visibility.Collapsed;

            _source = source; _file = null; _model = null; _item = null;
            _admitted = source.Files.Select(id => _byId[id]).ToArray();
            _header.SourceLabel = source.Game; _header.PlatformLabel = source.Platform; _bar.SourcePath = source.Path;
            _fileQuery.Text = _itemQuery.Text = "";
            _updating = true;
            try { _rows.Set([]); } finally { _updating = false; }
            _document.Clear(); _record.Show(null);
            var issues = source.Failures ?? [];
            _failures.Content = Label(string.Join(Environment.NewLine, issues));
            _failures.Visibility = issues.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _file = _admitted.FirstOrDefault(f => f.Id == source.DefaultFile) ?? _admitted.FirstOrDefault();
            SetFolderData(source);
            RebuildTypes(); FilterFiles();
            if (_file is { } first) { _file = null; OpenFile(first, -1); }
            else
            {
                _contentsTab.IsEnabled = false; _tabs.SelectedItem = _detailsTab; _back.IsEnabled = false;
                _status.Text = source.Message ?? "Open a game folder to browse its scripts."; Presentation();
                Track(_bytes.SetReaderAsync(null));
            }
        }

        private void RebuildTypes()
        {
            var menu = new MenuFlyout();
            foreach (var (key, name) in _kinds)
            {
                var count = _admitted.Count(f => f.Kind == key);
                var toggle = new ToggleMenuFlyoutItem { Text = $"{name} ({count})", IsChecked = !_hidden.Contains(key), IsEnabled = count > 0 };
                toggle.Click += (_, _) => { if (toggle.IsChecked) _hidden.Remove(key); else _hidden.Add(key); FilterFiles(); };
                menu.Items.Add(toggle);
            }
            _types.Flyout = menu;
        }

        private bool Matches(AweScriptFile f) => !_hidden.Contains(f.Kind) &&
            (string.IsNullOrWhiteSpace(_fileQuery.Text) || f.Search.Concat([f.DisplayName, f.Path, f.Summary]).Any(v =>
                v.Contains(_fileQuery.Text.Trim(), StringComparison.OrdinalIgnoreCase)));
        private void FilterFiles()
        {
            _updating = true;
            try
            {
                _files.ItemsSource = _admitted.Where(Matches).ToArray();
                _files.SelectedItem = _file is not null && Matches(_file) ? _file : null;
            }
            finally { _updating = false; }
        }

        private void Jump(AweTarget target, bool remember)
        {
            var file = _admitted.FirstOrDefault(f => f.Id == target.File);
            if (file is null) return;
            if (remember && _file is not null)
            {
                if (_history.Count == 128) _history.RemoveAt(0);
                _history.Add(new(_file.Id, _item?.Index ?? -1));
            }
            if (_hidden.Remove(file.Kind)) RebuildTypes();
            if (!Matches(file)) _fileQuery.Text = "";
            OpenFile(file, target.Index);
            _files.ScrollIntoView(file);
        }

        private void OpenFile(AweScriptFile file, int index)
        {
            if (_file == file && _model is not null) { Focus(index); return; }
            _fileLife?.Cancel(); _fileLife?.Dispose();
            _fileLife = new CancellationTokenSource(); var token = _fileLife.Token;
            _file = file; _model = null; _item = null; _manifest = null;
            _bytesRequested = false; _contentsTab.IsEnabled = true;
            RetireVoice(); _document.Clear(); _record.Show(null);
            _itemTitle.Text = file.Kind switch { "level" => "Objects", "definition" => "Properties", _ => "Lines" };
            FilterFiles();
            _status.Text = "Opening " + file.Name;
            _updating = true; try { _rows.Set([]); } finally { _updating = false; }
            Track(LoadFileAsync(file, index, token));
        }

        private async Task LoadFileAsync(AweScriptFile file, int index, CancellationToken token)
        {
            try
            {
                await _bytes.SetReaderAsync(null);
                token.ThrowIfCancellationRequested();
                using var stream = Packed(file.Model);
                var model = await JsonSerializer.DeserializeAsync<AweScriptModel>(stream, JsonSerializerOptions.Web, token)
                    ?? throw new InvalidDataException(file.Name);
                token.ThrowIfCancellationRequested();
                _model = model;
                _updating = true;
                try { _items.SetColumns(Columns(model.Columns)); _rows.Set(model.Rows); }
                finally { _updating = false; }
                Focus(index);
                _status.Text = $"{file.Name} · {model.Rows.Length:N0} {_itemTitle.Text.ToLowerInvariant()}";
                if (file.Kind == "dialogue-table")
                {
                    var evidence = Path.Combine(_directory, "audio", file.Id + ".json");
                    if (!File.Exists(evidence)) return;
                    using var source = File.OpenRead(evidence);
                    var manifest = await JsonSerializer.DeserializeAsync<VoiceManifest>(source, JsonSerializerOptions.Web, token);
                    token.ThrowIfCancellationRequested(); _manifest = manifest; ShowVoice();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { if (!token.IsCancellationRequested) _status.Text = e.Message; }
        }

        private Stream Packed(string relative)
        {
            var file = File.OpenRead(Path.Combine(_directory, relative));
            return relative.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
        }

        private void Focus(int index)
        {
            var row = _model?.Rows.FirstOrDefault(r => r.Index == index);
            if (row is not null && _items.Projection.IndexOfItem(row) < 0) _itemQuery.Text = "";
            _updating = true; try { _items.SelectedItem = row; } finally { _updating = false; }
            SelectItem(row);
        }

        private void SelectItem(AweItem? row)
        {
            _item = row; _back.IsEnabled = _history.Count != 0;
            var doc = row?.Detail ?? _model?.Detail;
            if (doc is null) return;
            var objectRecord = _file?.Kind == "level" && row is not null;
            _record.Visibility = objectRecord ? Visibility.Visible : Visibility.Collapsed;
            _document.Visibility = objectRecord ? Visibility.Collapsed : Visibility.Visible;
            if (objectRecord)
            {
                static RecordField Field(AweField f) => new(f.Label, f.Value)
                { LinkTarget = f.Target, Children = f.Children?.Select(Field).ToArray() ?? [] };
                _record.Show(new RecordDocument(doc.Title, doc.Caption, doc.Sections.Select(section =>
                {
                    var fields = section.Fields.Select(Field).ToList();
                    if (section.Body is { } body) fields.Add(new RecordField("", body));
                    return new RecordSection(section.Title, fields);
                }).ToArray()));
            }
            else
            {
                var links = doc.Sections.Where(s => s.Title is "Links" or "Referenced by").SelectMany(s => s.Fields).ToArray();
                var domain = new InspectionDomain(_source, 0, doc, this, "links", links.Length);
                DocumentReference Link(AweField f) => new(DocumentText.Raw(f.Value), f.Target is null ? null : new InspectionTarget(domain, Array.IndexOf(links, f)));
                static DocumentProperty Prop(AweField f) => new(DocumentText.Raw(f.Label), DocumentText.Raw(f.Value), f.Children?.Select(Prop));
                var sections = doc.Sections.Where(s => s.Title is not ("Links" or "Referenced by")).Select(s =>
                    new DocumentSection(DocumentText.Raw(s.Title), s.Fields.Select(Prop), s.Body is null ? null : [DocumentText.Raw(s.Body)]));
                _document.SetDocument(new StructuredDocument(domain, DocumentText.Raw(doc.Title),
                    caption: doc.Caption is null ? null : DocumentText.Raw(doc.Caption),
                    links: doc.Sections.Where(s => s.Title == "Links").SelectMany(s => s.Fields).Select(Link),
                    incoming: doc.Sections.Where(s => s.Title == "Referenced by").SelectMany(s => s.Fields).Select(Link),
                    sections: sections), target => { if (links[target.OccurrenceIndex].Target is { } dest) Jump(dest, true); });
            }
            Presentation();
        }

        public void SetActive(bool active) { _active = active; Presentation(); }
        private void Presentation()
        {
            if (_folderReports is null || _folderDialogue is null) return;
            _archiveDialogue?.SetActive(_active && _currentArchive?.Cabinet != null && _archiveView?.SelectedKey == "Dialogue");
            var folderActive = _active && !_inArchive;
            _folderReports.SetActive(folderActive && _folderTabs.SelectedKey == "Reports");
            _folderActors?.SetActive(folderActive && _folderTabs.SelectedKey == "Actors");
            _folderDialogue.SetActive(folderActive && _folderTabs.SelectedKey == "Dialogue");
            var visible = folderActive && _folderTabs.SelectedKey == "Records" && !_workspace.InspectorPanel.IsCollapsed;
            var contents = _tabs.SelectedItem == _contentsTab;
            _detailGrid.Visibility = _tabs.SelectedItem == _detailsTab ? Visibility.Visible : Visibility.Collapsed;
            _bytes.Visibility = contents ? Visibility.Visible : Visibility.Collapsed;
            _exportPanel.Visibility = _tabs.SelectedItem == _exportTab ? Visibility.Visible : Visibility.Collapsed;
            _document.SetPresentationActive(visible && _detailGrid.Visibility == Visibility.Visible);
            _bytes.SetPresentationActive(visible && contents);
            if (visible && contents && !_bytesRequested && _file is { } file && _fileLife is not null)
            {
                _bytesRequested = true;
                Track(OpenBytesAsync(file, _fileLife.Token));
            }
            ShowVoice(); SyncExport();
        }

        private async Task OpenBytesAsync(AweScriptFile file, CancellationToken token)
        {
            MemoryStream? memory = new();
            try
            {
                using var source = Packed(file.Bytes); await source.CopyToAsync(memory, token);
                token.ThrowIfCancellationRequested();
                if (memory.Length != file.Size) throw new InvalidDataException("The script size differs from the original.");
                memory.Position = 0; var owned = memory;
                var reader = new AssetContentReader(_ => ValueTask.FromResult<Stream>(owned), owned,
                    new AssetReference("awe-review", _source.Id, file.Path), file.Size, CancellationToken.None);
                memory = null; await _bytes.SetReaderAsync(reader);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { if (!token.IsCancellationRequested) { _bytesRequested = false; _status.Text = e.Message; } }
            finally { memory?.Dispose(); }
        }

        private void Track(Task task)
        {
            _pending.Add(task);
            _ = ObserveAsync();
            async Task ObserveAsync()
            {
                try { await task; }
                catch (Exception e) { if (!_disposed) _status.Text = e.Message; }
                finally { _pending.Remove(task); }
            }
        }

        public async ValueTask DisposeAsync()
        {
            _disposed = true; _fileLife?.Cancel(); _job?.Cancel(); _voiceSave?.Cancel(); RetireVoice();
            await Task.WhenAll(_pending.ToArray()); _fileLife?.Dispose();
            await _folderReports.DisposeAsync(); _folderDialogue.Dispose(); _archiveDialogue?.Dispose();
            if (_folderActors is not null) await _folderActors.DisposeAsync();
            _playerView.Dispose(); _document.Dispose(); await _bytes.DisposeAsync();
        }
    }
}
