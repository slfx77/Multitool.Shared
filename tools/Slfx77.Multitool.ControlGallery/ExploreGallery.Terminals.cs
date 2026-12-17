// SPDX-License-Identifier: 0BSD
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record TerminalMenu(string Text, string Result, int Conditions, string? Note, string? Terminal, int? Action);
    private sealed record TerminalPlacement(string Id, string? Cell, string Name);
    private sealed record TerminalNote(string Id, string Name, string Editor, int Kind, string Text, string? Topic, string? Sound);
    private sealed record TerminalDocument(string Id, string Name, string Editor, string Welcome, int Level, int Flags,
        int Server, string Address, TerminalMenu[] Items, TerminalPlacement[] Placements)
    {
        public string Title => string.IsNullOrWhiteSpace(Name) ? Id : Name;
        public string Difficulty => Level switch
        {
            0 => "Very Easy", 1 => "Easy", 2 => "Average", 3 => "Hard", 4 => "Very Hard", _ => "Requires Key"
        };
    }

    private sealed record TerminalSource(string Game, string File, TerminalDocument[] Terminals, Dictionary<string, TerminalNote> Notes);
    private Dictionary<string, TerminalSource>? _terminalData;
    private Dictionary<string, TerminalSource>? TerminalSources =>
        _terminalData ??= PrivateModel<Dictionary<string, TerminalSource>>("fallout-terminals");
    private Action<string>? _openTerminalRecord;
    private Action<string, int>? _openTerminal;
    private TerminalSource? _layoutSource;
    private bool _showingFallout3, _terminalFolder;
    private Action<int>? _chooseTerminalSource;

    private bool TerminalPicker(FrameworkElement anchor, bool folder, Func<Task> browse)
    {
        if (_explore.SelectedView != "data" || (!_booksActive && _tabs.SelectedKey is not ("Layouts" or "Records"))) return false;
        var picker = new MenuFlyout();
        if (folder && _artwork is not null && File.Exists(Path.Combine(_artwork, "demo", "models", BookModel + ".json")))
        {
            var books = new MenuFlyoutItem { Text = BookFolder };
            books.Click += (_, _) =>
            {
                if (_openingBooks.IsCompleted) _openingBooks = OpenBooksAsync();
            };
            picker.Items.Add(books);
        }
        AddTravelsSources(picker, folder);
        int[] terminals = TerminalSources is null ? [] : [0, 1];
        foreach (int index in terminals)
        {
            var item = new MenuFlyoutItem { Text = folder
                ? index == 0 ? "Fallout New Vegas/Data" : "Fallout 3/Data"
                : index == 0 ? "FalloutNV.esm" : "Fallout3.esm" };
            item.Click += (_, _) =>
            {
                RestoreDataTabs();
                _tabs.TrySelect("Layouts");
                _chooseTerminalSource?.Invoke(index);
                _terminalFolder = folder;
                UpdateTerminalHeader();
            };
            picker.Items.Add(item);
        }
        if (picker.Items.Count == 0) return false;
        var other = new MenuFlyoutItem { Text = folder ? "Browse for folder…" : "Browse for file…" };
        other.Click += async (_, _) => { RestoreDataTabs(); await browse(); };
        picker.Items.Add(other);
        picker.ShowAt(anchor);
        return true;
    }

    private void UpdateTerminalHeader()
    {
        bool inData = _explore.SelectedView == "data";
        if (inData && _travelsActive)
        {
            _header.SourceLabel = "The Elder Scrolls Travels: " + _travels!.Game.Name;
            _header.PlatformLabel = "J2ME";
            _header.Toolbar!.SourcePath = _travels.Source;
            if (_orderCommand is not null)
            {
                _orderCommand.IsEnabled = false;
            }
            return;
        }
        if (_travelsActive && _orderCommand is not null)
        {
            _orderCommand.IsEnabled = true;
        }
        if (UpdateDialogueHeader(inData)) return;
        if (inData && _booksActive)
        {
            _header.SourceLabel = "The Elder Scrolls II: Daggerfall";
            _header.PlatformLabel = "PC";
            _header.Toolbar!.SourcePath = BookFolder;
            if (_orderCommand is not null) _orderCommand.IsEnabled = false;
            return;
        }
        if (_booksActive && _orderCommand is not null) _orderCommand.IsEnabled = true;
        bool layouts = inData && _tabs.SelectedKey == "Layouts" && _layoutSource is not null;
        bool fallout3 = layouts && _layoutSource?.File == "Fallout3.esm";
        if (inData && (layouts || _showingFallout3 || _terminalFolder))
        {
            _header.SourceLabel = fallout3 ? _layoutSource!.Game : Game;
            _header.Toolbar!.SourcePath = layouts && _terminalFolder
                ? fallout3 ? "Fallout 3/Data" : "Fallout New Vegas/Data"
                : fallout3 ? _layoutSource!.File : "FalloutNV.esm";
        }
        if ((fallout3 || _showingFallout3) && _orderCommand is not null) _orderCommand.IsEnabled = !fallout3;
        _showingFallout3 = fallout3;
        if (!layouts) _terminalFolder = false;
    }

    private static string MenuTitle(TerminalMenu item) =>
        string.IsNullOrWhiteSpace(item.Text) ? "Untitled entry" : item.Text;

    private static Row TerminalRow(TerminalDocument doc) => new(
        [doc.Title, doc.Welcome, doc.Items.Length.ToString(), doc.Difficulty, doc.Id],
        doc.Title, $"Terminal · {doc.Items.Length} menu items",
        [
            ["Welcome text", doc.Welcome], ["Hacking", doc.Difficulty],
            .. doc.Items.Select((item, i) => new[] { (i + 1).ToString(), MenuTitle(item) }),
            ["Form ID", doc.Id], ["Editor ID", doc.Editor], ["Record", "TERM at " + doc.Address],
            ["Flags byte", $"0x{doc.Flags:X2}"], ["Server", (doc.Server + 1).ToString()]
        ]);

    private Table[] TerminalTables(Table[] tables)
    {
        if (TerminalSources is { } sources)
        {
            int index = Array.FindIndex(tables, t => t.Label == "Terminals");
            if (index >= 0) tables[index] = tables[index] with { Rows = sources["nv"].Terminals.Select(TerminalRow).ToArray() };
        }
        return tables;
    }

    private static string[] TerminalPages(string text)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            string rest = paragraph;
            while (rest.Length > 62)
            {
                int split = rest.LastIndexOf(' ', 62);
                if (split <= 0) split = 62;
                lines.Add(rest[..split]);
                rest = rest[split..].TrimStart(' ');
            }
            lines.Add(rest);
        }
        return lines.Chunk(15).Select(chunk => string.Join("\n", chunk)).ToArray();
    }

    private BrowserWorkspace TerminalLayouts(Dictionary<string, TerminalSource> sources)
    {
        var view = Workspace("Layouts", "Terminals", "Document details", browserShare: .45);
        var source = sources["nv"];
        var search = new TextBox { PlaceholderText = "Find a terminal", MinWidth = 0 };
        AutomationProperties.SetAutomationId(search, "Layouts.Search");
        AutomationProperties.SetName(search, "Find a terminal by name, editor ID or Form ID");
        var list = new ListView
        {
            ItemContainerStyle = StyleFor("ExploreLayoutEntryItemStyle"),
            ItemTemplate = (DataTemplate)Application.Current.Resources["ExploreLayoutEntryTemplate"]
        };
        AutomationProperties.SetAutomationId(list, "Layouts.List");
        var count = Label("", "ExploreMetadataStyle");
        view.BrowserContent = WithToolbar(Column(search, count), list);
        var trail = new Stack<(string Id, int Item)>();
        var green = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 93, 238, 139));
        bool updating = false;
        var selected = source.Terminals.First(t => t.Id == "000E88AB");
        var matches = Array.Empty<TerminalDocument>();
        var display = new StackPanel { Spacing = 8 };
        var screen = new Border
        {
            Background = new SolidColorBrush(Colors.Black), Padding = new Thickness(16),
            MinHeight = 400, Child = display
        };
        var controls = new StackPanel { Spacing = 8 };
        view.PreviewContent = Scroll(Column(screen, controls));
        TextBlock Line(string text) => new()
        {
            Text = text, FontFamily = new FontFamily("Consolas"), FontSize = 15, TextWrapping = TextWrapping.Wrap,
            Foreground = green, IsTextSelectionEnabled = true
        };
        void Filter()
        {
            updating = true;
            var query = search.Text.Trim();
            matches = source.Terminals.Where(t => t.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || t.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                || t.Editor.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            count.Text = $"{matches.Length} of {source.Terminals.Length} terminals";
            list.ItemsSource = matches.Select(t => new LayoutEntry("TERM", t.Id, t.Title, t.Editor, t.Id)).ToArray();
            list.SelectedIndex = Array.IndexOf(matches, selected);
            if (list.SelectedItem is { } entry) list.ScrollIntoView(entry);
            updating = false;
        }
        void Jump(string id, int item = -1)
        {
            selected = source.Terminals.First(t => t.Id == id);
            if (!matches.Contains(selected)) search.Text = "";
            Filter();
            Show(item);
        }
        void Record(string title, string[][] fields, Action back)
        {
            var panel = Column(Command("Back to details", back), Label(title, "BodyStrongTextBlockStyle"));
            foreach (var pair in fields) panel.Children.Add(ExplorePropertyRow.Text(pair[0], pair[1]));
            view.InspectorContent = Scroll(panel);
        }
        void Show(int itemIndex, int page = 0)
        {
            var doc = selected;
            view.PreviewHeader = Label(doc.Title, "ExploreSectionHeadingStyle");
            ((ScrollViewer)view.PreviewContent).ChangeView(null, 0, null, true);
            var info = Column(ExplorePropertyRow.Text("Form ID", doc.Id), ExplorePropertyRow.Text("Editor ID", doc.Editor),
                ExplorePropertyRow.Text("Hacking", doc.Difficulty));
            var viewRecord = Command("View record", () =>
            {
                if (source == sources["nv"])
                {
                    _tabs.TrySelect("Records");
                    _openTerminalRecord?.Invoke(doc.Id);
                }
                else Record(doc.Title, TerminalRow(doc).Fields, () => Show(itemIndex, page));
            });
            AutomationProperties.SetAutomationId(viewRecord, "Layouts.Terminal.Record");
            info.Children.Add(viewRecord);
            view.InspectorContent = Scroll(info);
            display.Children.Clear();
            controls.Children.Clear();
            display.Children.Add(Line($"ROBCO INDUSTRIES UNIFIED OPERATING SYSTEM\nCOPYRIGHT 2075-2077 ROBCO INDUSTRIES\n-Server {doc.Server + 1}-\n"));
            if (trail.Count > 0)
                controls.Children.Add(Command("Back to parent terminal", () => { var parent = trail.Pop(); Jump(parent.Id, parent.Item); }));
            int lastPage = 0;
            if (itemIndex < 0)
            {
                if ((doc.Flags & 8) == 0 && doc.Welcome.Length > 0) display.Children.Add(Line(doc.Welcome));
                if (doc.Items.Length == 0) display.Children.Add(Line("No menu entries"));
                for (int i = 0; i < doc.Items.Length; i++)
                {
                    int menuIndex = i;
                    var menu = doc.Items[i];
                    var button = Command("", () => Show(menuIndex));
                    var title = Line("> " + MenuTitle(menu));
                    title.IsTextSelectionEnabled = false;
                    button.Content = title;
                    button.HorizontalContentAlignment = HorizontalAlignment.Left;
                    button.HorizontalAlignment = HorizontalAlignment.Stretch;
                    button.Background = new SolidColorBrush(Colors.Transparent);
                    if (menu.Conditions > 0) ToolTipService.SetToolTip(button, $"{menu.Conditions} conditions");
                    display.Children.Add(button);
                }
            }
            else
            {
                var entry = doc.Items[itemIndex];
                controls.Children.Insert(0, Command("Back to menu", () => Show(-1)));
                var heading = Line("> " + MenuTitle(entry));
                AutomationProperties.SetAutomationId(heading, $"Layouts.Terminal.{doc.Id}.Result.{itemIndex + 1}");
                display.Children.Add(heading);
                if (entry.Result.Length > 0) display.Children.Add(Line(entry.Result));
                info.Children.Add(ExplorePropertyRow.Text("Conditions", entry.Conditions.ToString()));
                if (entry.Note is { } id && source.Notes.TryGetValue(id, out var note))
                {
                    controls.Children.Add(Command("View note", () => Record(note.Name.Length == 0 ? note.Id : note.Name,
                        [["Form ID", note.Id], ["Editor ID", note.Editor], ["Type", note.Kind switch
                        { 1 => "Text", 2 => "Image", 3 => "Voice", _ => "Sound" }],
                        ["Text", note.Text], ["Topic", note.Topic ?? "—"], ["Sound", note.Sound ?? "—"]], () => Show(itemIndex, page))));
                    if (note.Text.Length > 0)
                    {
                        var pages = TerminalPages(note.Text);
                        display.Children.Add(Line(pages[page]));
                        lastPage = pages.Length - 1;
                    }
                    else display.Children.Add(Line("No text in this note."));
                }
                if (entry.Terminal is { } link)
                {
                    var child = source.Terminals.First(t => t.Id == link);
                    var open = Command("", () => { trail.Push((doc.Id, itemIndex)); Jump(link); });
                    open.Content = Label("Open " + child.Title);
                    controls.Children.Add(open);
                }
                info.Children.Add(Label("Preview only. Conditions and scripts are inactive.", "ExploreMetadataStyle"));
            }
            var pager = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var previous = Command("Previous", () =>
            {
                if (page > 0) { Show(itemIndex, page - 1); return; }
                int priorPage = 0;
                if (itemIndex > 0 && doc.Items[itemIndex - 1].Note is { } priorId &&
                    source.Notes.TryGetValue(priorId, out var prior))
                    priorPage = TerminalPages(prior.Text).Length - 1;
                Show(itemIndex - 1, priorPage);
            });
            var next = Command("Next", () =>
            {
                if (page < lastPage) Show(itemIndex, page + 1);
                else Show(itemIndex + 1);
            });
            previous.IsEnabled = itemIndex >= 0;
            next.IsEnabled = page < lastPage || itemIndex + 1 < doc.Items.Length;
            pager.Children.Add(previous);
            if (lastPage > 0) pager.Children.Add(Label($"{page + 1} / {lastPage + 1}"));
            pager.Children.Add(next);
            controls.Children.Insert(0, pager);
            info.Children.Add(Label($"Where placed ({doc.Placements.Length})", "BodyStrongTextBlockStyle"));
            foreach (var place in doc.Placements)
                info.Children.Add(ExplorePropertyRow.Text(place.Name.Length > 0 ? place.Name : place.Cell ?? "Unknown cell", place.Id));
        }
        search.TextChanged += (_, _) => Filter();
        list.SelectionChanged += (_, _) =>
        {
            if (updating || list.SelectedIndex < 0) return;
            trail.Clear();
            selected = matches[list.SelectedIndex];
            Show(-1);
        };
        _chooseTerminalSource = index =>
        {
            _terminalFolder = false;
            source = index == 1 ? sources["fo3"] : sources["nv"];
            _layoutSource = source;
            UpdateTerminalHeader();
            trail.Clear();
            Jump(index == 1 ? "00075871" : "000E88AB");
        };
        _openTerminal = (id, item) =>
        {
            if (source != sources["nv"]) _chooseTerminalSource(0);
            trail.Clear();
            Jump(id, item);
        };
        _layoutSource = source;
        Filter();
        Show(-1);
        return view;
    }
}
