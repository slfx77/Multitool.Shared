// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml.Markup;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Operations;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ArchiveFact(string Label, string Value);
    private sealed record ArchiveCount(string Label, long Value);
    private sealed record ArchiveGroup(string Title, ArchiveCount[] Rows);
    private sealed record AweArchiveFacts(ArchiveFact[] Facts, ArchiveGroup[] Groups);
    private sealed record AweArchiveEntry(string Id, string OriginalPath, string Kind, string ExportName, string Bytes,
        long Size, string Caption, AweScriptDoc Detail, int Member = -1, string ChunkType = "", bool Readable = true,
        bool Renamed = false);
    private sealed record AweArchiveData(string Name, string Path, AweArchiveFacts Overview, AweArchiveEntry[] Entries, CabinetCatalog? Cabinet = null, int DialogueCount = 0);

    private sealed class ArchiveChoice(AweArchiveEntry entry, HashSet<string> checks, Action update)
    {
        public AweArchiveEntry Entry => entry;
        public string Name => entry.OriginalPath;
        public string CheckLabel => "Check " + Name;
        public string CheckId => "AweArchive.Check." + entry.Id;
        public string Detail => $"{entry.Id} · {entry.Caption}";
        public override string ToString() => Name;
        public bool Checked
        {
            get => checks.Contains(entry.Id);
            set
            {
                if (value) checks.Add(entry.Id);
                else checks.Remove(entry.Id);
                update();
            }
        }
    }

    // The review stores each original member compressed. The same Shared operation used by AWE
    // owns destination planning, case checks, length verification and atomic publication.
    private sealed class ReviewArchiveSource(AweArchiveData archive, string directory, string? volume) : IAssetSource
    {
        public string Id => archive.Path;
        public string DisplayName => archive.Name;
        public StringComparer PathComparer => StringComparer.Ordinal;
        public AssetReference Reference(AweArchiveEntry record) => new(Id, record.OriginalPath, record.Id);

        public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(prefix) || entry.OriginalPath.StartsWith(prefix.TrimEnd('/') + "/", StringComparison.Ordinal))
                    yield return new AssetEntry(Reference(entry), entry.Size);
            }
        }

        public async ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = archive.Entries.FirstOrDefault(entry => Reference(entry) == reference)
                ?? throw new FileNotFoundException("Unknown archive member.", reference.Path);
            if (archive.Cabinet is { } cabinet && record.Bytes.Length == 0)
            {
                if (record.Member == cabinet.Sample)
                    return new GZipStream(File.OpenRead(Path.Combine(directory, "awe-cabinet", "sceneart-1026.omt.gz")), CompressionMode.Decompress);
                if (volume is null) throw new IOException("Choose the original data1.cab.");
                var data = await AweCabinetPane.ReadVolumeEntryAsync(volume, cabinet.Members[record.Member], cancellationToken);
                return new MemoryStream(data, writable: false);
            }
            var folder = archive.Cabinet is null ? "awe-archive" : "awe-scripts";
            return new GZipStream(File.OpenRead(Path.Combine(directory, folder, record.Bytes)), CompressionMode.Decompress);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed partial class AweScriptsPane
    {
        private readonly Grid _pageHost = new();
        private readonly FrameworkElement _folderView;
        private readonly AweArchiveData? _water;
        private DataTabHost? _archiveView;
        private bool _inArchive;
        private const string EmployeePath = "Employee of the Month / data1.cab";
        private readonly string _cabinetIndex;
        private readonly Dictionary<string, (DataTabHost Tabs, Action Reset)> _archivePages = [];
        private AweArchiveData? _currentArchive, _employee;
        private Action? _syncArchiveExport;
        private AweFolderDialogue? _archiveDialogue;
        private int _archiveRequest;

        private async Task OpenEmployeeAsync()
        {
            int request = ++_archiveRequest;
            if (_employee is null)
            {
                var tables = _byId.Values.Where(f => f.Id.StartsWith("employee-", StringComparison.Ordinal))
                    .ToDictionary(f => "dialogue/" + f.Path, StringComparer.OrdinalIgnoreCase);
                var archive = await Task.Run(() =>
                {
                    using var stream = new GZipStream(File.OpenRead(_cabinetIndex), CompressionMode.Decompress);
                    var catalog = JsonSerializer.Deserialize<CabinetCatalog>(stream, JsonSerializerOptions.Web)
                        ?? throw new InvalidDataException("Missing Employee of the Month cabinet.");
                    if (catalog.Members.Length != 1440 || catalog.Volume != "data1.cab")
                        throw new InvalidDataException("Unexpected Employee of the Month cabinet.");
                    var entries = catalog.Members.Select((m, i) =>
                    {
                        string key = $"records/{i:D8}";
                        string type = Path.GetExtension(m.Path).TrimStart('.').ToUpperInvariant();
                        if (type.Length == 0) type = "File";
                        var data = tables.GetValueOrDefault(m.Path);
                        static AweField Field(string label, string value) => new(label, value, null, null);
                        string size = $"{m.Size:N0} B";
                        var doc = new AweScriptDoc(m.Path, null, [new AweSection("Cabinet entry",
                        [
                            Field("Identity", key), Field("Volume", "1"), Field("Offset", $"{m.Offset:N0}"),
                            Field("Decoded bytes", $"{m.Size:N0}"), Field("Stored bytes", $"{m.Stored:N0}"),
                            Field("Compressed", m.Compressed ? "Yes" : "No"), Field("Export path", m.Path)
                        ], null)]);
                        // Match ArchiveCatalogEntry.CanRead, independently of whether the user supplied the CAB.
                        const int limit = 256 * 1024 * 1024;
                        bool readable = m.Offset >= 0 && m.Size is >= 0 and <= limit &&
                            (m.Compressed ? m.Stored : m.Size) is >= 0 and <= limit;
                        return new AweArchiveEntry(key, m.Path, type, m.Path, data?.Bytes ?? "", m.Size,
                            $"{type} · {size}", doc, i, Readable: readable);
                    }).ToArray();
                    // Counts from ScriptBrowserCatalog's recognition rules for this exact retail volume.
                    var overview = new AweArchiveFacts([new("Source", EmployeePath), new("Records", $"{entries.Length:N0}")],
                        [new("Tables", [new("Script tables", 170), new("Dialogue tables", 50)])]);
                    return new AweArchiveData("data1.cab", EmployeePath, overview, entries, catalog, 50);
                });
                if (_disposed || request != _archiveRequest) return;
                _employee = archive;
            }
            OpenArchive(_employee);
        }

        private void OpenArchive(AweArchiveData archive)
        {
            _archiveRequest++;
            _inArchive = true;
            _currentArchive = archive;
            _job?.Cancel(); _voiceSave?.Cancel(); _fileLife?.Cancel(); _history.Clear();
            RetireVoice(); _bytes.SetPresentationActive(false); _document.SetPresentationActive(false);
            _header.SourceLabel = ""; _header.PlatformLabel = ""; _bar.SourcePath = archive.Path;
            _folderTabs.Visibility = Visibility.Collapsed;
            _folderReports.Open([]); _folderDialogue.Open(null);
            _folderActors?.Open(null);
            _archiveDialogue?.SetActive(false);
            _archiveDialogue?.Open(null);
            if (_archiveView is not null) _archiveView.Visibility = Visibility.Collapsed;
            if (!_archivePages.TryGetValue(archive.Path, out var page))
            {
                page = BuildArchiveView(archive);
                _archivePages.Add(archive.Path, page);
                _pageHost.Children.Add(page.Tabs);
            }
            _archiveView = page.Tabs;
            _archiveView.Visibility = Visibility.Visible;
            page.Reset();
            _archiveView.TrySelect("Overview");
            if (archive.Cabinet is not null) _archiveDialogue!.Open(new DialogueScope("employee", true, "employee.json.gz"));
            Presentation();
        }

        private (DataTabHost Tabs, Action Reset) BuildArchiveView(AweArchiveData archive)
        {
            var overview = new OverviewSample(_gallery._localization);
            var kinds = archive.Entries.GroupBy(entry => entry.Kind).ToArray();
            var byType = new OverviewGroup(DocumentText.Raw("Records by type"),
                kinds.Select(group => new OverviewCount(DocumentText.Raw(group.Key), group.Count())).ToArray());
            overview.SetSource(archive.Overview.Facts.Select(f => new OverviewFact(DocumentText.Raw(f.Label), f.Value)).ToArray(),
                archive.Overview.Groups.Select(g => new OverviewGroup(DocumentText.Raw(g.Title),
                    g.Rows.Select(value => new OverviewCount(DocumentText.Raw(value.Label), value.Value)).ToArray())).Append(byType).ToArray());
            var records = _gallery.Workspace(archive.Cabinet is null ? "WaterRecords" : "CabinetRecords", "Records", "Properties", .82, null, false);
            var filter = new TextBox { PlaceholderText = "Search records", MinWidth = 0 };
            var types = new Button { Content = "Filters" };
            var list = new ListView
            {
                SelectionMode = ListViewSelectionMode.Single,
                ItemContainerStyle = StyleFor("ExploreLayoutEntryItemStyle"),
                ItemTemplate = (DataTemplate)XamlReader.Load("""
                    <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                        <Grid ColumnSpacing="4" Padding="6,4">
                            <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
                            <CheckBox MinWidth="26" IsChecked="{Binding Checked, Mode=TwoWay}"
                                      AutomationProperties.Name="{Binding CheckLabel}" AutomationProperties.AutomationId="{Binding CheckId}"/>
                            <StackPanel Grid.Column="1" Spacing="1">
                                <TextBlock Text="{Binding Name}" TextTrimming="CharacterEllipsis" ToolTipService.ToolTip="{Binding Name}"/>
                                <TextBlock Text="{Binding Detail}" Style="{StaticResource CaptionTextBlockStyle}" FontSize="11" Opacity=".72" TextWrapping="Wrap"/>
                            </StackPanel>
                        </Grid>
                    </DataTemplate>
                    """)
            };
            var properties = new StackPanel { Spacing = 3 };
            var status = Label("", "ExploreMetadataStyle");
            var checks = new HashSet<string>();
            var excluded = new HashSet<string>();
            var menu = new MenuFlyout();
            types.Flyout = menu;
            var reset = new MenuFlyoutItem { Text = "Clear filters" };
            var within = new ToggleMenuFlyoutItem { Text = "Within the original-read limit" };
            var conflicts = new ToggleMenuFlyoutItem { Text = "Export name conflicts" };
            var kindToggles = new List<ToggleMenuFlyoutItem>();
            menu.Items.Add(reset);
            menu.Items.Add(within);
            menu.Items.Add(conflicts);
            menu.Items.Add(new MenuFlyoutSeparator());
            var restore = new Button { Content = "Clear filters" };
            var empty = Column(Label("No matching records"), restore);
            empty.VerticalAlignment = VerticalAlignment.Top;
            var body = new Grid();
            body.Children.Add(list);
            body.Children.Add(empty);
            AweArchiveEntry? focused = null;
            AweArchiveEntry[] visible = [];
            bool updating = false;
            string? attached = null;
            bool attaching = false;
            var visibleButton = new Button { Content = "Select visible" };
            var clear = new Button { Content = "Clear selection" };
            var expand = new CheckBox
            {
                Content = "Expand OMT files when exporting",
                Visibility = archive.Cabinet is null ? Visibility.Collapsed : Visibility.Visible
            };
            var plan = Label("", "ExploreMetadataStyle");
            var attach = new Button { Content = "Attach data1.cab" };
            var output = new OutputFolderControl();
            output.Initialize(_gallery._localization, "AweArchive.Output");
            var save = new Button { Content = "Export selected", VerticalAlignment = VerticalAlignment.Bottom };
            var result = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(list, "AweArchive.Entries");
            AutomationProperties.SetAutomationId(status, "AweArchive.Status");
            AutomationProperties.SetAutomationId(filter, "AweArchive.Search");
            AutomationProperties.SetAutomationId(types, "AweArchive.Filters");
            AutomationProperties.SetAutomationId(restore, "AweArchive.ClearFilters");
            AutomationProperties.SetAutomationId(within, "AweArchive.WithinLimit");
            AutomationProperties.SetAutomationId(conflicts, "AweArchive.Conflicts");
            AutomationProperties.SetAutomationId(visibleButton, "AweArchive.SelectVisible");
            AutomationProperties.SetAutomationId(clear, "AweArchive.Clear");
            AutomationProperties.SetAutomationId(expand, "AweArchive.Expand");
            AutomationProperties.SetAutomationId(plan, "AweArchive.Plan");
            AutomationProperties.SetAutomationId(attach, "AweArchive.Attach");
            AutomationProperties.SetAutomationId(save, "AweArchive.Export");
            AutomationProperties.SetAutomationId(result, "AweArchive.Result");
            void Sync()
            {
                status.Text = $"{visible.Length} of {archive.Entries.Length} records visible · {checks.Count} selected for export";
                visibleButton.IsEnabled = visible.Length > 0;
                clear.IsEnabled = checks.Count > 0;
                var containers = 0;
                var files = checks.Count;
                var needsCabinet = false;
                if (archive.Cabinet is { } cabinet)
                {
                    foreach (var entry in archive.Entries.Where(e => checks.Contains(e.Id)))
                    {
                        needsCabinet |= attached is null && entry.Bytes.Length == 0 && entry.Member != cabinet.Sample;
                        if (cabinet.Members[entry.Member].Children is not { Length: > 0 } children) continue;
                        containers++;
                        if (expand.IsChecked == true) files += children.Length - 1;
                    }
                }
                plan.Text = containers == 0 ? "" : expand.IsChecked == true
                    ? $"{containers} OMT · {files:N0} files after expansion"
                    : $"{files:N0} original {(files == 1 ? "file" : "files")} · OMT kept intact";
                plan.Visibility = containers == 0 ? Visibility.Collapsed : Visibility.Visible;
                attach.Visibility = needsCabinet ? Visibility.Visible : Visibility.Collapsed;
                attach.IsEnabled = !attaching && _job is null;
                expand.IsEnabled = _job is null;
                output.IsEnabled = _job is null;
                save.IsEnabled = _job is not null || (checks.Count > 0 && !needsCabinet && !attaching);
                save.Content = _job is null ? "Export selected" : "Cancel";
            }
            void Details(AweArchiveEntry? entry)
            {
                focused = entry;
                properties.Children.Clear();
                var title = entry is null ? Label("Select a record to inspect its properties.")
                    : Label(entry.Detail.Title, "ExploreSectionHeadingStyle");
                AutomationProperties.SetAutomationId(title, "AweArchive.Inspected");
                properties.Children.Add(title);
                if (entry is null) return;
                foreach (var section in entry.Detail.Sections)
                {
                    properties.Children.Add(Label(section.Title, "BodyStrongTextBlockStyle"));
                    foreach (var f in section.Fields) properties.Children.Add(ExplorePropertyRow.Text(f.Label, f.Value));
                }
            }
            list.SelectionChanged += (_, _) =>
            {
                if (!updating) Details((list.SelectedItem as ArchiveChoice)?.Entry);
            };
            void Render()
            {
                if (updating) return;
                var needle = filter.Text.Trim();
                visible = archive.Entries.Where(e => !excluded.Contains(e.Kind) &&
                    (!within.IsChecked || e.Readable) && (!conflicts.IsChecked || e.Renamed) &&
                    new[] { e.OriginalPath, e.Id, e.Kind, e.ExportName, e.ChunkType }.Any(s =>
                        s.Contains(needle, StringComparison.OrdinalIgnoreCase))).ToArray();
                var active = excluded.Count + (within.IsChecked ? 1 : 0) + (conflicts.IsChecked ? 1 : 0);
                types.Content = active == 0 ? "Filters" : $"Filters ({active})";
                // Inspection follows the visible rows. Export checks belong to the entire archive.
                var rows = visible.Select(entry => new ArchiveChoice(entry, checks, Sync)).ToArray();
                var selected = rows.FirstOrDefault(row => row.Entry == focused);
                if (archive.Cabinet is null) selected ??= rows.FirstOrDefault();
                updating = true;
                list.ItemsSource = rows;
                list.SelectedItem = selected;
                updating = false;
                empty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                Details(selected?.Entry);
                Sync();
            }
            void SetScope(string? kind)
            {
                updating = true;
                excluded.Clear();
                within.IsChecked = conflicts.IsChecked = false;
                for (var i = 0; i < kinds.Length; i++)
                {
                    bool show = kind is null || kinds[i].Key == kind;
                    kindToggles[i].IsChecked = show;
                    if (!show) excluded.Add(kinds[i].Key);
                }
                filter.Text = "";
                updating = false;
                Render();
            }
            reset.Click += (_, _) => SetScope(null);
            restore.Click += (_, _) => SetScope(null);
            within.Click += (_, _) => Render();
            conflicts.Click += (_, _) => Render();
            foreach (var group in kinds)
            {
                var toggle = new ToggleMenuFlyoutItem { Text = $"{group.Key} ({group.Count()})", IsChecked = true };
                kindToggles.Add(toggle);
                menu.Items.Add(toggle);
                toggle.Click += (_, _) => { if (toggle.IsChecked) excluded.Remove(group.Key); else excluded.Add(group.Key); Render(); };
            }
            expand.Click += (_, _) => Sync();
            filter.TextChanged += (_, _) => Render();
            visibleButton.Click += (_, _) => { checks.UnionWith(visible.Select(e => e.Id)); Render(); };
            clear.Click += (_, _) => { checks.Clear(); Render(); };
            attach.Click += (_, _) => Track(AttachAsync());
            async Task AttachAsync()
            {
                if (archive.Cabinet is not { } cabinet || attaching || _job is not null) return;
                int request = _archiveRequest;
                bool Current() => !_disposed && request == _archiveRequest && _currentArchive == archive;
                attaching = true;
                Sync();
                try
                {
                    var volume = await _gallery._picker.PickFileAsync([".cab"]);
                    if (volume is null || !Current()) return;
                    if (new FileInfo(volume).Length != cabinet.VolumeBytes) throw new InvalidDataException("Unexpected cabinet size.");
                    await AweCabinetPane.ReadVolumeEntryAsync(volume, cabinet.Members[cabinet.Sample], CancellationToken.None);
                    if (!Current()) return;
                    attached = volume;
                    result.Text = "Attached data1.cab";
                }
                catch (Exception e) { if (Current()) result.Text = e.Message; }
                finally { if (Current()) { attaching = false; Sync(); } }
            }
            output.BrowseRequested += async (_, _) => { try { await output.PickAsync(() => _gallery._picker.PickFolderAsync(), () => _currentArchive == archive && !_disposed); } catch (Exception e) { result.Text = e.Message; } };
            save.Click += (_, _) => { if (_job is not null) { _job.Cancel(); return; } Track(ExportAsync()); };
            async Task ExportAsync()
            {
                var selected = archive.Entries.Where(e => checks.Contains(e.Id)).ToArray();
                if (selected.Length == 0) return;
                using var owner = _job = new CancellationTokenSource();
                try
                {
                    var volume = attached;
                    bool expandOmt = expand.IsChecked == true;
                    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    Sync();
                    var folder = await output.CaptureAsync(() => _gallery._picker.PickFolderAsync(), () => _inArchive && !owner.IsCancellationRequested);
                    if (folder is null) return;
                    Sync();
                    var saved = 0;
                    var failed = 0;
                    await using var source = new ReviewArchiveSource(archive,
                        Path.Combine(_gallery._artwork!, "demo", "models"), volume);
                    var exporter = new OriginalAssetExportOperation();
                    foreach (var entry in selected)
                    {
                        owner.Token.ThrowIfCancellationRequested();
                        try
                        {
                            if (expandOmt && archive.Cabinet is { } cabinet &&
                                cabinet.Members[entry.Member] is { Children: { Length: > 0 } children } member)
                            {
                                var bytes = new byte[member.Size];
                                await using var input = await source.OpenReadAsync(source.Reference(entry), owner.Token);
                                await input.ReadExactlyAsync(bytes, owner.Token);
                                for (var i = 0; i < children.Length; i++)
                                {
                                    owner.Token.ThrowIfCancellationRequested();
                                    var row = AweCabinetPane.ChildRecord(member, entry.Member, i);
                                    var path = AweCabinetPane.OutputPath(member, row, used, false);
                                    if (await SaveOriginalAsync(folder, path, bytes.AsMemory(row.Offset, row.Size), false, owner.Token))
                                        saved++;
                                    else
                                        failed++;
                                }
                            }
                            else
                            {
                                var request = new OriginalAssetExportRequest(source, source.Reference(entry),
                                    entry.Size, entry.ExportName, folder);
                                await exporter.ExecuteAsync(request, owner.Token);
                                saved++;
                            }
                        }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
                        {
                            failed++;
                        }
                        result.Text = $"{saved} exported · {failed} failed";
                    }
                }
                catch (OperationCanceledException) { result.Text = "Canceled"; }
                catch (Exception e) { result.Text = e.Message; }
                finally { _job = null; SyncExport(); }
            }
            var selection = new ResponsiveCommandPanel();
            selection.Children.Add(visibleButton);
            selection.Children.Add(clear);
            var expansion = new ResponsiveCommandPanel { Visibility = expand.Visibility };
            expansion.Children.Add(expand);
            plan.Margin = new Thickness(0, 7, 0, 0);
            expansion.Children.Add(plan);
            var destination = Alongside(output, save);
            destination.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            destination.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            destination.SizeChanged += (_, args) =>
            {
                bool stacked = args.NewSize.Width < 340;
                Grid.SetColumnSpan(output, stacked ? 2 : 1);
                Grid.SetColumn(save, stacked ? 0 : 1);
                Grid.SetRow(save, stacked ? 1 : 0);
                destination.RowSpacing = stacked ? 6 : 0;
            };
            records.BrowserContent = JobLayout(Alongside(filter, types), body, Column(selection, status));
            records.PreviewHeader = Label("Properties", "BodyStrongTextBlockStyle");
            records.PreviewContent = JobLayout(new Grid(), Scroll(properties), Column(expansion, attach, destination, result));
            var tabs = new DataTabHost(); tabs.Initialize(_gallery._localization);
            var pages = new List<DataTabSpec>
            {
                new("Overview", "Data.Tab.Overview", () => overview.View),
                new("Records", "Data.Tab.Records", () => records)
            };
            if (archive.DialogueCount > 0)
            {
                _archiveDialogue = new AweFolderDialogue(_gallery, () => { }, archive);
                pages.Add(new("Dialogue", "Data.Tab.Dialogue", () => _archiveDialogue.View));
            }
            var browse = new MenuFlyout();
            void AddChoice(string title, string? kind)
            {
                var item = new MenuFlyoutItem { Text = title };
                item.Click += (_, _) =>
                {
                    focused = null;
                    SetScope(kind);
                    tabs.TrySelect("Records");
                };
                browse.Items.Add(item);
            }
            AddChoice($"All records ({archive.Entries.Length:N0})", null);
            foreach (var kind in kinds)
            {
                AddChoice($"{kind.Key} ({kind.Count():N0})", kind.Key);
            }
            overview.AddRecordMenu(browse);
            tabs.SetTabs(pages);
            tabs.SelectionChanged += (_, _) => Presentation();
            void Reset()
            {
                overview.Reset();
                _syncArchiveExport = Sync;
                checks.Clear();
                focused = null;
                attached = null;
                attaching = false;
                expand.IsChecked = false;
                result.Text = "";
                SetScope(null);
            }
            return (tabs, Reset);
        }
    }
}
