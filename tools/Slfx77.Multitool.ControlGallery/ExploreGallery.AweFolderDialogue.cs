// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Dialogue;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Records;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record DialogueAnchor(string Key, string Name, string Kind, string? Path, string[] Topics, DialogueAnchor[] Children)
    {
        public ConversationAnchor ToAnchor(Func<string, ConversationOrigin> origin) => new(new ConversationKey(Key), Name, Kind)
        {
            Topics = Topics.Select(key => new ConversationKey(key)).ToArray(),
            Children = Children.Select(child => child.ToAnchor(origin)).ToArray(),
            EditorId = Path is null ? null : origin(Path).StringId,
            Origin = Path is null ? null : origin(Path)
        };
    }
    private sealed record DialogueSpeaker(string Key, string Name, string Kind, string? Code, string? Detail);
    private sealed record DialogueCondition(string Label, string[] Phrases);
    private sealed record DialogueSection(string Title, ArchiveFact[] Fields);
    private sealed record DialogueOrigin(string Path, int Index, string? FileId, bool SupportsVoice);
    private sealed record DialogueLine(string Key, string Topic, string Anchor, string NumberText, string? SpokenText,
        string? Speaker, string? SpeakerKey, string? SpeakerCode, DialogueCondition[] Conditions,
        DialogueSection[] Sections, DialogueOrigin Source)
    {
        public ConversationLine ToLine(Func<string, ConversationOrigin> origin) => new(new ConversationKey(Key), new ConversationKey(Topic))
        {
            Anchor = new ConversationKey(Anchor), NumberText = NumberText,
            Speaker = SpeakerKey is null ? null : new ConversationSpeakerRef(Speaker, SpeakerCode, new ConversationKey(SpeakerKey)),
            Parts = [new ConversationPart(1, SpokenText)],
            Conditions = Conditions.Select(c => new ConversationCondition(ConversationConditionKind.Unread,
                c.Phrases.Select(p => new ConversationPhrase(p)).ToArray()) { Label = c.Label }).ToArray(),
            Sections = Sections.Select(s => new RecordSection(s.Title,
                s.Fields.Select(f => new RecordField(f.Label, f.Value)).ToArray())).ToArray(),
            Origin = origin(Source.Path) with { Row = Source.Index }
        };
    }
    private sealed record DialogueTopic(string Key, string Name, string? Kind, string? EditorId, string? Detail,
        string? Path, bool VoicePane, string[] RowKeys);
    private sealed record FolderConversations(string Title, string Path, string[] Origins, DialogueAnchor[] Anchors,
        Dictionary<string, DialogueSpeaker> Speakers, Dictionary<string, DialogueTopic> Topics, Dictionary<string, DialogueLine> Lines)
    {
        public ConversationIndex Index(AweArchiveData? archive)
        {
            var members = archive?.Entries.ToDictionary(e => e.OriginalPath, StringComparer.OrdinalIgnoreCase);
            ConversationOrigin Origin(string path) => members == null ? new(path) :
                new ConversationOrigin(path, members[path].Id) { Module = archive!.Path };
            var root = archive?.Path ?? Path;
            var kind = archive is null ? ConversationSourceKind.Folder : ConversationSourceKind.Archive;
            return ConversationIndex.Create(new ConversationDocument(new ConversationKey(root), archive?.Name ?? Title,
                new ConversationSource(kind, root) { Origins = Origins })
            {
            BrowseLabels = new("Table", "Speaker"),
            Anchors = Anchors.Select(a => a.ToAnchor(Origin)).ToArray(),
            Speakers = Speakers.Values.Select(s => new ConversationSpeaker(new ConversationKey(s.Key), s.Name, s.Kind)
            { Code = s.Code, Detail = s.Detail }).ToArray(),
            Topics = Topics.Values.Select(t => new ConversationTopic(new ConversationKey(t.Key), t.Name)
            {
                Kind = t.Kind, Detail = t.Detail, EditorId = t.EditorId,
                Lines = t.RowKeys.Select(key => Lines[key].ToLine(Origin)).ToArray()
            }).ToArray()
            });
        }

        // The 50 verified Employee tables have the same bytes and order in the cabinet.
        public FolderConversations FromCabinet(AweArchiveData archive)
        {
            string Member(string path) => "dialogue/" + path;
            var paths = Origins.Select(Member).ToArray();
            var actual = archive.Entries.Where(e => paths.Contains(e.OriginalPath, StringComparer.OrdinalIgnoreCase));
            if (!paths.SequenceEqual(actual.Select(e => e.OriginalPath), StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("The cabinet and dialogue table order differ.");
            return this with
            {
                Title = archive.Name,
                Path = archive.Path,
                Origins = paths,
                Anchors = Anchors.Select(a => a with { Name = Member(a.Name), Path = Member(a.Path!) }).ToArray(),
                Topics = Topics.ToDictionary(p => p.Key, p => p.Value with
                {
                    Path = Member(p.Value.Path!), VoicePane = false
                }),
                Lines = Lines.ToDictionary(p => p.Key, p => p.Value with
                {
                    Source = p.Value.Source with { Path = Member(p.Value.Source.Path), FileId = null, SupportsVoice = false }
                })
            };
        }
    }

    private sealed class AweFolderDialogue : IDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly Action _updateSpeech;
        private readonly AweArchiveData? _archive;
        private readonly ComboBox _mode = new();
        private readonly RecordView _fields = new();
        private readonly StackPanel _footer = new() { Spacing = 6 };
        private readonly ResponsiveSelectorBar _detailTabs = new();
        private readonly TextBlock _lineCaption = Label("", "BodyStrongTextBlockStyle");
        private readonly TextBlock _spoken = Label("");
        private readonly TextBlock _when = Label("");
        private readonly StackPanel _reading;
        private readonly ScrollViewer _detailScroll = new()
        {
            HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 208
        };
        private readonly StackPanel _speechPane;
        private DialogueScope? _scope;
        private FolderConversations? _document;
        private ConversationIndex? _index;
        private CancellationTokenSource? _loading;
        private bool _active, _disposed;
        public DialogueWorkspace View { get; } = new();
        public StackPanel Speech { get; } = new() { Spacing = 6 };
        public string? SelectedSpeaker { get; private set; }
        public DialogueOrigin? SelectedVoice { get; private set; }

        public AweFolderDialogue(ExploreGallery gallery, Action updateSpeech, AweArchiveData? archive = null)
        {
            _gallery = gallery; _updateSpeech = updateSpeech; _archive = archive;
            View.Initialize(gallery._localization);
            _fields.Initialize(gallery._localization);
            var prefix = archive == null ? "AweFolderDialogue" : "AweArchiveDialogue";
            _reading = new StackPanel { Spacing = 6, Children = { _lineCaption, _spoken,
                Label("When", "ExploreMetadataStyle"), _when } };
            _spoken.IsTextSelectionEnabled = _when.IsTextSelectionEnabled = true;
            AutomationProperties.SetAutomationId(_lineCaption, prefix + ".LineCaption");
            AutomationProperties.SetAutomationId(_spoken, prefix + ".SpokenText");
            AutomationProperties.SetAutomationId(_when, prefix + ".When");
            AddDetailTab("Selected line", ".Reading");
            AddDetailTab("Fields", ".Fields");
            _detailTabs.SelectedItem = _detailTabs.Items[0];
            _detailTabs.SelectionChanged += (_, _) => ShowDetailTab();
            _footer.Children.Add(_detailTabs);
            _footer.Children.Add(_detailScroll);
            View.SizeChanged += (_, e) => _detailScroll.MaxHeight = Math.Clamp(e.NewSize.Height * .26, 88, 208);
            _speechPane = Column(Speech);
            _speechPane.Padding = new Thickness(12);
            AutomationProperties.SetAutomationId(_mode, prefix + ".Mode");
            _mode.Items.Add("Table"); _mode.Items.Add("Speaker"); _mode.SelectedIndex = 0;
            _mode.SelectionChanged += (_, _) => Browse();
            View.BrowseCommands = _mode;
            View.BrowseSelectionChanged += (_, node) => SelectTopic(node);
            View.LineSelectionChanged += (_, row) =>
            {
                var line = row?.Line;
                SelectedSpeaker = line is null ? null : _document?.Lines[line.Key.Value].Speaker;
                SelectedVoice = line is not null && _document?.Lines[line.Key.Value].Source is { SupportsVoice:true } origin ? origin : null;
                ShowLineDetails(row);
                _updateSpeech();
            };

            void AddDetailTab(string name, string suffix)
            {
                var item = new SelectorBarItem { Text = name, Style = StyleFor("ExploreInlineTabStyle") };
                AutomationProperties.SetAutomationId(item, prefix + suffix);
                _detailTabs.Items.Add(item);
            }
        }

        private void ShowDetailTab()
        {
            _detailScroll.Content = _detailTabs.SelectedItem == _detailTabs.Items[1] ? _fields : _reading;
            _detailScroll.ChangeView(null, 0, null, true);
        }

        private void ShowLineDetails(ConversationLinesRow? row)
        {
            _fields.Show(row?.Line is { } line ? new RecordDocument("", null, line.Sections) : null);
            if (row?.Line is null)
            {
                View.ConversationFooter = null;
                _lineCaption.Text = _spoken.Text = _when.Text = "";
                return;
            }

            _lineCaption.Text = "Line " + row.NumberText +
                (string.IsNullOrWhiteSpace(row.Speaker) ? "" : " · " + row.Speaker);
            _spoken.Text = string.IsNullOrWhiteSpace(row.Text) ? "—" : row.Text;
            // Preserve the original condition text, including zeroes and script commands.
            _when.Text = string.IsNullOrWhiteSpace(row.When) ? "No conditions listed." : row.When;
            View.ConversationFooter = _footer;
            ShowDetailTab();
        }

        public void Open(DialogueScope? scope)
        {
            _loading?.Cancel();
            _loading = null; _scope = scope; _document = null; _index = null;
            View.SetBrowseSource(null);
            SelectTopic(null);
            if (_active && scope?.Model is not null) Load(scope);
        }
        public void SetActive(bool active)
        {
            _active = active;
            if (active && _document is null && _loading is null && _scope?.Model is not null) Load(_scope);
        }

        private async void Load(DialogueScope scope)
        {
            using var owner = new CancellationTokenSource();
            _loading = owner;
            try
            {
                var path = Path.Combine(_gallery._artwork!, "demo", "models", "awe-folder-dialogue", scope.Model!);
                var (document, index) = await Task.Run(() =>
                {
                    using var input = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
                    var doc = JsonSerializer.Deserialize<FolderConversations>(input, JsonSerializerOptions.Web)
                        ?? throw new InvalidDataException("Missing conversations.");
                    owner.Token.ThrowIfCancellationRequested();
                    if (_archive is not null) doc = doc.FromCabinet(_archive);
                    return (doc, doc.Index(_archive));
                }, owner.Token);
                if (owner.IsCancellationRequested || _disposed) return;
                _document = document; _index = index; Browse();
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!_disposed && !owner.IsCancellationRequested) View.ShowTopic(e.Message); }
            finally { if (ReferenceEquals(_loading, owner)) _loading = null; }
        }

        private void Browse()
        {
            if (_index is null) return;
            var strings = _gallery._localization.Language.Catalog;
            var tree = _mode.SelectedIndex == 1 ? ConversationSpeakerTree.BySpeaker(_index, ConversationSpeakerLevel.Anchor, false, strings)
                : ConversationBrowseTree.ByScript(_index, strings);
            View.SetBrowseSource(new ConversationBrowseSource(tree, _index, _index.Document.Source.Label, true, false, strings));
            SelectTopic(null);
        }

        private void SelectTopic(ConversationBrowseNode? node)
        {
            var topic = node?.Kind == ConversationBrowseNodeKind.Topic && node.Key is { } key ? _index?.Topic(key) : null;
            SelectedVoice = null; SelectedSpeaker = null;
            ShowLineDetails(null);
            var origin = topic?.Lines.FirstOrDefault()?.Origin;
            View.ShowTopic(topic?.Name ?? "", origin?.StringId is { } id ? $"{origin.Path} · {id}" : origin?.Path);
            View.SetLines(topic is null || _index is null ? null : new ConversationLinesRows(_index, [topic.Key], node?.Scope, _gallery._localization.Language.Catalog));
            View.SpeechContent = topic is not null && _document!.Topics[topic.Key.Value].VoicePane ? _speechPane : null;
            _updateSpeech();
        }
        public void Dispose()
        {
            _disposed = true; _loading?.Cancel();
            View.Dispose();
        }
    }
}
