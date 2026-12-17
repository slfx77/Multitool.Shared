// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Diagrams;
using Slfx77.Multitool.WinUI.Diagrams;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Bethesda's Dialogue Views: the Creation Kit's own diagrams, and the branches a plugin lists under each view.</summary>
internal sealed class WorkspaceDiagrams : IAsyncDisposable
{
    private const double TableLine = 1.12;
    private const string Views = "all", Empty = "empty", Cross = "cross", Outside = "outside", SameQuest = "quest";
    private readonly LocalizationController _localization;
    private readonly JsonElement _records;
    private readonly JsonElement _outside;
    private readonly JsonElement[] _sheets;
    private readonly string[] _plugin;
    private readonly DiagramView _xml;
    private readonly DiagramView _tree;
    private readonly StackPanel _xmlDetails = new();
    private readonly StackPanel _treeDetails = new();
    private readonly DocumentWorkspace _xmlPage;
    private readonly DocumentWorkspace _treePage;
    private readonly CheckBox _tables = WorkspaceTool.Check("XML tables");
    private readonly CheckBox _colors = WorkspaceTool.Check("Original colors");
    private readonly Button _toPlugin = WorkspaceTool.Command("Matching plugin view");
    private readonly Button _toXml = WorkspaceTool.Command("Matching XML");
    private readonly WorkspaceEntry[] _xmlEntries;
    private readonly WorkspaceEntry[] _treeEntries;
    private ModePages? _modes;
    private JsonElement _sheet;
    private string _view = string.Empty;
    private string _quest = string.Empty;
    private string _counts = string.Empty;

    private WorkspaceDiagrams(LocalizationController localization, JsonElement catalog, JsonElement sheets)
    {
        _localization = localization;
        (_records, _outside, _sheets) = (catalog.GetProperty("records"), catalog.GetProperty("outside"), [.. sheets.EnumerateArray()]);
        string[] outside = [.. _outside.EnumerateObject().Select(static quest => quest.Name).OrderBy(Name, StringComparer.CurrentCultureIgnoreCase)];
        _plugin = [.. catalog.GetProperty("views").EnumerateArray().Select(static id => id.GetString()!), .. outside];
        (_xml, _tree) = (new DiagramView(localization, "DialogueViews.Xml"), new DiagramView(localization, "DialogueViews.Plugin"));
        _xmlPage = Page("DialogueViews.Xml", "Workspace.XmlDiagrams", [new WorkspaceEntryKind("xml", "Workspace.XmlDiagrams", "Workspace.FindView", "Workspace.CountDiagrams")], _xml, _xmlDetails, []);
        var record = new HyperlinkButton { Content = "Open view record", Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"], MinHeight = 18 };
        _treePage = Page("DialogueViews.Plugin", "Workspace.PluginViews",
        [
            Kind(Views, "Workspace.AllViews", id => !IsOutside(id)), Kind(Empty, "Workspace.EmptyBranches", id => !IsOutside(id) && Links(id).Any(IsEmpty)),
            Kind(Cross, "Workspace.OtherQuest", id => !IsOutside(id) && Links(id).Any(branch => IsElsewhere(branch, Quest(id)))), Kind(Outside, "Workspace.OutsideViews", IsOutside),
            Kind(SameQuest, "Workspace.SameQuest", id => Quest(id) == _quest)
        ], _tree, _treeDetails, [record]);
        _xmlEntries = [.. _sheets.Select(static sheet => new WorkspaceEntry(sheet.GetProperty("title").GetString()!, sheet.GetProperty("title").GetString()!, Kind: "xml"))];
        _treeEntries = [.. _plugin.Select(id => new WorkspaceEntry(id, Title(id), $"{id} · {Branches(id)}", IsOutside(id) ? Outside : Views))];
        _xmlPage.List.SetEntries(_xmlEntries);
        _treePage.List.SetEntries(_treeEntries);
        _xmlPage.List.SelectionChanged += (_, _) => OpenSheet(_xmlPage.List.Selected!.Id);
        _treePage.List.SelectionChanged += (_, _) => OpenView(_treePage.List.Selected!.Id);
        _xml.SelectionChanged += (_, _) => Describe(_xml, _xmlDetails, _sheet.GetProperty("title").GetString()!);
        _tree.SelectionChanged += (_, _) => Describe(_tree, _treeDetails, null);
        _tables.Click += (_, _) => Restyle();
        _colors.Click += (_, _) => Restyle();
        _toPlugin.Click += (_, _) => Match("plugin", Path.GetFileNameWithoutExtension(_sheet.GetProperty("title").GetString()!));
        _toXml.Click += (_, _) => Match("xml", _view + ".xml");
        OpenSheet(_sheets[0].GetProperty("title").GetString()!);
        OpenView(_plugin.First(id => Name(id) == SampleNames.Get("diagram.view")));
    }

    /// <summary>Reads the concept's diagrams. <c>?source=plugin</c> opens the plugin's views, <c>?details=1</c> the selection.</summary>
    internal static async Task<(WorkspaceDiagrams Owner, ModePages View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var owner = new WorkspaceDiagrams(localization, await WorkspaceTool.ReadAsync(site, "models", "dialogue-views", "catalog.json"),
            await WorkspaceTool.ReadAsync(site, "models", "dialogue-views", "diagrams.json"));
        var view = owner._modes = new ModePages(localization, "DialogueViews");
        view.Add("xml", "Workspace.CreationKitXml", () => owner._xmlPage,
            WorkspaceTool.Command("Open XML or ZIP"), WorkspaceTool.Command("Open sidecar folder"), owner._tables, owner._colors, owner._toPlugin);
        view.Add("plugin", "Workspace.PluginRecords", () => owner._treePage, owner._toXml);
        if (route.Contains("source=plugin", StringComparison.Ordinal)) view.Select("plugin");
        if (route.Contains("tables=1", StringComparison.Ordinal)) owner._tables.IsChecked = owner._colors.IsChecked = true;
        owner.Restyle();
        if (!route.Contains("details=1", StringComparison.Ordinal)) return (owner, view);
        owner._xmlPage.ShowDetails();
        owner._treePage.ShowDetails();
        return (owner, view);
    }

    public ValueTask DisposeAsync()
    {
        _xmlPage.Dispose();
        _treePage.Dispose();
        return ValueTask.CompletedTask;
    }

    private DocumentWorkspace Page(string prefix, string title, IReadOnlyList<WorkspaceEntryKind> kinds, DiagramView diagram, UIElement details, UIElement[] commands)
    {
        var zoom = new ZoomBar(_localization, prefix);
        diagram.ZoomChanged += (_, _) => zoom.Zoom = diagram.Zoom;
        zoom.Requested += (_, step) => diagram.Apply(step);
        var focus = WorkspaceTool.Command("Focus");
        focus.Click += (_, _) => diagram.FocusSelected();
        return new DocumentWorkspace(_localization, new DocumentWorkspaceParts
        {
            ListTitleKey = title, DetailsTitleKey = "Workspace.Selection", Kinds = kinds, Stage = diagram, StageFills = true, HeadCommands = [zoom, focus], Commands = commands,
            Details = details, DetailsFolded = true, Sizes = new WorkspaceColumnSizes(List: 245, Main: 520, Panel: 298, ListMaximum: 245)
        }, prefix);
    }

    private static WorkspaceEntryKind Kind(string id, string name, Func<string, bool> holds) =>
        new(id, name, "Workspace.FindView", id == Outside ? "Workspace.CountQuests" : id == SameQuest ? "Workspace.CountGroups" : "Workspace.CountViews") { Filter = entry => holds(entry.Id) };

    private void Match(string mode, string id)
    {
        _modes!.Select(mode);
        if (mode == "xml") OpenSheet(id);
        else OpenView(id);
    }

    private void Restyle()
    {
        _xml.ShowsOriginalColors = _colors.IsChecked == true;
        _xml.NodeContent = _tables.IsChecked == true ? Table : null;
        _xml.Redraw();
        ShowCounts();
    }

    private void ShowCounts()
    {
        int tables = _tables.IsChecked == true ? _sheet.GetProperty("nodes").EnumerateArray().Count(static node => node.TryGetProperty("table", out var table) && table.ValueKind == JsonValueKind.Object) : 0;
        _xmlPage.Status = tables > 0 ? $"{_counts} · {tables} tables" : _counts;
    }

    private void OpenSheet(string title)
    {
        _sheet = _sheets.First(sheet => sheet.GetProperty("title").GetString() == title);
        var nodes = _sheet.GetProperty("nodes").EnumerateArray().Select(Box).ToArray();
        var links = _sheet.GetProperty("links").EnumerateArray().Select(static link => new DiagramLink(link.GetProperty("from").GetString()!, link.GetProperty("to").GetString()!,
            [.. link.GetProperty("points").EnumerateArray().Select(static point => new DiagramPoint(point[0].GetDouble(), point[1].GetDouble()))])
        {
            Thickness = link.GetProperty("width").GetDouble(), Label = link.GetProperty("label").GetString(), Colors = new DiagramColors { Line = Color(link, "stroke") }
        }).ToArray();
        if (_xmlPage.List.Selected?.Id != title) _xmlPage.List.Selected = _xmlEntries.First(entry => entry.Id == title);
        _xmlPage.ShowName(title);
        _counts = $"{nodes.Length} nodes · {links.Length} links";
        ShowCounts();
        _toPlugin.Visibility = _plugin.Contains(Path.GetFileNameWithoutExtension(title)) ? Visibility.Visible : Visibility.Collapsed;
        _xml.Show(title, new DiagramDocument(nodes, links, _sheet.GetProperty("width").GetDouble(), _sheet.GetProperty("height").GetDouble()),
            _sheet.GetProperty("nodes").EnumerateArray().FirstOrDefault(static node => Texts(node, "forms").Contains(SampleNames.Get("diagram.form"))) is { ValueKind: JsonValueKind.Object } first
                ? first.GetProperty("id").GetString() : null);
    }

    private static DiagramNode Box(JsonElement node) => new(node.GetProperty("id").GetString()!, Text(node, "title") is { Length: > 0 } title ? title : node.GetProperty("id").GetString()!,
        node.GetProperty("x").GetDouble(), node.GetProperty("y").GetDouble(), node.GetProperty("w").GetDouble(), node.GetProperty("h").GetDouble())
    {
        Kind = node.GetProperty("region").GetBoolean() ? DiagramNodeKind.Area : DiagramNodeKind.Text, Text = Text(node, "text"),
        Order = node.TryGetProperty("z", out var z) && z.ValueKind == JsonValueKind.Number ? z.GetInt32() : 0,
        Colors = new DiagramColors { Fill = Color(node, "bg"), Ink = Color(node, "fg"), Line = Color(node, "stroke"), HeadFill = Color(node, "header"), HeadInk = Color(node, "headerInk") }
    };

    private void OpenView(string id)
    {
        _view = id;
        if (_treePage.List.Kind?.Id != SameQuest)
        {
            _quest = Quest(id);
            _treePage.List.Recount();
        }
        string quest = Quest(id);
        var children = Links(id).Select((link, index) =>
        {
            bool empty = IsEmpty(link);
            string? count = empty ? "No lines" : Number(link, "count") is { } held ? $"{held} INFO" : null;
            string?[] tag = [Field(link, "type") ?? "Not found", link, count, IsElsewhere(link, quest) ? "Other quest" : null];
            return new DiagramNode($"{index}:{link}", Name(link), 0, 0, 0, 0)
            {
                Text = string.Join(" · ", tag.Where(static part => part is not null)), IsEmpty = empty,
                Lines = [.. Topics(link).Select(topic => new DiagramLine((Field(link, "start") == topic ? "Start · " : string.Empty) + Name(topic), Held(topic)))]
            };
        }).ToArray();
        if (_treePage.List.Selected?.Id != id) _treePage.List.Selected = _treeEntries.First(entry => entry.Id == id);
        _treePage.ShowName(Title(id));
        _treePage.Status = $"{id} · {Branches(id)}";
        _toXml.Visibility = _sheets.Any(sheet => sheet.GetProperty("title").GetString() == id + ".xml") ? Visibility.Visible : Visibility.Collapsed;
        _tree.Show(id, DiagramTree.Arrange(new DiagramNode(":" + quest, Name(quest), 0, 0, 0, 0) { Text = "Quest · " + quest }, children),
            children.FirstOrDefault(child => _treePage.List.Kind?.Id switch { Empty => child.IsEmpty, Cross => IsElsewhere(child.Id.Split(':')[1], quest), _ => true })?.Id);
    }

    private void Describe(DiagramView diagram, StackPanel details, string? file)
    {
        details.Children.Clear();
        if (diagram.Selected is not { } node) return;
        JsonElement? source = file is null ? null : _sheet.GetProperty("nodes").EnumerateArray().First(item => item.GetProperty("id").GetString() == node.Id);
        string[] forms = source is { } authored ? Texts(authored, "forms") : [node.Id.Split(':')[1]];
        string? form = forms.FirstOrDefault();
        var head = new RecordHead();
        head.Show(node.Title, string.Join(" · ", new[] { form is null ? null : Field(form, "type"), form }.Where(static part => part is not null)));
        details.Children.Add(PanelSection.Untitled(head));
        List<(string, string)> facts = file is null ? [("Plugin", Plugin(_view)), ("Quest", QuestName(Quest(_view)))] : [("Source file", file)];
        facts.Add(("Form ID", form ?? "None"));
        if (form is null || !Known(form))
        {
            if (form is not null) facts.Add(("Record", "Not found"));
            details.Children.Add(PanelSection.Untitled(PanelRow.Facts([.. facts])));
        }
        else
        {
            if (Field(form, "editor") is { } editor && editor != node.Title) facts.Add(("Editor ID", editor));
            if (Field(form, "type") == "DLBR") facts.Add(("Responses", Held(form) ?? "0"));
            var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0), Children = { WorkspaceTool.Command("Open in Records") } };
            if (Responses(form).Length > 0) commands.Children.Add(WorkspaceTool.Command("Open in Dialogue"));
            details.Children.Add(PanelSection.Untitled(PanelRow.Facts([.. facts]), commands));
        }
        if (file is not null && !string.IsNullOrEmpty(node.Text)) details.Children.Add(new PanelSection("Text", WorkspaceTool.Prose(node.Text)));
        if (source is { } element && element.TryGetProperty("table", out var table) && table.ValueKind == JsonValueKind.Object)
            details.Children.Add(new PanelSection("XML table", PanelRow.Facts([("Size", $"{table.GetProperty("rows")} × {table.GetProperty("columns")}"),
                .. table.GetProperty("parts").EnumerateArray().Select(static (part, index) => (index == 0 ? "Caption" : $"Cell {index}", $"{part.GetProperty("w")} × {part.GetProperty("h")}"))])));
        if (form is not null) DescribeRecord(details, form);
        var nodes = Neighbors(diagram, node);
        if (nodes.Length > 0) details.Children.Add(new PanelSection("Linked nodes", nodes));
    }

    private void DescribeRecord(StackPanel details, string form)
    {
        foreach (string response in Responses(form).Where(Known))
        {
            string? speaker = Field(response, "speaker");
            details.Children.Add(new PanelSection("Response speaker", Rows([PanelRow.Facts([("Response", response), ("Conditions", Number(response, "conditions")?.ToString(CultureInfo.CurrentCulture) ?? "0"),
                .. speaker is null ? [("Speaker", "Not found")] : Array.Empty<(string, string)>()]), .. speaker is null ? Array.Empty<UIElement>() : [PanelRow.Link(Name(speaker), Nothing)],
                PanelRow.Link("INFO · " + response, Nothing)])));
        }
        string[] topics = [.. Topics(form)];
        if (topics.Length > 0)
            details.Children.Add(new PanelSection("Topics", Rows([.. topics.Select(topic => PanelRow.Link((Field(form, "start") == topic ? "Start · " : string.Empty) + Name(topic), Nothing, Held(topic),
                Responses(topic).Length > 0 ? Nothing : null))])));
        if (_modes?.SelectedId == "plugin" && IsElsewhere(form, Quest(_view))) details.Children.Add(new PanelSection("Other quest", PanelRow.Link(Name(Field(form, "quest")!), Nothing)));
    }

    private UIElement[] Neighbors(DiagramView diagram, DiagramNode node)
    {
        var all = diagram.Diagram!;
        var rows = all.Links.Where(link => link.From == node.Id || link.To == node.Id).Select(link =>
        {
            bool forward = link.From == node.Id;
            string other = forward ? link.To : link.From;
            string name = all.Nodes.FirstOrDefault(item => item.Id == other)?.Title ?? "Not found";
            return (UIElement)PanelRow.Link((forward ? "To · " : "From · ") + name, () => diagram.ShowNode(other));
        }).ToArray();
        return rows.Length == 0 ? [] : [Rows(rows)];
    }

    private static StackPanel Rows(UIElement[] rows)
    {
        var list = new StackPanel();
        foreach (var row in rows) list.Children.Add(row);
        return list;
    }

    // A table of the Creation Kit: its caption and cells at their own places and sizes.
    private FrameworkElement? Table(DiagramNode node)
    {
        var source = _sheet.GetProperty("nodes").EnumerateArray().First(item => item.GetProperty("id").GetString() == node.Id);
        if (!source.TryGetProperty("table", out var table) || table.ValueKind != JsonValueKind.Object) return null;
        bool original = _colors.IsChecked == true;
        var font = table.GetProperty("font");
        double size = font.GetProperty("size").GetDouble();
        var cells = new Canvas { Width = node.Width, Height = node.Height };
        foreach (var part in table.GetProperty("parts").EnumerateArray())
        {
            double width = part.GetProperty("w").GetDouble(), height = part.GetProperty("h").GetDouble();
            var words = new TextBlock
            {
                LineHeight = size * TableLine, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, MaxLines = Math.Max(1, (int)(height / (size * TableLine))), TextTrimming = TextTrimming.CharacterEllipsis,
                FontFamily = new FontFamily(Text(font, "family") is { Length: > 0 } family ? family : "Segoe UI"), FontSize = size, TextWrapping = TextWrapping.Wrap,
                TextAlignment = part.GetProperty("align").GetInt32() switch { 1 => TextAlignment.Center, 2 => TextAlignment.Right, _ => TextAlignment.Left },
                VerticalAlignment = part.GetProperty("vertical").GetInt32() switch { 1 => VerticalAlignment.Center, 2 => VerticalAlignment.Bottom, _ => VerticalAlignment.Top }
            };
            if (original && Color(part, "foreground") is { } ink) words.Foreground = Brush(ink);
            foreach (var run in part.GetProperty("runs").EnumerateArray())
                words.Inlines.Add(new Run { Text = Text(run, "text"), FontWeight = run.TryGetProperty("bold", out var bold) && bold.ValueKind == JsonValueKind.True ? FontWeights.Bold : FontWeights.Normal });
            var cell = new Border { Child = words, Width = width, Height = height, Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, height) } };
            if (original) cell.Background = Brush(Color(part, "background") ?? 0);
            else cell.Paint(Border.BackgroundProperty, cells.Children.Count == 0 ? "ExploreNodeHeadBrush" : "ExploreNodeBrush");
            Canvas.SetLeft(cell, part.GetProperty("x").GetDouble());
            Canvas.SetTop(cell, part.GetProperty("y").GetDouble());
            cells.Children.Add(cell);
        }
        return cells;
    }

    private static SolidColorBrush Brush(uint color) => new(new Color { R = (byte)(color >> 24), G = (byte)(color >> 16), B = (byte)(color >> 8), A = (byte)color });

    private static void Nothing()
    {
    }

    private bool Known(string id) => _records.TryGetProperty(id, out _);
    private string? Field(string id, string name) => _records.TryGetProperty(id, out var record) ? Text(record, name) : null;
    private int? Number(string id, string name) => _records.TryGetProperty(id, out var record) && record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;
    private string Name(string id) => Field(id, "name") ?? Field(id, "editor") ?? id;
    private string Title(string id) => IsOutside(id) ? "Outside any view · " + Name(id) : Name(id);
    private bool IsOutside(string id) => _outside.TryGetProperty(id, out _);
    private bool IsEmpty(string id) => Field(id, "type") == "DLBR" && Number(id, "count") == 0;
    private bool IsElsewhere(string id, string quest) => Field(id, "type") == "DLBR" && Field(id, "quest") is { } other && other != quest;
    private string Quest(string id) => IsOutside(id) ? id : Field(id, "quest") ?? id;
    private string QuestName(string id) => string.Join(" · ", new[] { Field(id, "editor"), Name(id) }.Where(static part => part is not null).Distinct());
    private string[] Links(string id) => IsOutside(id) ? Texts(_outside, id) : _records.TryGetProperty(id, out var record) ? Texts(record, "links") : [];
    private string[] Topics(string id) => _records.TryGetProperty(id, out var record) ? Texts(record, "topics") : [];
    private string[] Responses(string id) => _records.TryGetProperty(id, out var record) ? Texts(record, "responses") : [];
    private string? Held(string id) => Number(id, "count") switch { 0 => "No lines", { } count => count.ToString(CultureInfo.CurrentCulture), _ => null };
    private static string Plugin(string id) => id.StartsWith("02", StringComparison.Ordinal) ? "HNT.esm" : "Skyrim.esm";

    private string Branches(string id)
    {
        string[] links = Links(id);
        int branches = links.Count(link => Field(link, "type") == "DLBR"), topics = links.Count(link => Field(link, "type") == "DIAL"), empty = links.Count(IsEmpty);
        if (branches == 0 && topics > 0) return topics == 1 ? "1 topic link" : $"{topics} topic links";
        return (branches == 1 ? "1 branch" : $"{branches} branches") + (empty == 0 ? string.Empty : $" · {empty} with no lines");
    }

    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string[] Texts(JsonElement element, string name) =>
        element.TryGetProperty(name, out var values) && values.ValueKind == JsonValueKind.Array ? [.. values.EnumerateArray().Select(static value => value.GetString()!)] : [];

    private static uint? Color(JsonElement element, string name) =>
        Text(element, name) is { Length: 9 } color && uint.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value) ? value : null;
}
