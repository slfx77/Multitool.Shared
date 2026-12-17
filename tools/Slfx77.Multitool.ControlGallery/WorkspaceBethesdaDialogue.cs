// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Dialogue;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Bethesda's Dialogue page: a conversation to play, its topics as links, and every line in a table.</summary>
/// <remarks>The texts come from the concept's files beside the site, which stay out of Git.</remarks>
internal sealed partial class WorkspaceBethesdaDialogue : IAsyncDisposable
{
    private const double FactLabelWidth = 112;
    private readonly LocalizationController _localization;
    private readonly string _site;
    private readonly JsonElement _play;
    private readonly JsonElement _graph;
    private readonly List<JsonElement> _topics;
    private readonly bool _isMorrowind;
    private readonly Dictionary<string, (JsonElement Topic, List<JsonElement> Lines)> _groups = [];
    private readonly List<DocumentWorkspace> _open = [];
    private readonly List<WorkspaceVoice> _voices = [];
    private readonly ColumnMenu<ToolRow> _columns = new("Line", "Dialogue.Columns");
    private readonly StackPanel _lineDetails = new();
    private bool _choosesVoice;
    private readonly ContentPresenter _table = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBox _filter = new() { PlaceholderText = "Filter lines", Margin = new Thickness(WorkspaceMetrics.Inset) };
    private WorkspaceToolTable? _rows;
    private DocumentWorkspace? _lines;

    private WorkspaceBethesdaDialogue(string site, LocalizationController localization, JsonElement conversation, JsonElement lines, string game)
    {
        (_site, _localization) = (site, localization);
        (_play, _graph) = (conversation.GetProperty("play"), conversation.GetProperty("topics"));
        _topics = [.. lines.GetProperty(game).EnumerateArray()];
        _isMorrowind = game == "mw";
    }

    private static WorkspaceColumnSizes Sizes => new(List: 234, Panel: 309, Main: 519);

    /// <summary>Opens the page in the mode the route names, or in Play.</summary>
    internal static async Task<(WorkspaceBethesdaDialogue Owner, ModePages View)> CreateAsync(string site, LocalizationController localization, string game, string? mode, bool choosesVoice = false)
    {
        var owner = new WorkspaceBethesdaDialogue(site, localization, await WorkspaceTool.ReadAsync(site, "..", "native-pictures", "dialogue-nv.json"),
            await WorkspaceTool.ReadAsync(site, "models", "bethesda-dialogue-data.json"), game);
        owner._choosesVoice = choosesVoice;
        var view = new ModePages(localization, "Dialogue");
        if (!owner._isMorrowind)
        {
            view.Add("play", "Workspace.Dialogue.Play", owner.CreatePlay);
            view.Add("flow", "Workspace.Dialogue.Flow", owner.CreateFlow);
        }
        view.Add("lines", "Workspace.Dialogue.Lines", owner.CreateLines);
        if (mode is not null) view.Select(mode);
        return (owner, view);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var page in _open) page.Dispose();
        foreach (var voice in _voices) await voice.DisposeAsync();
        if (_rows is not null) await _rows.DisposeAsync();
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString() : string.Empty;

    private static IEnumerable<JsonElement> All(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    private static WorkspaceEntryKind Kind(string id, string name) => new(id, "Workspace.Dialogue." + name, "Workspace.Dialogue.FindTopic", "Workspace.Dialogue.CountTopics");

    private DocumentWorkspace Keep(DocumentWorkspace page)
    {
        _open.Add(page);
        return page;
    }

    private DocumentWorkspace CreatePlay()
    {
        var stage = new StackPanel();
        var quote = new LineQuote { Text = Text(_play, "line") };
        var replies = new ReplyList { IsNumbered = true };
        replies.Show([.. All(_play, "choices").Select(static reply => new DialogueReply(Text(reply, "label")))]);
        stage.Children.Add(PanelSection.Untitled(quote, PanelRow.Note("Response " + Text(_play, "respNo"))));
        stage.Children.Add(new PanelSection("Player replies", PanelRow.Note(Text(_play, "availText")), replies));
        var (back, forward) = (WorkspaceTool.Command("Back"), WorkspaceTool.Command("Forward"));
        back.IsEnabled = forward.IsEnabled = false;
        stage.Children.Add(new PanelSection("Conversation history", PanelRow.Note(Text(_play, "topicName")), WorkspaceTool.Row(back, forward)));

        var details = new StackPanel();
        details.Children.Add(PanelSection.Untitled(PanelRow.Facts(("Topic", Text(_play, "topicName")), ("INFO", Text(_play, "infoId")))));
        var state = WorkspaceTool.Choice("New game", SampleNames.Get("dialogue.questState"));
        AutomationProperties.SetName(state, "Quest state");
        var restart = WorkspaceTool.Command("Restart conversation");
        restart.HorizontalAlignment = HorizontalAlignment.Stretch;
        details.Children.Add(new PanelSection("Quest state", state, WorkspaceTool.Check("Show blocked replies"), restart));
        details.Children.Add(CreateAudio());
        details.Children.Add(CreateSourceDetails());
        details.Children.Add(CreateSpeaker());
        details.Children.Add(new PanelSection("Conditions",
        [
            .. All(_play, "conds").Select(static condition => Line(Text(condition, "sym") + " " + Text(condition, "text"))),
            .. All(_play, "chips").Select(static chip => PanelRow.Note(Text(chip, "label")))
        ]));
        details.Children.Add(new PanelSection("Then", PanelRow.Note(Text(_play, "thenText"))));
        details.Children.Add(new PanelSection("Open", Links("INFO " + Text(_play, "infoId"), "Recording in Assets", "Topic links")));

        var page = Keep(new DocumentWorkspace(_localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.Dialogue.Conversation", DetailsTitleKey = "Workspace.Dialogue.Response", WrapsTitles = true, StageFills = true,
            Kinds = [Kind("topics", "Topics")], Stage = new ScrollViewer { Content = stage }, Details = details, Sizes = Sizes
        }, "Dialogue.Play"));
        List<WorkspaceEntry> topics = [.. All(_play, "tree").Select(static (topic, i) => new WorkspaceEntry(i.ToString(CultureInfo.InvariantCulture), Text(topic, "label"), null, "topics"))];
        page.List.SetEntries(topics);
        page.List.Selected = topics.FirstOrDefault();
        page.ShowName(SampleNames.Get("dialogue.speaker"), Text(_play, "kind") + " · " + Text(_play, "topicId"));
        return page;
    }

    private DocumentWorkspace CreateFlow()
    {
        var stage = new StackPanel();
        var details = new StackPanel();
        var page = Keep(new DocumentWorkspace(_localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.Dialogue.QuestTopics", DetailsTitleKey = "Workspace.Dialogue.Topic", WrapsTitles = true, StageFills = true,
            Kinds = [Kind("topics", "Topics")], Stage = new ScrollViewer { Content = stage }, Details = details, Sizes = Sizes
        }, "Dialogue.Flow"));
        List<WorkspaceEntry> topics = [.. _graph.EnumerateObject().Select(static topic => new WorkspaceEntry(topic.Name, Text(topic.Value, "name"), null, "topics"))];
        page.List.SetEntries(topics);
        page.List.SelectionChanged += (_, _) => Open(page.List.Selected!.Id);
        Open("greet");
        return page;

        void Open(string id)
        {
            var topic = _graph.GetProperty(id);
            page.List.Selected = topics.First(entry => entry.Id == id);
            page.ShowName(Text(topic, "name"), SampleNames.Get("dialogue.quest"));
            stage.Children.Clear();
            details.Children.Clear();
            var variants = All(topic, "v").ToList();
            details.Children.Add(PanelSection.Untitled(PanelRow.Facts(("DIAL", Text(topic, "id")), ("Variants", variants.Count.ToString(CultureInfo.CurrentCulture)))));
            foreach (var variant in variants)
            {
                bool ends = variant.TryGetProperty("end", out _), own = variant.TryGetProperty("links", out _);
                string[] links = ends ? [] : [.. All(own ? variant : All(_graph.GetProperty("greet"), "v").First(), "links").Select(static link => link.GetString()!)];
                var replies = new ReplyList();
                replies.Show([.. links.Select(link => new DialogueReply(Text(_graph.GetProperty(link), "name")))]);
                replies.Chosen += (_, index) => Open(links[index]);
                stage.Children.Add(new PanelSection("INFO 0x" + Text(variant, "info"),
                [
                    .. All(variant, "r").Select(static line => WorkspaceTool.Prose(line.GetString()!)),
                    PanelRow.Note(ends ? "Conversation ends" : own ? "Linked player replies" : "Return to the speaker’s topics"), replies
                ]));
                details.Children.Add(new PanelSection("0x" + Text(variant, "info"),
                [
                    .. All(variant, "when").Select(static condition => PanelRow.Note(condition[1].GetString()!)),
                    .. Text(variant, "flags") is { Length: > 0 } flags ? new UIElement[] { PanelRow.Note(flags) } : []
                ]));
            }
            details.Children.Add(new PanelSection("Open", Links("Topic in Play")));
        }
    }

    private DocumentWorkspace CreateLines()
    {
        _columns.Initialize(_localization);
        _columns.Changed += (_, _) => _columns.ApplyTo(_rows?.Binding);
        var stage = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { _filter, _table } };
        Grid.SetRow(_table, 1);
        AutomationProperties.SetName(_filter, "Filter lines");
        _filter.TextChanged += (_, _) => Filter();
        var page = _lines = Keep(new DocumentWorkspace(_localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.Dialogue.Topics", DetailsTitleKey = "Workspace.Dialogue.Response", WrapsTitles = true, StageFills = true,
            Kinds = _isMorrowind ? [Kind("topics", "Topics"), Kind("speakers", "Speakers"), Kind("journals", "Journals")] : [Kind("topics", "Topics"), Kind("quests", "Quests")], Stage = stage, HeadCommands = [_columns.Button],
            Commands = [WorkspaceTool.Command("Export selected"), WorkspaceTool.Command("Export visible rows")], Details = _lineDetails, Sizes = Sizes
        }, "Dialogue.Lines"));
        List<WorkspaceEntry> topics = Group("topics", static (topic, _) => [Text(topic, "name")], static topic => Text(topic, "scope") is { Length: > 0 } scope ? scope : Text(topic, "quest") is { Length: > 0 } quest ? quest : Text(topic, "name"));
        page.List.SetEntries(_isMorrowind
            ? [.. topics, .. Sorted("speakers", static (_, line) => [Text(line, "speaker")]), .. Sorted("journals", Journals)]
            : [.. topics, .. Sorted("quests", static (topic, _) => [Text(topic, "quest")])]);
        page.List.Selected = topics.FirstOrDefault();
        page.List.SelectionChanged += async (_, _) => await OpenTopicAsync(page.List.Selected!);
        page.Loaded += async (_, _) =>
        {
            if (_rows is null && topics.Count > 0) await OpenTopicAsync(topics[0]);
        };
        return page;

        IEnumerable<WorkspaceEntry> Sorted(string kind, Func<JsonElement, JsonElement, IEnumerable<string>> names) =>
            Group(kind, names, static topic => Text(topic, "name")).OrderBy(static entry => entry.Title, StringComparer.CurrentCulture)
                .ThenBy(static entry => entry.Detail, StringComparer.CurrentCulture);
    }

    // Every topic once for each name its lines have: the topic's own, a speaker's, a quest's or a journal's.
    private List<WorkspaceEntry> Group(string kind, Func<JsonElement, JsonElement, IEnumerable<string>> names, Func<JsonElement, string> source)
    {
        List<WorkspaceEntry> entries = [];
        foreach (var topic in _topics)
        {
            foreach (var group in All(topic, "rows").SelectMany(line => names(topic, line).Select(name => (Name: name, Line: line))).GroupBy(static line => line.Name, StringComparer.OrdinalIgnoreCase))
            {
                var entry = new WorkspaceEntry(kind + entries.Count.ToString(CultureInfo.InvariantCulture), group.Key, $"{source(topic)} · {group.Count()}", kind);
                _groups[entry.Id] = (topic, [.. group.Select(static line => line.Line)]);
                entries.Add(entry);
            }
        }
        return entries;
    }

    private static IEnumerable<string> Journals(JsonElement topic, JsonElement line)
    {
        string text = string.Join('\n', [.. All(line, "notes").Select(static note => note.GetString()!), Text(line, "script")]);
        string[] names = [.. Journal().Matches(text).Select(static match => match.Groups["name"].Value).Distinct(StringComparer.OrdinalIgnoreCase)];
        return names.Length > 0 ? names : ["No journal shown"];
    }

    [GeneratedRegex(@"\bJournal:?\s+""?(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.IgnoreCase)]
    private static partial Regex Journal();

    private async Task OpenTopicAsync(WorkspaceEntry entry)
    {
        var (topic, lines) = _groups[entry.Id];
        _lines!.ShowName(Text(topic, "name"), entry.Detail![..entry.Detail!.LastIndexOf(" · ", StringComparison.Ordinal)]);
        bool story = lines.Exists(static line => line.TryGetProperty("story", out _)), voiced = lines.Exists(static line => Text(line, "voice").Length > 0),
            flagged = lines.Exists(static line => Text(line, "flags").Length > 0);
        ToolRow[] rows =
        [
            .. lines.Select((line, i) => new ToolRow(i.ToString(CultureInfo.InvariantCulture),
            [
                Number(line, "n"), .. story ? [Number(line, "story")] : Array.Empty<object?>(), Text(line, "line"), Text(line, "speaker"), Notes(line, follow: false),
                Notes(line, follow: true), .. voiced ? [Text(line, "voice")] : Array.Empty<object?>(), .. flagged ? [Text(line, "flags")] : Array.Empty<object?>()
            ]))
        ];
        var before = _rows;
        var table = _rows = await WorkspaceToolTable.CreateAsync(_site, _localization,
        [
            new("#", 57, TableColumnKind.Number) { AlignStart = true },
            .. story ? [new("Story order", 119, TableColumnKind.Number) { AlignStart = true }] : Array.Empty<ToolColumn>(),
            new("Line", 266) { Grows = true }, new("Speaker", 140), new("When", 196), new("Then", 196),
            .. voiced ? [new("Voice", 140)] : Array.Empty<ToolColumn>(), .. flagged ? [new("Flags", 140)] : Array.Empty<ToolColumn>()
        ], rows, order: story ? "Story order" : "#");
        _table.Content = table.View;
        if (before is not null) await before.DisposeAsync();
        _columns.Show(table.Columns);
        _columns.ApplyTo(table.Binding);
        table.Binding.SelectionChanged += (_, row) => ShowLine(topic, row is null ? null : lines[int.Parse(row.Id, CultureInfo.InvariantCulture)]);
        int first = story ? lines.FindIndex(line => Text(line, "story") == lines.Min(static other => other.GetProperty("story").GetInt32()).ToString(CultureInfo.InvariantCulture)) : 0;
        table.Binding.SelectedItem = rows.ElementAtOrDefault(first);
        ShowLine(topic, lines.Count > 0 ? lines[first] : null);
        Filter();
    }

    private static object? Number(JsonElement line, string name) => line.TryGetProperty(name, out var value) ? (long)value.GetInt32() : null;

    // The result script and links to other topics follow the line; every other note is a condition.
    private static string Notes(JsonElement line, bool follow) => string.Join('\n',
    [
        .. follow && Text(line, "script") is { Length: > 0 } script ? [script] : Array.Empty<string>(),
        .. All(line, "notes").Select(static note => note.GetString()!).Where(note => Effect().IsMatch(note) == follow)
    ]);

    [GeneratedRegex(@"^Journal:|^Choice \d+:|^->")]
    private static partial Regex Effect();

    private void Filter()
    {
        if (_rows is not { } table) return;
        string text = _filter.Text.Trim();
        table.Binding.Projection.SetPredicate(text.Length == 0 ? null : Holds);
        _lines!.Status = $"{table.Rows.Count(Holds)} of {table.Rows.Count} responses";

        bool Holds(ToolRow row) => row.Cells.OfType<string>().Any(cell => cell.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    private void ShowLine(JsonElement topic, JsonElement? open)
    {
        _lineDetails.Children.Clear();
        if (open is not { } line) return;
        var words = WorkspaceTool.Text(Text(line, "line"));
        (words.FontSize, words.LineHeight) = (16, 24);
        _lineDetails.Children.Add(PanelSection.Untitled(PanelRow.Note(Text(line, "speaker")), words));
        bool voiced = Text(line, "audio").Length > 0;
        var path = PanelRow.Note(Text(line, "voicePath"));
        path.TextWrapping = TextWrapping.Wrap;
        _lineDetails.Children.Add(voiced ? new PanelSection("Recorded voice", CreateVoice(line.GetProperty("seconds").GetDouble()), path) : new PanelSection("Recorded voice", PanelRow.Note("No recording for this response.")));
        if (voiced) _lineDetails.Children.Add(CreateSpeaker());
        if (_isMorrowind)
        {
            _lineDetails.Children.Add(new PanelSection("Record", PanelRow.Facts(
            [
                ("Source order", Text(line, "n")), .. Text(line, "story") is { Length: > 0 } story ? [("Story order", story)] : Array.Empty<(string, string)>(),
                .. Text(topic, "id") is { Length: > 0 } id ? [("Topic ID", id)] : Array.Empty<(string, string)>()
            ])));
            foreach (var (title, follow) in new[] { ("When", false), ("Then", true) })
                if (Notes(line, follow) is { Length: > 0 } text) _lineDetails.Children.Add(new PanelSection(title, Line(text)));
            return;
        }
        _lineDetails.Children.Add(new PanelSection("Record", new StackPanel
        {
            Children =
            {
                PanelRow.Facts(("Source order", Text(line, "n"))), Link("Topic", $"{Text(line, "dial")} · {Text(line, "editorId")}"), Link("INFO", Text(line, "info")),
                PanelRow.Facts(("Response number", Text(line, "response")), ("Quest", Text(topic, "quest")), ("Flags", Text(line, "flags")))
            }
        }));
    }

    private static ExplorePropertyRow Link(string label, string value) =>
        new(label, new HyperlinkButton { Content = value, FontSize = 13, MinHeight = 20, Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"] }) { LabelWidth = FactLabelWidth };

    private static StackPanel Links(params string[] names)
    {
        var links = new StackPanel { Spacing = 2 };
        foreach (string name in names) links.Children.Add(WorkspaceTool.Link(name));
        return links;
    }

    private static TextBlock Line(string text)
    {
        var line = WorkspaceTool.Text(text);
        (line.FontSize, line.LineHeight) = (13, 20);
        return line;
    }

    // A line with one recording opens it. Several stand in one row above the player, and none is taken for granted.
    private PanelSection CreateAudio()
    {
        var state = PanelRow.Note(SampleNames.Get("dialogue.voice"));
        var audio = new PanelSection("Dialogue audio", state);
        if (!_choosesVoice)
        {
            audio.Items.Add(CreateVoice(4.7));
            audio.ShowBadge("Matched", TableStatusSeverity.Success);
            return audio;
        }
        var recordings = new ComboBox { PlaceholderText = "Choose…", Items = { "Voice archive", "Loose file" } };
        state.Text = "2 recordings match.";
        audio.Items.Add(PanelRow.Entry("Recording", recordings));
        audio.ShowBadge("Choose a file", TableStatusSeverity.Warning);
        recordings.SelectionChanged += (_, _) =>
        {
            state.Text = $"{recordings.SelectedItem} · {SampleNames.Get("dialogue.voice")}";
            audio.ShowBadge("Matched", TableStatusSeverity.Success);
            if (audio.Items.Count == 2) audio.Items.Add(CreateVoice(4.7));
        };
        return audio;
    }

    // Where the recording was looked for. Every change searches again by itself.
    private PanelSection CreateSourceDetails()
    {
        string[] names = ["FalloutNV.esm", "DeadMoney.esm", "OldWorldBlues.esm"];
        var plugins = new PanelSection($"Plugins · 1 of {names.Length} checked", folds: true, open: false,
            [.. names.Select(static (name, i) => WorkspaceTool.Check(name, on: i == 0))]) { Margin = new Thickness(-WorkspaceMetrics.Inset, 0, -WorkspaceMetrics.Inset, 0) };
        var again = WorkspaceTool.Command("Search again");
        again.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new PanelSection("Source details", folds: true, open: _choosesVoice,
            PanelRow.Facts(("INFO", Text(_play, "infoId") + " · 1 of 1"), ("Voice type", SampleNames.Get("dialogue.voice")), ("Owner", names[0])),
            PanelRow.Entry("Language", WorkspaceTool.Choice("English", "French")), plugins, WorkspaceTool.Check("Include a loose file", on: _choosesVoice), again);
    }

    // A made-up tone stands for the recording, which stays out of the sample.
    private NativeMediaPreview CreateVoice(double seconds)
    {
        var voice = WorkspaceVoice.Create(_localization, seconds);
        _voices.Add(voice);
        return voice.View;
    }

    private PanelSection CreateSpeaker()
    {
        var speaker = WorkspaceTool.Choice(SampleNames.Get("dialogue.speakerRow"));
        AutomationProperties.SetName(speaker, "Speaker");
        var still = WorkspaceTool.Still(_site, "speaker");
        if (still is not null) still.Stretch = Stretch.Uniform;
        // The viewer's own background goes on beside the picture.
        var stage = new Border
        {
            Height = 150, Child = still, Style = (Style)Application.Current.Resources["WorkspaceStageStyle"], Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x1A, 0x1A, 0x2E))
        };
        var section = new PanelSection("Speaker preview", speaker, stage);
        section.ShowBadge("Ready", TableStatusSeverity.Success);
        return section;
    }
}
