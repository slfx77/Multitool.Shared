// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Embedded, fictional examples shared with the web review. No corpus or installed app is required.
    private sealed record DocumentEntry(string Id, string Name, string Type, string Size, string[] Modes, string Title);
    private sealed record DocumentBook(string Folder, DocumentEntry[] Files, DocumentEntry[] Inside, string[][] Stops,
        string[] Chapters, string[] Prose, string[] Profiles, Dictionary<string, string[][]> Sections, string Art);
    private static readonly Lazy<DocumentBook> DocumentData = new(() => Read<DocumentBook>("DocumentArchive"));
    private static readonly string[] DocumentOrigins = ["Classic Mac", "Windows", "Unix", "Unknown"];
    private readonly NavigationViewItem _documentFiles = new(), _documentWiki = new();
    private string _documentSource = "folder";
    private int _documentOrigin;
    private bool _documentDiagnostics;
    private Action? _refreshDocumentInspector, _documentPause;
    private Action<string, DocumentEntry?>? _openDocument;

    private void DocumentSourceCommands(SourceToolbar bar, string page, Action reload)
    {
        var book = DocumentData.Value;
        void Browse(string source, DocumentEntry? entry = null)
        {
            if (!ReferenceEquals(_shell.Navigation.SelectedItem, _documentFiles)) { _shell.Navigation.SelectedItem = _documentFiles; }
            _openDocument?.Invoke(source, entry);
        }
        var file = bar.AddCommand("Gallery.Toolbar.File", page + ".OpenFile", new SymbolIcon(Symbol.OpenFile));
        SampleSourceMenu(file, book.Files.Select(entry => (entry.Name, (Action)(() => Browse("single", entry)))));
        var folder = bar.AddCommand("Gallery.Toolbar.Folder", page + ".OpenFolder", new SymbolIcon(Symbol.Folder));
        SampleSourceMenu(folder, [(book.Folder, () => Browse("folder")), ("Timetables.zip", () => Browse("box"))]);
        bar.AddCommand("Source.Reload", page + ".Refresh", new SymbolIcon(Symbol.Refresh), (_, _) => reload());
    }

    private static T DocId<T>(T element, string id) where T : FrameworkElement
    {
        AutomationProperties.SetAutomationId(element, "Documents." + id);
        return element;
    }

    private static ResponsiveSelectorBar DocumentTabs(string prefix, string[] labels, int selected, Action<int> select)
    {
        var tabs = new ResponsiveSelectorBar();
        foreach (var name in labels)
        {
            tabs.Items.Add(DocId(new SelectorBarItem { Text = name, Style = StyleFor("ExploreInlineTabStyle") }, prefix + "." + name));
        }
        tabs.SelectedItem = tabs.Items[selected];
        tabs.SelectionChanged += (_, _) =>
        {
            int i = tabs.SelectedItem is { } item ? tabs.Items.IndexOf(item) : -1;
            if (i >= 0 && i != selected)
            {
                selected = i;
                select(i);
            }
        };
        return tabs;
    }

    private static Grid DocumentBar(FrameworkElement commands, FrameworkElement body)
    {
        var host = WithToolbar(commands, body);
        host.RowSpacing = 0;
        return host;
    }

    private StackPanel DocumentSettings()
    {
        var folder = Label("No folder selected", "ExploreMetadataStyle");
        var clear = DocId(Command("Clear", () => folder.Text = "No folder selected"), "Settings.MacFonts.Clear");
        clear.IsEnabled = false;
        clear.Click += (_, _) => clear.IsEnabled = false;
        var choose = DocId(Command("Choose folder", () =>
        {
            folder.Text = "Archive / Fonts";
            clear.IsEnabled = true;
        }), "Settings.MacFonts.Choose");
        var origin = Options("Documents.Settings.DefaultOrigin", "Default text origin", DocumentOrigins);
        var check = DocId(ToolCheck("Show diagnostics", false), "Settings.Developer");
        check.Click += (_, _) =>
        {
            _documentDiagnostics = check.IsChecked == true;
            _refreshDocumentInspector?.Invoke();
        };
        static Grid Preference(string title, string description, FrameworkElement value)
        {
            var hint = Label(description, "ExploreMetadataStyle");
            hint.TextWrapping = TextWrapping.Wrap;
            var labels = new StackPanel { Spacing = 2, Children = { Label(title, "BodyStrongTextBlockStyle"), hint } };
            var row = PreferenceRow(labels, value, 620);
            row.Margin = new Thickness(0, 6, 0, 6);
            return row;
        }
        origin.MaxWidth = 210;
        origin.MinWidth = 156;
        folder.VerticalAlignment = VerticalAlignment.Center;
        return Column(
            Preference("Classic Mac fonts", "Use these fonts when previewing fixed pages.", ToolBar(folder, choose, clear)),
            Preference("Default text origin", "Applies the next time the application opens.", origin),
            Preference("Developer diagnostics", "Show file diagnostics in the inspector.", check));
    }

    private FrameworkElement DocumentFiles()
    {
        var sample = DocumentData.Value;
        var (header, bar) = SampleSource(DocumentOrigins[_documentOrigin]);
        var view = Workspace("Documents", "Files", "Details", .43, .45);
        var file = sample.Files[0];
        var all = sample.Files;
        DocumentEntry[] visible = [];
        var checks = new HashSet<string>();
        bool tiles = false, changing = false;
        int mode = 0, inspector = 0, page = 0, zoom = 0;
        var notice = Label("", "ExploreMetadataStyle");
        var origin = Options("Documents.Source.Origin", "Text origin", DocumentOrigins);
        origin.SelectedIndex = _documentOrigin;
        var up = DocId(new Button { Content = "↑" }, "Source.Up");
        AutomationProperties.SetName(up, "Up one level");
        var path = new Button { Content = sample.Folder };
        var crumb = Label("", "ExploreMetadataStyle");
        var context = new Grid { ColumnSpacing = 8, Margin = new Thickness(14, 4, 14, 4) };
        context.ColumnDefinitions.Add(new ColumnDefinition());
        context.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        context.Children.Add(ToolBar(up, path, crumb));
        var originPicker = ToolBar(Label("Text origin"), origin);
        Grid.SetColumn(originPicker, 1);
        context.Children.Add(originPicker);
        context.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 530;
            if (narrow && context.RowDefinitions.Count == 0)
            {
                context.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                context.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            Grid.SetColumnSpan((FrameworkElement)context.Children[0], narrow ? 2 : 1);
            Grid.SetColumn(originPicker, narrow ? 0 : 1);
            Grid.SetRow(originPicker, narrow ? 1 : 0);
        };
        var search = DocId(new TextBox { PlaceholderText = "Find a file" }, "Files.Search");
        AutomationProperties.SetName(search, "Find a file");
        var types = Options("Documents.Files.Types", "File type", ["All types"]);
        var items = new Grid { RowSpacing = 4, ColumnSpacing = 5 };
        var scroller = Scroll(items);
        var count = DocId(Label("", "ExploreMetadataStyle"), "Files.Count");
        var select = DocId(new Button { Content = "Select visible" }, "Files.SelectVisible");
        var clear = DocId(new Button { Content = "Clear" }, "Files.Clear");
        var review = new CheckedOutputReview("Documents.Export.Review", "Convert selected",
            Label("Based on the detected file types.", "ExploreMetadataStyle"));
        up.Click += (_, _) => Open("folder", _documentSource == "box" ? sample.Files[^1] : file);
        path.Click += (_, _) => Open("folder");
        select.Click += (_, _) =>
        {
            foreach (var row in visible) { checks.Add(row.Id); }
            ListFiles();
        };
        clear.Click += (_, _) => { checks.Clear(); ListFiles(); };
        var switcher = DocumentTabs("Files", ["Details", "Thumbnails"], 0, i => { tiles = i == 1; ListFiles(); });
        var browser = DocumentBar(Column(search, types, switcher), scroller);
        browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var footer = Column(ToolBar(select, clear), count);
        Grid.SetRow(footer, 2);
        browser.Children.Add(footer);
        view.BrowserContent = browser;
        _openDocument = Open;
        DocumentSourceCommands(bar, "Documents.Source", () => { ListFiles(); Draw(); });
        search.TextChanged += (_, _) => { if (!changing) { ListFiles(); } };
        types.SelectionChanged += (_, _) => { if (!changing) { ListFiles(); } };
        origin.SelectionChanged += (_, _) =>
        {
            if (origin.SelectedIndex < 0) { return; }
            _documentOrigin = origin.SelectedIndex;
            header.PlatformLabel = DocumentOrigins[_documentOrigin];
            Draw();
        };
        scroller.SizeChanged += (_, e) =>
        {
            if (tiles && (int)(e.NewSize.Width / 112) != (int)(e.PreviousSize.Width / 112)) { ListFiles(); }
        };
        _refreshDocumentInspector = Inspect;
        Open("folder");
        return DocId(DocumentBar(header, DocumentBar(context, view)), "Files");

        void Open(string source, DocumentEntry? selected = null)
        {
            _documentSource = source;
            all = source switch { "box" => sample.Inside, "single" => [selected!], _ => sample.Files };
            _documentWiki.Visibility = source == "folder" && _application == PreviewApp.Document ? Visibility.Visible : Visibility.Collapsed;
            checks.Clear();
            changing = true;
            types.ItemsSource = all.Select(x => x.Type).Distinct().Prepend("All types").ToArray();
            types.SelectedIndex = 0;
            search.Text = "";
            changing = false;
            inspector = 0;
            up.IsEnabled = source != "folder";
            crumb.Text = source == "box" ? " / Timetables.zip" : "";
            bar.SourcePath = source == "single" ? all[0].Name : sample.Folder + crumb.Text;
            header.SourceLabel = source switch { "folder" => "Document folder", "box" => "ZIP archive", _ => all[0].Type };
            file = selected ?? all[0];
            page = zoom = mode = 0;
            ListFiles();
            Draw();
        }

        void Select(DocumentEntry entry)
        {
            file = entry;
            page = zoom = mode = 0;
            // Keep the original pointer target alive across both clicks on an archive.
            for (int i = 0; i < visible.Length; i++)
            {
                if (items.Children[i] is Grid card && card.Children[0] is Button button)
                {
                    HighlightDocument(button, tiles, visible[i] == entry);
                }
            }
            Draw();
        }

        void ListFiles()
        {
            visible = all.Where(row => row.Name.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (types.SelectedIndex <= 0 || row.Type == types.SelectedItem?.ToString())).ToArray();
            items.Children.Clear();
            items.RowDefinitions.Clear();
            items.ColumnDefinitions.Clear();
            int columns = tiles ? Math.Clamp((int)(scroller.ActualWidth / 112), 1, 6) : 1;
            for (int i = 0; i < columns; i++) { items.ColumnDefinitions.Add(new ColumnDefinition()); }
            if (visible.Length == 0) { items.Children.Add(Label("No files match this filter.", "ExploreMetadataStyle")); }
            for (int i = 0; i < visible.Length; i++)
            {
                if (i % columns == 0) { items.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
                var entry = visible[i];
                var card = DocumentItem(entry, tiles, file == entry, checks.Contains(entry.Id),
                    () => Select(entry), () => Open("box"), on =>
                    {
                        if (on) { checks.Add(entry.Id); } else { checks.Remove(entry.Id); }
                        Sync();
                    });
                Grid.SetRow(card, i / columns);
                Grid.SetColumn(card, i % columns);
                items.Children.Add(card);
            }
            Sync();
        }

        void Sync()
        {
            count.Text = $"{visible.Length} visible · {checks.Count} checked";
            select.IsEnabled = visible.Any(row => !checks.Contains(row.Id));
            clear.IsEnabled = checks.Count > 0;
            if (inspector == 1) { Inspect(); }
        }

        void Draw()
        {
            _documentPause?.Invoke();
            _documentPause = null;
            var title = DocId(Label(file.Name, "ExploreSectionHeadingStyle"), "Viewer.Title");
            view.PreviewHeader = file.Id == "box" ? ToolBar(title, Command("Open as folder", () => Open("box"))) : title;
            var tabs = DocumentTabs("Viewer.View", file.Modes, mode, i => { mode = i; Draw(); });
            var body = DocumentPreview(file, file.Modes[mode], page, zoom, (p, z) =>
            {
                page = p; zoom = z; Draw();
            }, () =>
            {
                if (_documentSource != "folder") { Open("folder"); }
                _shell.Navigation.SelectedItem = _documentWiki;
            });
            view.PreviewContent = DocumentBar(tabs, body);
            Inspect();
        }

        void Inspect()
        {
            string[] labels = _documentDiagnostics ? ["Details", "Export", "Diagnostics"] : ["Details", "Export"];
            if (inspector >= labels.Length) { inspector = 0; }
            view.InspectorHeader = DocumentTabs("Inspector", labels, inspector, i => { inspector = i; Inspect(); });
            // Retire the previous tree before moving retained review controls.
            if (view.InspectorContent is ScrollViewer { Content: StackPanel old }) { old.Children.Clear(); }
            var detail = new StackPanel { Spacing = 8 };
            void Heading(string text) => detail.Children.Add(Label(text, "BodyStrongTextBlockStyle"));
            void Field(string name, string value) => detail.Children.Add(ExplorePropertyRow.Text(name, value));
            if (inspector == 0)
            {
                Heading("File");
                Field("Name", file.Name); Field("Format", file.Type); Field("Size", file.Size);
                Heading("Contents");
                Field("Title", file.Title); Field("Origin", DocumentOrigins[_documentOrigin]);
                if (file.Type == "PDF") { Field("Pages", "3"); Field("Images", "1"); Field("Page size", "Letter"); }
                Heading("Available views");
                foreach (string name in file.Modes)
                {
                    detail.Children.Add(Command(name, () => { mode = Array.IndexOf(file.Modes, name); Draw(); }));
                }
            }
            else if (inspector == 2)
            {
                Heading("Diagnostics");
                Field("Source", file.Name); Field("Text origin", DocumentOrigins[_documentOrigin]);
                detail.Children.Add(Label("Example metadata only.", "ExploreMetadataStyle"));
            }
            else
            {
                Heading(file.Name);
                notice.Text = "";
                void Preview(string caption, bool enabled = true)
                {
                    var button = Command(caption, () => notice.Text = caption + " · Preview only");
                    button.IsEnabled = enabled;
                    button.HorizontalAlignment = HorizontalAlignment.Stretch;
                    detail.Children.Add(button);
                }
                foreach (string caption in DocumentActions(file.Type)) { Preview(caption); }
                Preview("Save original");
                var plan = all.Where(e => checks.Contains(e.Id)).Select(DocumentOutput).ToArray();
                review.Show(plan, checks.Count - visible.Count(e => checks.Contains(e.Id)), true);
                detail.Children.Add(review.Panel);
                Heading("Listed files");
                Preview($"Convert listed ({visible.Length})", visible.Length > 0);
                Preview($"Save listed ({visible.Length})", visible.Length > 0);
                detail.Children.Add(notice);
            }
            view.InspectorContent = Scroll(detail);
        }
    }
}
