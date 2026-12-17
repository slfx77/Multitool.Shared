// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ResponseTopic(string Name, string Id, string Quest, string? Scope, ResponseLine[] Rows);
    private sealed record ResponseLine(int N, int? Story, string Line, string Speaker, string? Flags, string[] Notes,
        string? Script, string? Info, string? Response, string? Voice, string? Audio, bool Excerpt)
    {
        private static bool IsEffect(string text) => text.StartsWith("Journal:", StringComparison.Ordinal) ||
            text.StartsWith("Choice ", StringComparison.Ordinal) || text.StartsWith("->", StringComparison.Ordinal);

        public string When => string.Join("\n", Notes.Where(n => !IsEffect(n)));
        public string Then => string.Join("\n", Notes.Where(IsEffect).Prepend(Script).Where(s => !string.IsNullOrEmpty(s)));
    }

    private ReviewWavePlayer? _dialogueVoice;
    private BrowserWorkspace? _voicePane;

    private void UpdateDialogueVoice()
    {
        _dialogueVoice?.SetActive(!_galleryClosing && _wasDialogue && _explore.IsHostActive &&
            _explore.SelectedView == "data" && _tabs.SelectedKey == "Dialogue" && !_booksActive && !InSkyrim &&
            _voicePane is { IsLoaded: true, InspectorPanel.IsCollapsed: false });
    }

    private void CloseDialogueVoice()
    {
        if (_dialogueVoice is null) return;
        _releasePreview = Task.WhenAll(_releasePreview, _dialogueVoice.DisposeAsync().AsTask());
        _dialogueVoice = null;
        _voicePane = null;
    }

    private BrowserWorkspace ResponseLines(ResponseTopic[] topics)
    {
        bool morrowind = ReferenceEquals(topics, _dialogueLibrary.Value.Mw);
        var view = Workspace("DialogueLines", "Topics", "Response details", .38, .52);
        view.Loaded += (_, _) => UpdateDialogueVoice();
        view.Unloaded += (_, _) => { if (view == _voicePane) _dialogueVoice?.SetActive(false); };
        view.InspectorPanel.CollapsedChanged += (_, _) => UpdateDialogueVoice();
        var table = new ItemTable();
        table.Gallery.ItemsView.Padding = new Thickness(0, 8, 0, 8);
        _tables.Add(table);
        var search = new TextBox { PlaceholderText = "Filter lines" };
        var order = new DropDownButton { Content = "Order" };
        var chooseColumns = new DropDownButton { Content = "Columns" };
        var saveOne = new Button { Content = "Export selected", IsEnabled = false };
        var save = new Button { Content = "Export visible rows" };
        bool saving = false;
        var status = Label("", "ExploreMetadataStyle");
        var grid = new Grid { RowSpacing = 8 };
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var count = Label("", "ExploreMetadataStyle");
        count.VerticalAlignment = VerticalAlignment.Center;
        var footer = ToolBar(count, saveOne, save, status);
        Grid.SetRow(footer, 1);
        grid.Children.Add(table);
        grid.Children.Add(footer);
        var scope = Label("", "ExploreMetadataStyle");
        view.PreviewHeader = ToolBar(scope, order, chooseColumns);
        AutomationProperties.SetAutomationId(order, "Dialogue.Lines.Order");
        AutomationProperties.SetAutomationId(chooseColumns, "Dialogue.Lines.Columns");
        AutomationProperties.SetAutomationId(saveOne, "Dialogue.Lines.ExportSelected");
        view.PreviewContent = WithToolbar(search, grid);
        AutomationProperties.SetAutomationId(search, "Dialogue.Lines.Search");
        AutomationProperties.SetAutomationId(table, "Dialogue.Lines");
        AutomationProperties.SetAutomationId(save, "Dialogue.Lines.Export");
        ItemTableBinding<ConversationLinesRow>? binding = null;
        search.TextChanged += (_, _) => binding?.Projection.SetSearch(search.Text);
        var browse = Options("Dialogue.Lines.Browse", "Browse responses by",
            morrowind ? ["Topics", "Speakers", "Journals"] : ["Topics", "Quests"]);
        view.BrowserHeader = browse;
        browse.SelectionChanged += (_, _) => RebuildList();
        RebuildList();

        void RebuildList()
        {
            var items = GroupResponses(topics, browse.SelectedItem as string ?? "Topics");
            string Caption(ResponseTopic item) => item.Scope ?? item.Quest;
            var list = Picker(items.Select(t => t.Name + " · " + Caption(t)), i => OpenTopic(items[i]));
            for (int i = 0; i < items.Length; i++)
            {
                var topic = items[i];
                ((ListViewItem)list.Items[i]).Content = new StackPanel
                {
                    Children =
                    {
                        Label(topic.Name),
                        Label($"{Caption(topic)} · {topic.Rows.Length}", "ExploreMetadataStyle")
                    }
                };
            }
            var find = TopicPicker(view, list, "DialogueLines");
            find.PlaceholderText = browse.SelectedIndex == 0 ? "Find a topic" : "Find a group or topic";
            list.SelectedIndex = 0;
        }

        save.Click += async (_, _) => await ExportRowsAsync(false);
        saveOne.Click += async (_, _) => await ExportRowsAsync(true);

        void UpdateExport()
        {
            saveOne.IsEnabled = !saving && binding?.SelectedItem?.Line != null;
            save.IsEnabled = !saving && binding?.Projection.Rows.Any(r => r.Item.Line != null) == true;
        }

        async Task ExportRowsAsync(bool selectedOnly)
        {
            static string Csv(string[] cells) => string.Join(",", cells.Select(v => "\"" + v.Replace("\"", "\"\"") + "\""));
            if (binding is null || saving) return;
            var projection = binding.Projection;
            var shown = projection.Columns.Where(c => c.Visible).ToArray();
            var catalog = _localization.Language.Catalog;
            var headings = shown.Select(c => catalog.GetString(c.CaptionKey)).ToArray();
            var selected = binding.SelectedItem;
            var lines = projection.Rows.Where(r => r.Item.Line is not null && (!selectedOnly || r.Item == selected))
                .Select(r => Csv(shown.Select(c =>
                c.Text?.Invoke(r.Item) ?? c.Value(r.Item)?.ToString() ?? "").ToArray())).Prepend(Csv(headings)).ToArray();
            if (lines.Length == 1) { status.Text = "No matching rows."; return; }
            saving = true;
            UpdateExport();
            try
            {
                var file = await _picker.PickSaveFileAsync(selectedOnly ? "dialogue-response.csv" : "dialogue-lines.csv", "CSV", [".csv"]);
                if (file is null || _galleryClosing) { return; }
                await File.WriteAllLinesAsync(file, lines, System.Text.Encoding.UTF8);
                if (!_galleryClosing) { status.Text = $"Saved {lines.Length - 1} rows"; }
            }
            catch (Exception ex)
            {
                if (!_galleryClosing) { status.Text = ex.Message; }
            }
            finally
            {
                saving = false;
                if (!_galleryClosing) UpdateExport();
            }
        }
        return view;

        async void OpenTopic(ResponseTopic topic)
        {
            if (view == _voicePane) CloseDialogueVoice();
            view.InspectorContent = null;
            var key = new ConversationKey("topic");
            var originals = new Dictionary<ConversationKey, ResponseLine>();
            var lines = new List<ConversationLine>();
            foreach (var entry in topic.Rows)
            {
                var id = new ConversationKey(lines.Count.ToString(CultureInfo.InvariantCulture));
                originals.Add(id, entry);
                lines.Add(new ConversationLine(id, key)
                {
                    NumberText = entry.N.ToString(CultureInfo.CurrentCulture),
                    StoryOrder = entry.Story,
                    Speaker = new ConversationSpeakerRef(entry.Speaker),
                    Parts = [new ConversationPart(1, entry.Line)],
                    Conditions = entry.When.Length > 0
                        ? [new ConversationCondition(ConversationConditionKind.Test, [new ConversationPhrase(entry.When)])] : [],
                    Effects = entry.Then.Length > 0 ? [new ConversationEffect(entry.Then, IsCode: true)] : []
                });
            }

            // Use the same grouped projection and initial chronology as Bethesda's DialogueLinesView.
            var source = new ConversationSource(ConversationSourceKind.File, _dialogueSource.File);
            var document = new ConversationDocument(key, topic.Name, source)
            {
                Topics = [new ConversationTopic(key, topic.Name) { Lines = lines }]
            };
            var rows = new ConversationLinesRows(ConversationIndex.Create(document), [key], null, _localization.Language.Catalog);
            bool story = topic.Rows.Any(r => r.Story.HasValue);
            ResponseLine? Original(ConversationLinesRow row) => row.Line is { } line ? originals[line.Key] : null;
            var columns = ConversationLinesColumns.Create(showSpeaker: true, showStoryOrder: story).Select(c => c.Id switch
            {
                ConversationLinesColumns.NumberId => new TableColumn<ConversationLinesRow>(c.Id, c.CaptionKey, c.Kind,
                    r => Original(r)?.N ?? r.Number) { Width = c.Width, Text = c.Text },
                ConversationLinesColumns.LineId => c with { MinWidth = 160 },
                ConversationLinesColumns.VoiceId => new TableColumn<ConversationLinesRow>(c.Id, c.CaptionKey,
                    TableColumnKind.Text, r => Original(r)?.Voice) { Visible = topic.Rows.Any(t => t.Voice is not null) },
                _ => c
            }).ToList();
            if (!morrowind || topic.Rows.Any(r => !string.IsNullOrEmpty(r.Flags)))
            {
                columns.Add(new TableColumn<ConversationLinesRow>("flags", "Gallery.Column.Flags",
                    TableColumnKind.Text, r => Original(r)?.Flags));
            }

            var initialSort = story ? new TableSort(ConversationLinesColumns.StoryOrderId, true) : TableSort.None;
            status.Text = "";
            search.Text = "";
            scope.Text = topic.Name;
            search.PlaceholderText = "Filter lines";
            var active = table.Bind(columns, rows, ConversationLinesColumns.Options(null, initialSort), _localization,
                searchFields: r => ConversationLinesColumns.SearchFields(r)
                    .Concat([r.NumberText, Original(r)?.Flags, Original(r)?.Voice, Original(r)?.Story?.ToString(CultureInfo.CurrentCulture)]));
            binding = active;
            ConfigureLineMenus(order, chooseColumns, active, columns, story);
            void UpdateCount()
            {
                int shown = active.Projection.Rows.Count(r => r.Item.Line is not null);
                count.Text = $"{shown} of {lines.Count} responses";
                UpdateExport();
            }
            active.Projection.ProjectionChanged += (_, _) => UpdateCount();
            UpdateCount();
            void Show(ConversationLinesRow? row)
            {
                if (_galleryClosing || active != binding) return;
                if (view == _voicePane) CloseDialogueVoice();
                UpdateExport();
                InspectLine(view, topic, row is null ? null : Original(row));
            }
            try
            {
                await active.ExpandAllAsync();
                if (_galleryClosing || binding != active) { return; }
                var first = active.Projection.Rows.Select(r => r.Item).FirstOrDefault(r => r.Line is not null);
                active.SelectedItem = first;
                Show(first);
                active.SelectionChanged += (_, row) => Show(row);
                active.ItemActivated += (_, row) =>
                {
                    if (_galleryClosing || active != binding || Original(row)?.Audio == null) return;
                    if (active.SelectedItem != row) active.SelectedItem = row;
                    view.InspectorPanel.SetCollapsed(false);
                    UpdateDialogueVoice();
                    if (view == _voicePane) _dialogueVoice?.Play();
                };
            }
            catch (Exception ex)
            {
                if (!_galleryClosing && binding == active) { status.Text = ex.Message; }
            }
        }
    }

    private void InspectLine(BrowserWorkspace view, ResponseTopic topic, ResponseLine? line)
    {
        if (line is null)
        {
            view.InspectorHeader = Label("Response details", "ExploreSectionHeadingStyle");
            view.InspectorContent = Label("No matching response.");
            return;
        }
        view.InspectorHeader = Label("Response details", "ExploreSectionHeadingStyle");
        var speech = SpokenLine(line.Line);
        speech.FontSize = 16;
        var panel = Column(Label(line.Speaker, "ExploreMetadataStyle"), speech);
        if (line.Excerpt) { panel.Children.Add(Label("Excerpt from the captured line", "ExploreMetadataStyle")); }
        void Field(string caption, string? value)
        {
            if (!string.IsNullOrEmpty(value)) { panel.Children.Add(ExplorePropertyRow.Text(caption, value)); }
        }
        if (line.Audio is not null) AddDialogueVoice(view, panel, line.Audio);
        Field("Source order", line.N.ToString(CultureInfo.CurrentCulture));
        Field("Story order", line.Story?.ToString(CultureInfo.CurrentCulture));
        Field("Topic ID", topic.Id);
        Field("INFO", line.Info);
        Field("Response ID", line.Response);
        Field("Flags", line.Flags);
        Field("Voice", line.Voice);
        if (line.When.Length > 0)
        {
            panel.Children.Add(Label("When", "BodyStrongTextBlockStyle"));
            panel.Children.Add(SpokenLine(line.When));
        }
        if (line.Then.Length > 0)
        {
            panel.Children.Add(Label("Then", "BodyStrongTextBlockStyle"));
            panel.Children.Add(SpokenLine(line.Then));
        }
        view.InspectorContent = Scroll(panel);
    }

    private void AddDialogueVoice(BrowserWorkspace view, StackPanel panel, string relative)
    {
        var path = Path.Combine(_artwork ?? "", "demo", "models", Path.GetFileName(relative));
        if (!HasArtwork || !File.Exists(path))
        {
            panel.Children.Add(Label("Recording unavailable in this collection.", "ExploreMetadataStyle"));
            return;
        }
        var message = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(message, "Dialogue.Lines.AudioStatus");
        _voicePane = view;
        _dialogueVoice = new ReviewWavePlayer(this, "Dialogue.Lines.Audio", message);
        panel.Children.Add(Label("Recorded voice", "BodyStrongTextBlockStyle"));
        panel.Children.Add(_dialogueVoice.View);
        panel.Children.Add(message);
        UpdateDialogueVoice();
        _dialogueVoice.LoadRecording(path);
    }
}
