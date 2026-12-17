// SPDX-License-Identifier: 0BSD
using System.ComponentModel;
using System.Globalization;
using Windows.ApplicationModel.DataTransfer;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Tables;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record CatalogFixture(string Folder, string File, int FileTotal, int FolderTotal, int ExeTotal, CatalogEntry[] Rows);
    private sealed record CatalogEntry(string Id, string File, string Kind, int Size, string Path, bool Convertible,
        CatalogResource? Resource, byte[] Bytes);
    private sealed record CatalogResource(CatalogIdentifier Type, CatalogIdentifier Name, int LanguageId);
    private sealed record CatalogIdentifier(string? Name, int? Id)
    {
        public override string ToString() => Name ?? Id?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }
    private AssetContentView? _catalogContents;
    private CancellationTokenSource? _catalogExport;
    private Task _catalogWork = Task.CompletedTask;

    private Grid? _catalogTableHost;

    // A row can leave the filtered list without losing either its check or the original being inspected.
    private sealed class CatalogChoice(CatalogEntry entry, HashSet<string> checks, Action changed) : INotifyPropertyChanged
    {
        public CatalogEntry Entry => entry;
        public string Id => entry.Id;
        public string Kind => entry.Kind;
        public int SizeBytes => entry.Size;
        public string ByteCount => SizeBytes.ToString(CultureInfo.InvariantCulture);
        public string CheckName => "Check " + Id;
        public override string ToString() => Id;
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool Checked
        {
            get => checks.Contains(Id);
            set
            {
                if (value ? checks.Add(Id) : checks.Remove(Id))
                {
                    Refresh();
                    changed();
                }
            }
        }

        public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Checked)));
    }

    private static Grid CatalogHeader(CheckBox all)
    {
        var grid = new Grid { Style = StyleFor("MultitoolColumnHeaderGridStyle"), MinWidth = 448 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36), MinWidth = 36, MaxWidth = 36 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232), MinWidth = 120 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124), MinWidth = 80 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 76 });
        grid.Children.Add(all);
        void Header(int column, string caption, string property)
        {
            var button = new Button
            {
                Content = caption, Margin = new Thickness(4, 0, 4, 0),
                Style = StyleFor("MultitoolSortableColumnHeaderButtonStyle"),
                HorizontalContentAlignment = column == 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            AutomationProperties.SetAutomationId(button, "Catalog.Sort." + property);
            FileTableBehavior.SetSortProperty(button, property);
            Grid.SetColumn(button, column);
            grid.Children.Add(button);
        }
        Header(1, "Identity", nameof(CatalogChoice.Id));
        Header(2, "Kind", nameof(CatalogChoice.Kind));
        Header(3, "Bytes", nameof(CatalogChoice.SizeBytes));
        return grid;
    }

    private static async Task<bool> SaveOriginalAsync(string destination, string relativePath,
        ReadOnlyMemory<byte> bytes, bool overwrite, CancellationToken token)
    {
        string file = Path.GetFullPath(relativePath, destination);
        var prefix = Path.EndsInDirectorySeparator(destination) ? destination : destination + Path.DirectorySeparatorChar;
        if (!file.StartsWith(prefix,
                StringComparison.OrdinalIgnoreCase)) throw new IOException("Invalid output path.");
        if (File.Exists(file) && !overwrite) return false;
        var parent = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temporary = Path.Combine(parent.FullName, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                await stream.WriteAsync(bytes, token);
            }
            token.ThrowIfCancellationRequested();
            try { File.Move(temporary, file, overwrite); }
            catch (IOException) when (!overwrite && File.Exists(file)) { return false; }
        }
        finally { if (created) File.Delete(temporary); }
        return true;
    }

    private FrameworkElement OregonOverview()
    {
        var fixture = PrivateModel<CatalogFixture>("oregon-catalog");
        if (fixture is null) return MissingModel();
        var (header, bar) = SampleSource("Win95");
        var tabs = new DataTabHost();
        tabs.Initialize(_localization);
        var book = PrivateModel<GuideBook>("oregon-guidebook/index");
        var guide = book is { Pages.Length: > 0 } ? new GuidebookSample(this, tabs, book) : null;
        var dialogRecords = guide is null ? default : OregonRecords(book!, guide, tabs);
        var reports = ReportSample("oregon-catalog", tabs);
        header.SourceLabel = "The Oregon Trail";
        var workspace = BrowserWorkspace.CreateExploreWorkspace();
        workspace.HasInspector = false;
        workspace.InitialBrowserWidth = new GridLength(552);
        workspace.BrowserMinimumWidth = 240;
        workspace.BrowserHeader = Label("Catalog", "BodyStrongTextBlockStyle");
        workspace.Initialize(_localization, "Explore.Data", null, "Gallery.OregonCatalog");
        _workspaces.Add(workspace);
        var content = new AssetContentView();
        _catalogContents = content;
        content.Initialize(_localization, "Catalog.Contents", alignCommands: true);
        var identity = Label("", "BodyStrongTextBlockStyle");
        identity.TextWrapping = TextWrapping.Wrap;
        var copy = new Button { Content = "Copy ID" };
        var reveal = new Button { Content = "Show in catalog", Visibility = Visibility.Collapsed };
        var heading = new Grid { ColumnSpacing = 8 };
        heading.ColumnDefinitions.Add(new ColumnDefinition());
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(identity);
        Grid.SetColumn(copy, 1);
        heading.Children.Add(copy);
        workspace.PreviewContent = JobLayout(Column(heading, reveal), content, new Grid());
        var search = new TextBox { PlaceholderText = "Search catalog", MinWidth = 0 };
        AutomationProperties.SetName(search, "Search catalog");
        var all = new CheckBox { IsThreeState = true, MinWidth = 0 };
        AutomationProperties.SetName(all, "Check visible assets");
        var columns = CatalogHeader(all);
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.Single, Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            ItemContainerStyle = StyleFor("OregonCatalogItemStyle"),
            ItemTemplate = (DataTemplate)Application.Current.Resources["OregonCatalogRow"],
            Header = columns
        };
        ScrollViewer.SetHorizontalScrollMode(list, ScrollMode.Enabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        var host = new Grid { MinWidth = 0 };
        _catalogTableHost = host;
        host.Children.Add(list);
        FileTableBehavior.SetHeader(host, columns);
        FileTableBehavior.SetItemsView(host, list);
        FileTableBehavior.SetIsEnabled(host, true);
        var checks = new HashSet<string>(StringComparer.Ordinal);
        CatalogChoice[] source = [], visible = [];
        var empty = Label("No matching resources.", "ExploreMetadataStyle");
        empty.VerticalAlignment = VerticalAlignment.Top;
        empty.Margin = new Thickness(8, 54, 0, 0);
        host.Children.Add(empty);
        var metadata = new Expander
        {
            Header = "Metadata", HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        var count = Label("", "ExploreMetadataStyle");
        var result = Label("", "ExploreMetadataStyle");
        var clear = new Button { Content = "Clear checks" };
        var original = new Button { Content = "Extract original" };
        var batch = new Button { Content = "Extract checked" };
        var cancel = Command("Cancel", () => _catalogExport?.Cancel());
        var replace = new CheckBox { Content = "Replace existing files" };
        AutomationProperties.SetAutomationId(identity, "Catalog.Identity");
        AutomationProperties.SetAutomationId(copy, "Catalog.CopyId");
        AutomationProperties.SetAutomationId(reveal, "Catalog.Reveal");
        AutomationProperties.SetAutomationId(list, "Catalog.Entries");
        AutomationProperties.SetAutomationId(search, "Catalog.Search");
        AutomationProperties.SetAutomationId(count, "Catalog.Count");
        AutomationProperties.SetAutomationId(clear, "Catalog.Clear");
        AutomationProperties.SetAutomationId(metadata, "Catalog.Metadata");
        AutomationProperties.SetAutomationId(batch, "Catalog.ExtractChecked");
        AutomationProperties.SetAutomationId(original, "Catalog.ExtractOriginal");
        bool folder = false, rendering = false;
        string module = fixture.File;
        int sourceVersion = 0;
        CatalogEntry? focused = null;
        void Sync()
        {
            empty.Visibility = visible.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            identity.Text = focused?.Id ?? "Select a resource";
            copy.IsEnabled = focused is not null;
            reveal.Visibility = focused is not null && !visible.Any(r => ReferenceEquals(r.Entry, focused))
                ? Visibility.Visible : Visibility.Collapsed;
            var checkedVisible = visible.Count(r => checks.Contains(r.Id));
            all.IsChecked = checkedVisible == 0 ? false : checkedVisible == visible.Length ? true : null;
            all.IsEnabled = visible.Length != 0;
            clear.IsEnabled = checks.Count != 0;
            original.IsEnabled = focused is not null && _catalogExport is null;
            batch.IsEnabled = checks.Count > 0 && _catalogExport is null;
            cancel.Visibility = _catalogExport is null ? Visibility.Collapsed : Visibility.Visible;
            replace.IsEnabled = _catalogExport is null;
            int sample = folder ? fixture.Rows.Length : fixture.Rows.Count(r => r.File == module);
            int total = folder ? fixture.FolderTotal : module == fixture.File ? fixture.FileTotal : fixture.ExeTotal;
            count.Text = $"{visible.Length} visible · {checks.Count} checked · {sample} of {total:N0} source assets sampled";
        }
        async Task InspectAsync(CatalogEntry? row)
        {
            focused = row;
            var details = new StackPanel();
            if (row is not null)
            {
                void Field(string label, string value) => details.Children.Add(ExplorePropertyRow.Text(label, value));
                Field("Identity", row.Id); Field("File", row.File); Field("Kind", row.Kind);
                Field("Bytes", row.Size.ToString(CultureInfo.InvariantCulture)); Field("Convertible", row.Convertible ? "Yes" : "No");
                if (row.Resource is { } resource)
                {
                    Field("Resource type", resource.Type.ToString()); Field("Resource name", resource.Name.ToString());
                    Field("Language", $"0x{resource.LanguageId:X4}");
                }
            }
            metadata.Content = new ScrollViewer { MaxHeight = 210, Content = details };
            Sync();
            AssetContentReader? reader = null;
            if (row is not null)
            {
                var stream = new MemoryStream(row.Bytes, writable: false);
                reader = new AssetContentReader(_ => ValueTask.FromResult<Stream>(stream), stream,
                    new AssetReference("oregon-review", row.File, row.Id), row.Size, CancellationToken.None);
            }
            try { await content.SetReaderAsync(reader); }
            catch (OperationCanceledException) { }
            catch (Exception error) { if (focused == row) result.Text = error.Message; }
        }
        async Task ExportAsync(CatalogEntry[] items)
        {
            if (_catalogExport is not null || items.Length == 0) return;
            using var job = new CancellationTokenSource();
            _catalogExport = job;
            int version = sourceVersion;
            bool overwrite = replace.IsChecked == true;
            Sync();
            int saved = 0, skipped = 0;
            var errors = new List<string>();
            try
            {
                var destination = await _picker.PickFolderAsync();
                if (destination is null) return;
                foreach (var row in items)
                {
                    if (job.IsCancellationRequested) break;
                    try
                    {
                        if (!await SaveOriginalAsync(destination, row.Path, row.Bytes, overwrite, job.Token))
                        {
                            skipped++;
                            continue;
                        }
                        saved++;
                    }
                    catch (OperationCanceledException) when (job.IsCancellationRequested) { break; }
                    catch (Exception error) { errors.Add(row.Id + " · " + error.Message); }
                    if (sourceVersion == version) result.Text = $"Extracting {saved + skipped + errors.Count} of {items.Length}";
                    await Task.Yield();
                }
                if (sourceVersion != version) return;
                result.Text = $"{(job.IsCancellationRequested ? "Canceled" : "Finished")} · {saved} extracted · {skipped} skipped · {errors.Count} errors"
                    + (errors.Count == 0 ? "" : Environment.NewLine + string.Join(Environment.NewLine, errors));
            }
            catch (Exception error) { if (sourceVersion == version) result.Text = error.Message; }
            finally { _catalogExport = null; Sync(); }
        }
        void RestoreSelection()
        {
            rendering = true;
            list.SelectedItem = visible.FirstOrDefault(r => ReferenceEquals(r.Entry, focused));
            rendering = false;
        }

        void Draw()
        {
            var needle = search.Text.Trim();
            visible = source.Where(r => new[] { r.Id, r.Entry.File, r.Kind, r.ByteCount }
                .Any(value => value.Contains(needle, StringComparison.OrdinalIgnoreCase))).ToArray();
            FileTableBehavior.SetSource(host, visible);
            Sync();
        }

        FileTableBehavior.SetProjectionChangedHandler(host, RestoreSelection);
        list.SelectionChanged += async (_, _) =>
        {
            // Shared sorts and filters publish a new projection. Only explicit inspection replaces the preview.
            if (rendering || FileTableBehavior.GetIsUpdating(host) || list.SelectedItem is not CatalogChoice choice ||
                !visible.Contains(choice) || ReferenceEquals(choice.Entry, focused))
            {
                return;
            }
            await InspectAsync(choice.Entry);
        };
        reveal.Click += (_, _) =>
        {
            search.Text = "";
            if (list.SelectedItem is { } item)
            {
                list.ScrollIntoView(item);
            }
        };
        copy.Click += (_, _) =>
        {
            if (focused is null) { return; }
            try
            {
                var data = new DataPackage();
                data.SetText(focused.Id);
                Clipboard.SetContent(data);
                result.Text = "Identity copied.";
            }
            catch (Exception error) { result.Text = error.Message; }
        };
        clear.Click += (_, _) =>
        {
            checks.Clear();
            foreach (var row in source) { row.Refresh(); }
            Sync();
        };
        all.Click += (_, _) =>
        {
            bool enable = visible.Any(row => !checks.Contains(row.Id));
            foreach (var row in visible)
            {
                if (enable) { checks.Add(row.Id); } else { checks.Remove(row.Id); }
                row.Refresh();
            }
            Sync();
        };
        search.TextChanged += (_, _) => { if (!rendering) { Draw(); } };
        original.Click += async (_, _) => await (_catalogWork = ExportAsync(focused is null ? [] : [focused]));
        batch.Click += async (_, _) => await (_catalogWork = ExportAsync(fixture.Rows.Where(r => checks.Contains(r.Id)).ToArray()));
        var actions = new ResponsiveCommandPanel();
        actions.Children.Add(original);
        actions.Children.Add(batch);
        actions.Children.Add(cancel);
        var controls = Column(count, metadata, actions, replace, new ScrollViewer { Content = result, MaxHeight = 96 });
        var toolbar = new Grid { ColumnSpacing = 8 };
        toolbar.ColumnDefinitions.Add(new ColumnDefinition());
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.Children.Add(search);
        Grid.SetColumn(clear, 1);
        toolbar.Children.Add(clear);
        workspace.BrowserContent = JobLayout(toolbar, host, controls);
        void Open(bool useFolder, string? file = null)
        {
            sourceVersion++;
            _catalogExport?.Cancel();
            folder = useFolder;
            module = file ?? fixture.File;
            guide?.Open(folder);
            dialogRecords.Open?.Invoke(folder ? null : module);
            reports.Open(folder ? "oregon-folder" : module == fixture.File ? "oregon-file" : "oregon-exe");
            bar.SourcePath = folder ? fixture.Folder : module;
            rendering = true;
            checks.Clear();
            result.Text = "";
            search.Text = "";
            source = fixture.Rows.Where(r => folder || r.File == module)
                .OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase)
                .Select(r => new CatalogChoice(r, checks, Sync)).ToArray();
            rendering = false;
            _ = InspectAsync(source.FirstOrDefault()?.Entry);
            Draw();
        }
        var openFile = bar.AddCommand("Gallery.Toolbar.File", "Catalog.OpenFile", new SymbolIcon(Symbol.OpenFile));
        SampleSourceMenu(openFile, [(fixture.File, () => Open(false)), ("Oregon32.exe", () => Open(false, "Oregon32.exe"))]);
        bar.AddCommand("Gallery.Toolbar.Folder", "Catalog.OpenFolder", new SymbolIcon(Symbol.Folder), (_, _) => Open(true));
        bar.AddCommand("Gallery.Toolbar.Refresh", "Catalog.Reload", new SymbolIcon(Symbol.Refresh), (_, _) => Open(folder, module));
        List<DataTabSpec> available = [new("Overview", "Data.Tab.Overview", () => workspace)];
        if (guide is not null)
        {
            available.Add(new("Records", "Data.Tab.Records", () => dialogRecords.View));
            available.Add(new("Layouts", "Data.Tab.Layouts", () => guide.Create(false)));
            _openTrailPage = index =>
            {
                if (!folder) Open(true);
                guide.FromMap = true;
                tabs.TrySelect("Layouts");
                guide.SelectPage(index);
            };
        }
        available.Add(reports.Tab);
        tabs.SetTabs(available);
        tabs.TrySelect("Overview");
        Open(false);
        return WithToolbar(header, tabs);
    }
}
