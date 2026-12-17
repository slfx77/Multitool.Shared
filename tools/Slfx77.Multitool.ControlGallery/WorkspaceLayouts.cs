// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Layouts;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Bethesda Layouts page: six kinds of documents, the open one as the game draws it and its facts.</summary>
internal sealed class WorkspaceLayouts : IAsyncDisposable
{
    private const string Terminals = "terminals", Notes = "notes", Books = "books", Messages = "messages", Screens = "screens", Menus = "menus";
    private static readonly string[] Levels = ["Very Easy", "Easy", "Average", "Hard", "Very Hard", "Requires Key"];
    private static readonly (string Key, string Name)[] Kinds =
        [(Terminals, "Terminals"), (Notes, "Notes"), (Books, "Books"), (Messages, "Messages"), (Screens, "LoadScreens"), (Menus, "Menus")];
    private readonly Dictionary<string, (WorkspaceEntry Entry, JsonElement Row)> _documents = [];
    private readonly Dictionary<string, int> _elements = [];
    private readonly Stack<(WorkspaceEntry Entry, int Page)> _parents = [];
    private readonly Border _stage = new();
    private readonly StackPanel _commands = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
    private readonly StackPanel _element = new();
    private readonly WorkspaceLayoutFacts _facts = new();
    private readonly string _site;
    private JsonDocument? _data;
    private DocumentWorkspace? _view;
    private int _page;

    private WorkspaceLayouts(string site) => _site = site;

    private DocumentWorkspace View => _view!;

    /// <summary>Reads the concept's documents and opens the one the route names.</summary>
    /// <param name="site">The concept's folder.</param>
    /// <param name="localization">The window's display language.</param>
    /// <param name="open">The kind, the document and, for a terminal, the entry; or empty for a terminal.</param>
    /// <param name="view">The view to show for a menu file, or null.</param>
    internal static async Task<(WorkspaceLayouts Owner, DocumentWorkspace View)> CreateAsync(string site, LocalizationController localization, string[] open, string? view)
    {
        var owner = new WorkspaceLayouts(site);
        await using var stream = File.OpenRead(Path.Combine(site, "bmt-tools", "layouts-nv.json"));
        owner._data = await JsonDocument.ParseAsync(stream);
        List<WorkspaceEntry> entries = [];
        foreach (var (kind, _) in Kinds)
        {
            foreach (var row in owner._data.RootElement.GetProperty(kind).EnumerateArray())
            {
                var entry = Entry(kind, row);
                owner._documents[Key(entry)] = (entry, row);
                entries.Add(entry);
            }
        }
        entries = [.. entries.OrderBy(static entry => entry.Title, StringComparer.OrdinalIgnoreCase).ThenBy(static entry => entry.Id, StringComparer.Ordinal)];
        owner._view = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            Kinds = [.. Kinds.Select(static kind => new WorkspaceEntryKind(kind.Key, "Workspace." + kind.Name, "Workspace.Find" + kind.Name, "Workspace.Count" + kind.Name))],
            Views = [new WorkspaceChoice("outline", "Workspace.Menu.Outline"), new WorkspaceChoice("source", "Workspace.Menu.Source")],
            Stage = owner._stage, Commands = [owner._commands], Details = owner._facts.View
        });
        owner.View.List.SetEntries(entries);
        if (view is not null) owner.View.SelectedView = view;
        open = [.. open.Where(static part => !part.StartsWith("view=", StringComparison.Ordinal))];
        string wanted = open.Length < 2 ? string.Empty : string.Join('/', open[0] == Menus ? open : open[..2]);
        var first = owner._documents.TryGetValue(wanted, out var named) ? named.Entry
            : entries.Find(entry => open.Length > 0 ? entry.Kind == open[0] : entry.Title == SampleNames.Get("layouts.terminal")) ?? entries[0];
        owner.View.List.Selected = first;
        int item = first.Kind == Terminals && open.Length > 2 ? int.Parse(open[2], CultureInfo.InvariantCulture) : 0;
        owner.Open(first, owner.PageOf(first, item));
        owner.View.List.SelectionChanged += (_, _) =>
        {
            owner._parents.Clear();
            if (owner.View.List.Selected is { } selected) owner.Open(selected);
        };
        owner.View.PageRequested += (_, step) => owner.Open(owner.View.List.Selected!, owner._page + step);
        owner.View.ViewChanged += (_, _) => owner.Open(owner.View.List.Selected!);
        return (owner, owner.View);
    }

    public ValueTask DisposeAsync()
    {
        _view?.Dispose();
        _data?.Dispose();
        return ValueTask.CompletedTask;
    }

    private static string Key(WorkspaceEntry entry) => entry.Kind + "/" + entry.Id;

    private static WorkspaceEntry Entry(string kind, JsonElement row)
    {
        if (kind == Menus)
        {
            string path = row[0].GetString()!;
            return new WorkspaceEntry(path, Path.GetFileName(path), Path.GetDirectoryName(path)!.Replace('\\', '/'), kind);
        }
        string id = WorkspaceLayoutFacts.Id(row[0]), editor = row[1].GetString() ?? string.Empty;
        string name = kind == Screens ? string.Empty : (row[2].GetString() ?? string.Empty).Trim();
        return new WorkspaceEntry(id, name.Length > 0 ? name : editor, name.Length > 0 && editor.Length > 0 ? editor : id, kind);
    }

    private void Open(WorkspaceEntry entry, int page = 0)
    {
        var row = _documents[Key(entry)].Row;
        _page = page;
        View.ShowName(entry.Title);
        View.Status = string.Empty;
        View.ShowsViews = entry.Kind == Menus;
        _commands.Children.Clear();
        int pages = 1;
        FrameworkElement stage = entry.Kind switch
        {
            Menus => Menu(entry, row),
            Terminals => Terminal(entry, row, out pages),
            _ => Document(entry, row)
        };
        _stage.Child = entry.Kind == Menus ? stage : new ScrollViewer { Content = stage };
        if (_parents.TryPeek(out var parent)) Command(entry.Kind == Terminals ? "Back to parent terminal" : "Back to terminal", () => Back(parent));
        _commands.Visibility = _commands.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        View.SetPage(page + 1, pages);
    }

    private void Command(string text, Action run)
    {
        var button = new Button { Content = text };
        button.Click += (_, _) => run();
        _commands.Children.Add(button);
    }

    // Opens another document and keeps the way back.
    private void Follow(WorkspaceEntry target, int page = 0)
    {
        var from = (View.List.Selected!, _page);
        View.List.Selected = target;
        _parents.Push(from);
        Open(target, page);
    }

    private void Back((WorkspaceEntry Entry, int Page) parent)
    {
        _parents.Pop();
        View.List.Selected = parent.Entry;
        Open(parent.Entry, parent.Page);
    }

    private (WorkspaceEntry Entry, JsonElement Row)? Find(string kind, JsonElement form) =>
        WorkspaceLayoutStages.Has(form) && _documents.TryGetValue(kind + "/" + WorkspaceLayoutFacts.Id(form), out var found) ? found : null;

    private List<WorkspaceTerminalPage> PagesOf(JsonElement terminal) => WorkspaceLayoutStages.Pages(terminal,
        form => _documents.TryGetValue(Notes + "/" + form.ToString("X8", CultureInfo.InvariantCulture), out var note) ? note.Row[4].GetString() ?? string.Empty : string.Empty);

    private int PageOf(WorkspaceEntry entry, int item) => item == 0 ? 0 : PagesOf(_documents[Key(entry)].Row).FindIndex(page => page.Item == item);

    private GameTextScreen Terminal(WorkspaceEntry entry, JsonElement row, out int count)
    {
        var pages = PagesOf(row);
        var page = pages[_page];
        var menu = row[6].EnumerateArray().ToArray();
        count = pages.Count;
        if (page.Item > 0)
        {
            Command("Back to menu", () => Open(entry));
            if (Find(Notes, menu[page.Item - 1][2]) is { } note)
            {
                View.Status = $"{note.Entry.Title} · Page {page.Number:N0} of {page.Count:N0}";
                Command("View note", () => Follow(note.Entry));
            }
            if (Find(Terminals, menu[page.Item - 1][3]) is { } child) Command("Open " + child.Entry.Title, () => Follow(child.Entry));
        }
        _facts.Show("Open record", ("Form ID", entry.Id), ("Editor ID", WorkspaceLayoutFacts.Or(row[1].GetString())), ("Hacking", Levels[row[3].GetInt32()]));
        _facts.AddPlaces(row[7]);
        _facts.AddLinks("Menu entries", menu.Select((item, i) => (WorkspaceLayoutStages.Caption(item), Detail(item), (Action)(() => Open(entry, PageOf(entry, i + 1))), i + 1 == page.Item)));
        _facts.AddSource(("Record", "TERM at 0x" + row[5].GetInt64().ToString("X", CultureInfo.InvariantCulture)),
            ("Conditional", $"{menu.Count(static item => WorkspaceLayoutStages.Has(item[4])):N0} menu entries"), ("Color", "33, 231, 121"));
        return WorkspaceLayoutStages.Terminal(_data!.RootElement.GetProperty("header").GetString()!, row, page, item => Open(entry, PageOf(entry, item)));

        static string Detail(JsonElement item)
        {
            string kind = WorkspaceLayoutStages.Has(item[2]) ? "Note" : WorkspaceLayoutStages.Has(item[3]) ? "Submenu" : item[1].GetString() is { Length: > 0 } ? "Result" : "Entry";
            string flags = item[5].ValueKind == JsonValueKind.String ? item[5].GetString()! : string.Empty;
            return string.Join(" · ", new[] { kind, WorkspaceLayoutStages.Has(item[4]) ? "Conditional" : string.Empty, flags }.Where(static part => part.Length > 0));
        }
    }

    private FrameworkElement Document(WorkspaceEntry entry, JsonElement row)
    {
        string editor = WorkspaceLayoutFacts.Or(row[1].GetString());
        switch (entry.Kind)
        {
            case Notes:
                string type = row[3].GetString()!;
                _facts.Show("Open record", ("Form ID", entry.Id), ("Editor ID", editor), ("Type", type is "Text" or "Image" ? type + " note" : "Holodisk · " + type));
                _facts.AddPlaces(row[6]);
                _facts.AddLinks("Shown on terminals", ShownOn(row[0].GetUInt32()));
                _facts.AddSource(("Record", "NOTE"), ("Model", WorkspaceLayoutFacts.Or(row[5].GetString())), ("Color", "255, 182, 66"));
                return Note(entry, row, playing: false);
            case Books:
                _facts.Show("Open record", ("Form ID", entry.Id), ("Editor ID", editor), ("Value", $"{row[4].GetInt32():N0} caps"),
                    ("Weight", row[5].GetDouble().ToString("0.##", CultureInfo.CurrentCulture)), ("Teaches", WorkspaceLayoutFacts.Or(row[3].GetString())));
                _facts.AddPlaces(row[8]);
                _facts.AddSource(("Record", "BOOK"), ("Model", WorkspaceLayoutFacts.Or(row[6].GetString())));
                return WorkspaceLayoutStages.Book(entry.Title, row);
            case Messages:
                bool box = WorkspaceLayoutStages.Has(row[4]);
                _facts.Show("Open record", ("Form ID", entry.Id), ("Editor ID", editor), ("Type", box ? "Message box" : "Notification"), ("Auto display", WorkspaceLayoutStages.Has(row[5]) ? "Yes" : "No"),
                    ("Display time", box ? "—" : $"{row[6].GetInt32():N0} s"), ("Quest", WorkspaceLayoutFacts.Or(row[7].GetString())), ("Buttons", $"{row[8].GetArrayLength():N0}"));
                _facts.AddSource(("Record", "MESG"), ("Color", "255, 182, 66"));
                return WorkspaceLayoutStages.Message(row, (number, count) => View.Status = $"Button {number:N0} of {count:N0}");
            default:
                string text = row[3].GetString() ?? string.Empty;
                _facts.Show("Open record", ("Form ID", entry.Id), ("Editor ID", editor), ("Picture", WorkspaceLayoutFacts.Or(row[2].GetString())));
                _facts.AddSource(("Record", "LSCR at 0x" + row[5].GetInt64().ToString("X", CultureInfo.InvariantCulture)), ("Text", text.Length > 0 ? $"{text.Length:N0} characters" : "None"));
                return WorkspaceLayoutStages.LoadScreen(row, row[4].ValueKind == JsonValueKind.Number ? Picture(row[4].GetInt32()) : null);
        }
    }

    private GameTextScreen Note(WorkspaceEntry entry, JsonElement row, bool playing)
    {
        if (row[3].GetString() is not ("Text" or "Image")) View.Status = playing ? "Playing" : "Stopped";
        return WorkspaceLayoutStages.Note(entry.Title, row, playing, () => _stage.Child = new ScrollViewer { Content = Note(entry, row, !playing) });
    }

    private IEnumerable<(string, string, Action, bool)> ShownOn(uint note)
    {
        foreach (var (entry, row) in _documents.Values.Where(static document => document.Entry.Kind == Terminals))
        {
            int item = 0;
            foreach (var line in row[6].EnumerateArray())
            {
                item++;
                if (!WorkspaceLayoutStages.Has(line[2]) || line[2].GetUInt32() != note) continue;
                int at = PageOf(entry, item);
                string editor = row[1].GetString() is { Length: > 0 } named ? named : entry.Id;
                yield return (entry.Title, WorkspaceLayoutStages.Caption(line) + " · " + editor, () => Follow(entry, at), false);
            }
        }
    }

    private ImageSource Picture(int index)
    {
        var art = _data!.RootElement.GetProperty("art");
        int width = art.GetProperty("cell")[0].GetInt32(), height = art.GetProperty("cell")[1].GetInt32(), columns = art.GetProperty("cols").GetInt32();
        var sheet = WorkspaceActors.Decode(Path.Combine(_site, "bmt-tools", "layouts-nv.webp"));
        return WorkspaceActors.Bitmap(WorkspaceActorSource.Cut(sheet, new Rect(index % columns * width, index / columns * height, width, height)));
    }

    private FrameworkElement Menu(WorkspaceEntry entry, JsonElement row)
    {
        List<(OutlineElement Element, JsonElement Traits)> elements = [];
        Flatten(row[2], 0);
        _facts.Show("Open in Archive Extractor", ("File", entry.Id.Replace('/', '\\')), ("Archive", "Fallout - Misc.bsa"), ("Size", $"{row[1].GetInt32():N0} bytes"), ("Elements", $"{elements.Count:N0}"));
        _element.Children.Clear();
        (_element.Parent as Panel)?.Children.Remove(_element);
        _facts.View.Children.Add(new PanelSection("Selected element", _element));
        int chosen = _elements.GetValueOrDefault(entry.Id);
        if (View.SelectedView == "source")
        {
            Pick(chosen);
            if (row[3].GetString() is not { Length: > 0 } source)
            {
                var none = PanelRow.Note("No preview.");
                (none.HorizontalAlignment, none.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
                return none;
            }
            var code = new CodeView { ShowsFrame = true };
            code.Show(source);
            return code;
        }
        var outline = new OutlineList("Layouts.Outline");
        outline.Show([.. elements.Select(static element => element.Element)], chosen);
        outline.SelectionChanged += (_, _) => Pick(outline.SelectedIndex);
        Pick(outline.SelectedIndex);
        return outline;

        void Flatten(JsonElement nodes, int depth)
        {
            foreach (var node in nodes.EnumerateArray())
            {
                var traits = node[2];
                string file = Trait(traits, "filename"), text = Trait(traits, "string");
                string shows = file.Length > 0 ? file : text != "(expression)" ? text : string.Empty;
                elements.Add((new OutlineElement(node[0].GetString()!, node[1].GetString() is { Length: > 0 } name ? name : "(unnamed)", shows, depth), traits));
                Flatten(node[3], depth + 1);
            }
        }

        void Pick(int at)
        {
            _elements[entry.Id] = at;
            _element.Children.Clear();
            if (at < 0 || at >= elements.Count) return;
            var (element, traits) = elements[at];
            _element.Children.Add(PanelRow.Facts([("Element", element.Kind), ("Name", element.Name), .. traits.EnumerateObject().Select(static trait => (trait.Name, trait.Value.ToString()))]));
        }

        static string Trait(JsonElement traits, string name) => traits.TryGetProperty(name, out var value) ? value.ToString() : string.Empty;
    }
}
