// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Dialogue;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Records;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Dialogue tab over the concept's dialogue sample: tables or speakers, a topic's lines, and the selected line.</summary>
internal sealed class WorkspaceDialogue : IAsyncDisposable
{
    private readonly Dictionary<(string Table, int Line), JsonElement> _recordings = [];
    private readonly LocalizationController _localization;
    private readonly DialogueWorkspace _view = new();
    private readonly RecordView _fields = new();
    private readonly TextBlock _caption = Text("BodyStrongTextBlockStyle"), _spoken = Text("BodyTextBlockStyle"), _when = Text("BodyTextBlockStyle");
    private readonly StackPanel _reading = new() { Spacing = 6 };
    private readonly Grid _footer = new() { RowSpacing = 8 };
    private readonly StackPanel _speech = new();
    private readonly WorkspaceVoiceFile _voice;
    private readonly HashSet<string> _voiced = [];
    private readonly Dictionary<string, string> _recordIds = [];
    private ConversationIndex? _index;

    private WorkspaceDialogue(LocalizationController localization)
    {
        _localization = localization;
        _voice = new WorkspaceVoiceFile(localization);
        _view.Initialize(localization);
        _fields.Initialize(localization);
        var when = Text("ExploreMetadataStyle");
        when.Text = "When";
        foreach (var part in new[] { _caption, _spoken, when, _when }) _reading.Children.Add(part);
        var tabs = new PanelTabs(localization, "Dialogue.Line");
        tabs.Add("reading", _ => "Selected line", _reading);
        tabs.Add("fields", _ => "Fields", _fields);
        tabs.Pages.Height = 176;
        _footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(tabs.Pages, 1);
        _footer.Children.Add(tabs.Strip);
        _footer.Children.Add(tabs.Pages);
        var mode = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Items = { "Table", "Speaker" }, SelectedIndex = 0 }.Named("Browse by");
        mode.SelectionChanged += (_, _) => Browse(mode.SelectedIndex == 1);
        _view.BrowseCommands = mode;
        _view.HideColumns(ConversationLinesColumns.ThenId, ConversationLinesColumns.VoiceId);
        _view.BrowseSelectionChanged += (_, node) => Open(node);
        _view.LineSelectionChanged += (_, row) => Show(row);
    }

    internal static async Task<(WorkspaceDialogue Owner, DialogueWorkspace View)> CreateAsync(string site, LocalizationController localization, string game, int? line = null, bool archive = false)
    {
        var owner = new WorkspaceDialogue(localization);
        await using var stream = File.OpenRead(Path.Combine(site, "models", "amt-dialogue", game + ".json"));
        using var json = await JsonDocument.ParseAsync(stream);
        owner._index = owner.Read(json.RootElement, archive);
        if (!archive) await owner.ReadRecordingsAsync(Path.Combine(site, "models", "amt-records", game + ".json"));
        owner.Browse(bySpeaker: false);
        var start = new ConversationKey(json.RootElement.GetProperty("start").GetString()!);
        var chosen = line is null ? null : owner._index.Topic(start)?.Lines.FirstOrDefault(item => item.Origin?.Row == line)?.Key;
        owner._view.Loaded += async (_, _) => await owner._view.OpenTopicAsync(start, chosen);
        return (owner, owner._view);
    }

    public async ValueTask DisposeAsync()
    {
        _view.Dispose();
        await _voice.DisposeAsync();
    }

    // The voice files belong to the same folder's records.
    private async Task ReadRecordingsAsync(string path)
    {
        if (!File.Exists(path)) return;
        await using var stream = File.OpenRead(path);
        using var json = await JsonDocument.ParseAsync(stream);
        foreach (var file in json.RootElement.EnumerateObject())
        {
            if (file.Value.ValueKind != JsonValueKind.Object || !file.Value.TryGetProperty("voice", out var voice) || voice.ValueKind != JsonValueKind.Object) continue;
            string table = voice.GetProperty("tablePath").GetString()!.Replace('/', '\\');
            foreach (var row in voice.GetProperty("rows").EnumerateArray()) _recordings[(table, row.GetProperty("lineIndex").GetInt32())] = row.Clone();
        }
    }

    private static TextBlock Text(string style) => new()
    {
        Style = (Style)Application.Current.Resources[style], TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
    };

    private static string? Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    // An archive holds the same tables as its folder, each as one of its records.
    private ConversationIndex Read(JsonElement root, bool archive)
    {
        var lines = root.GetProperty("lines");
        var opened = archive ? root.GetProperty("archive") : root;
        if (archive)
        {
            foreach (var record in opened.GetProperty("records").EnumerateObject()) _recordIds[record.Name] = record.Value.GetString()!;
        }
        string path = opened.GetProperty("path").GetString()!;
        return ConversationIndex.Create(new ConversationDocument(new ConversationKey(path), opened.GetProperty(archive ? "name" : "title").GetString()!,
            new ConversationSource(ConversationSourceKind.Folder, path) { Origins = [.. root.GetProperty("origins").EnumerateArray().Select(origin => origin.GetString()!)] })
        {
            BrowseLabels = new("Table", "Speaker"),
            Anchors = [.. root.GetProperty("anchors").EnumerateArray().Select(Anchor)],
            Speakers = [.. root.GetProperty("speakers").EnumerateObject().Select(speaker => new ConversationSpeaker(new ConversationKey(speaker.Name),
                speaker.Value.GetProperty("name").GetString()!, speaker.Value.GetProperty("kind").GetString()!)
            {
                Code = Optional(speaker.Value, "code"), Detail = Optional(speaker.Value, "detail")
            })],
            Topics = [.. root.GetProperty("topics").EnumerateObject().Select(topic => Topic(topic.Value, lines))]
        });
    }

    private string Stored(string path) => _recordIds.ContainsKey(path) ? "dialogue/" + path : path;

    private ConversationAnchor Anchor(JsonElement anchor) =>
        new(new ConversationKey(anchor.GetProperty("key").GetString()!), Stored(anchor.GetProperty("name").GetString()!), anchor.GetProperty("kind").GetString()!)
        {
            Topics = [.. anchor.GetProperty("topics").EnumerateArray().Select(topic => new ConversationKey(topic.GetString()!))],
            Children = [.. anchor.GetProperty("children").EnumerateArray().Select(Anchor)],
            Origin = Optional(anchor, "path") is { } path ? new ConversationOrigin(Stored(path)) : null
        };

    // The sample holds the lines of a few topics. The others keep their count, with lines that have no text.
    private ConversationTopic Topic(JsonElement topic, JsonElement lines)
    {
        string key = topic.GetProperty("key").GetString()!, path = Stored(topic.GetProperty("path").GetString()!);
        if (topic.GetProperty("voicePane").GetBoolean()) _voiced.Add(key);
        bool held = topic.TryGetProperty("rowKeys", out var rows);
        return new ConversationTopic(new ConversationKey(key), topic.GetProperty("name").GetString()!)
        {
            Kind = Optional(topic, "kind"), Detail = Optional(topic, "detail"), EditorId = Optional(topic, "editorId"),
            Lines = held ? [.. rows.EnumerateArray().Select(row => Line(lines.GetProperty(row.GetString()!)))]
                : [.. Enumerable.Range(0, topic.GetProperty("lineCount").GetInt32()).Select(index =>
                    new ConversationLine(new ConversationKey($"{key}:{index}"), new ConversationKey(key)) { Origin = new ConversationOrigin(path) })]
        };
    }

    private ConversationLine Line(JsonElement line) => new(new ConversationKey(line.GetProperty("key").GetString()!), new ConversationKey(line.GetProperty("topic").GetString()!))
    {
        Anchor = new ConversationKey(line.GetProperty("anchor").GetString()!), NumberText = line.GetProperty("numberText").GetString()!,
        Speaker = Optional(line, "speakerKey") is { } speaker ? new ConversationSpeakerRef(Optional(line, "speaker"), Optional(line, "speakerCode"), new ConversationKey(speaker)) : null,
        Parts = [new ConversationPart(1, Optional(line, "spokenText"))],
        Conditions = [.. line.GetProperty("conditions").EnumerateArray().Select(condition => new ConversationCondition(ConversationConditionKind.Unread,
            [.. condition.GetProperty("phrases").EnumerateArray().Select(phrase => new ConversationPhrase(phrase.GetString()!))]) { Label = Optional(condition, "label") })],
        Sections = [.. line.GetProperty("sections").EnumerateArray().Select(section => new RecordSection(section.GetProperty("title").GetString()!,
            [.. section.GetProperty("fields").EnumerateArray().Select(field => new RecordField(field.GetProperty("label").GetString()!, field.GetProperty("value").GetString()!))]))],
        Origin = new ConversationOrigin(Stored(line.GetProperty("source").GetProperty("path").GetString()!)) with { Row = line.GetProperty("source").GetProperty("index").GetInt32() }
    };

    private void Browse(bool bySpeaker)
    {
        if (_index is null) return;
        var strings = _localization.Language.Catalog;
        var tree = bySpeaker ? ConversationSpeakerTree.BySpeaker(_index, ConversationSpeakerLevel.Anchor, false, strings) : ConversationBrowseTree.ByScript(_index, strings);
        _view.SetBrowseSource(new ConversationBrowseSource(tree, _index, _index.Document.Source.Label, true, false, strings));
        Open(null);
    }

    private void Open(ConversationBrowseNode? node)
    {
        var topic = node is { Kind: ConversationBrowseNodeKind.Topic, Key: { } key } ? _index!.Topic(key) : null;
        Show(null);
        string? path = topic?.Lines.FirstOrDefault()?.Origin?.Path;
        _view.ShowTopic(topic?.Name ?? string.Empty, path is not null && _recordIds.TryGetValue(path.Replace("dialogue/", string.Empty, StringComparison.Ordinal), out string? record) ? $"{path} · {record}" : path);
        _view.SetLines(topic is null ? null : new ConversationLinesRows(_index!, [topic.Key], node!.Scope, _localization.Language.Catalog));
        _view.SpeechContent = topic is not null && _voiced.Contains(topic.Key.Value) ? _speech : null;
    }

    private void Show(ConversationLinesRow? row)
    {
        ShowVoice(row?.Line);
        if (row?.Line is not { } line)
        {
            _view.ConversationFooter = null;
            return;
        }
        _caption.Text = "Line " + row.NumberText + (string.IsNullOrWhiteSpace(row.Speaker) ? string.Empty : " · " + row.Speaker);
        _spoken.Text = string.IsNullOrWhiteSpace(row.Text) ? "—" : row.Text;
        _when.Text = string.IsNullOrWhiteSpace(row.When) ? "No conditions listed." : row.When;
        _fields.Show(new RecordDocument(string.Empty, null, line.Sections));
        _view.ConversationFooter = _footer;
    }

    private void ShowVoice(ConversationLine? line)
    {
        _speech.Children.Clear();
        _view.ShowSpeechState(null);
        if (line?.Origin is not { Path: { } table, Row: { } number } || !_recordings.TryGetValue((table, number), out var recording))
        {
            _speech.Children.Add(PanelSection.Untitled(PanelRow.Note(line is null ? "Nothing is selected." : "No voice file.")));
            return;
        }
        var (state, severity, hint) = WorkspaceVoiceFile.State(recording);
        _view.ShowSpeechState(state, severity, hint);
        _speech.Children.Add(PanelSection.Untitled(_voice.Items(recording)));
        _speech.Children.Add(WorkspaceVoiceFile.Details(recording));
    }
}
