// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Windows.System;
using Windows.UI.Core;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The same response IDs and links drive Play and Flow. A named target with no captured
    // variants stays discoverable in Flow without inventing lines or treating it as an ending.
    private sealed record GoodspringsTopic(string Title, string? Id, GoodspringsVariant[] Variants);
    private sealed record GoodspringsVariant(string Info, string[] Lines, string[][] Conditions, string[]? Choices,
        string? Flags, string? Emotion, string? Note, bool End);

    private Grid NewVegasDialogue()
    {
        var graph = _data.Topics;
        var keys = graph.Keys.ToArray();
        var defaults = graph["greet"].Variants[0].Choices!;
        var view = Workspace("Dialogue", "Conversation topics", "Response details");
        var host = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        var history = new Stack<(string Key, int Line)>();
        var forward = new Stack<(string Key, int Line)>();
        var assumptions = new HashSet<string>();
        var quest = Options("Dialogue.QuestState", "Quest state", ["New game", "The Night Ferry under way"]);
        var blocked = new CheckBox { Content = "Show blocked replies" };
        var back = new Button { Content = "Back" };
        var next = new Button { Content = "Forward" };
        var restart = new Button { Content = "Restart conversation" };
        var path = ToolBar(back, next);
        restart.HorizontalAlignment = HorizontalAlignment.Stretch;
        SelectorBar modes = null!;
        var transcript = new StackPanel { Spacing = 12 };
        var reader = Scroll(transcript);
        var details = new StackPanel { Spacing = 8 };
        var inspector = Scroll(details);
        view.PreviewContent = reader;
        view.InspectorContent = inspector;
        string current = "greet";
        int line = 0;
        bool selecting = false, flow = false;
        ListView list = null!;
        TextBox filter = null!;
        list = Picker(keys.Select(key => graph[key].Title), i =>
        {
            if (!selecting) { Follow(keys[i]); }
        });
        filter = TopicPicker(view, list, "Dialogue");
        BrowserWorkspace? lines = null;
        modes = Choices(DialogueSources[0].Modes, index =>
        {
            if (index == 2)
            {
                host.Content = lines ??= ResponseLines(_dialogueLibrary.Value.Nv);
                return;
            }
            flow = index == 1;
            host.Content = view;
            Draw();
        });
        AutomationProperties.SetAutomationId(modes, "Dialogue.Views");
        for (int i = 0; i < modes.Items.Count; i++)
        {
            AutomationProperties.SetAutomationId(modes.Items[i], "Dialogue.Mode." + DialogueSources[0].Modes[i]);
        }
        view.KeyDown += (_, e) =>
        {
            static bool Held(VirtualKey key) =>
                (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

            if (e.Key != VirtualKey.Back || e.Handled || filter.FocusState != FocusState.Unfocused ||
                Held(VirtualKey.Control) || Held(VirtualKey.Menu)) { return; }
            if (Held(VirtualKey.Shift)) { Step(forward, history); }
            else { Step(history, forward); }
            e.Handled = true;
        };
        back.Click += (_, _) => Step(history, forward);
        next.Click += (_, _) => Step(forward, history);
        restart.Click += (_, _) =>
        {
            history.Clear();
            forward.Clear();
            assumptions.Clear();
            Select("greet", 0);
        };
        quest.SelectionChanged += (_, _) =>
        {
            history.Clear();
            forward.Clear();
            line = 0;
            Draw();
        };
        blocked.Click += (_, _) => Draw();
        Select(current, line);
        return WithToolbar(modes, host);

        void Step(Stack<(string Key, int Line)> from, Stack<(string Key, int Line)> to)
        {
            if (!from.TryPop(out var target)) { return; }
            to.Push((current, line));
            Select(target.Key, target.Line);
        }

        void Follow(string destination, int index = 0)
        {
            history.Push((current, line));
            forward.Clear();
            Select(destination, index);
        }

        void Select(string destination, int index)
        {
            current = destination;
            line = index;
            selecting = true;
            int indexInList = Array.IndexOf(keys, current);
            if (((ListViewItem)list.Items[indexInList]).Visibility == Visibility.Collapsed) { filter.Text = ""; }
            list.SelectedIndex = indexInList;
            selecting = false;
            list.ScrollIntoView(list.SelectedItem);
            Draw();
        }

        GoodspringsVariant? Available(GoodspringsTopic topic) => topic.Variants.FirstOrDefault(v =>
            v.Conditions.All(c => c[0] switch
            {
                "gtg" => quest.SelectedIndex == 1,
                "?" => assumptions.Contains(v.Info),
                _ => true
            }));

        void Draw()
        {
            var topic = graph[current];
            var chosen = Available(topic);
            var shown = chosen ?? topic.Variants.FirstOrDefault();
            reader.ChangeView(null, 0, null, true);
            inspector.ChangeView(null, 0, null, true);
            transcript.Children.Clear();
            details.Children.Clear();
            back.IsEnabled = history.Count > 0;
            next.IsEnabled = forward.Count > 0;
            var type = current == "greet" ? "Greeting" : "Player topic";
            view.PreviewHeader = Label(flow ? "Linked topics" : $"{type} · {topic.Id}", "ExploreMetadataStyle");
            view.InspectorHeader = Label(flow ? "Topic details" : "Response details", "ExploreSectionHeadingStyle");
            transcript.Children.Add(Label(flow ? topic.Title : "Mira Holloway", "ExploreSectionHeadingStyle"));

            void AddHistory()
            {
                static string Short(string text) => text.Length <= 34 ? text : text[..32] + "…";
                string trail = string.Join(" › ", history.Reverse().Where(m => m.Line == 0)
                    .Select(m => m.Key).Append(current).TakeLast(4).Select(k => Short(graph[k].Title)));
                transcript.Children.Add(Label("Conversation history", "BodyStrongTextBlockStyle"));
                transcript.Children.Add(Label(trail, "ExploreMetadataStyle"));
                transcript.Children.Add(path);
            }

            details.Children.Add(ExplorePropertyRow.Text("Topic", topic.Title));
            if (shown is null)
            {
                transcript.Children.Add(Label("This reply is linked by the conversation. Its response is outside the sample."));
                details.Children.Add(restart);
                AddHistory();
                return;
            }
            details.Children.Add(ExplorePropertyRow.Text(flow ? "DIAL" : "INFO", flow ? topic.Id! : shown.Info));
            details.Children.Add(Label("Quest state", "BodyStrongTextBlockStyle"));
            details.Children.Add(quest);
            details.Children.Add(blocked);
            details.Children.Add(restart);
            if (!flow && shown.Lines.Length > 0)
            {
                details.Children.Add(ConversationVoice(shown, Math.Clamp(line, 0, shown.Lines.Length - 1), current == "greet"));
            }
            details.Children.Add(Label("Conditions", "BodyStrongTextBlockStyle"));
            foreach (var variant in topic.Variants)
            {
                if (flow || topic.Variants.Length > 1)
                {
                    details.Children.Add(Label("INFO " + variant.Info, "BodyStrongTextBlockStyle"));
                }
                if (variant.Conditions.Length == 0)
                {
                    details.Children.Add(Label("No conditions", "ExploreMetadataStyle"));
                }
                foreach (var condition in variant.Conditions)
                {
                    if (condition[0] == "?")
                    {
                        var assume = new CheckBox { Content = Label(condition[1]), IsChecked = assumptions.Contains(variant.Info) };
                        AutomationProperties.SetName(assume, "Assume " + condition[1]);
                        assume.Click += (_, _) =>
                        {
                            if (assume.IsChecked == true) { assumptions.Add(variant.Info); }
                            else { assumptions.Remove(variant.Info); }
                            line = 0;
                            Draw();
                        };
                        details.Children.Add(assume);
                    }
                    else { details.Children.Add(Label(condition[1], "ExploreMetadataStyle")); }
                }
                if (variant.Flags is not null) { details.Children.Add(ExplorePropertyRow.Text("Flags", variant.Flags)); }
                if (variant.Emotion is not null) { details.Children.Add(ExplorePropertyRow.Text("Emotion", variant.Emotion)); }
                if (variant.Note is not null) { details.Children.Add(Label(variant.Note, "ExploreMetadataStyle")); }
                if (!flow && variant != shown) { continue; }
                if (flow)
                {
                    transcript.Children.Add(Label("INFO " + variant.Info, "BodyStrongTextBlockStyle"));
                    foreach (var text in variant.Lines) { transcript.Children.Add(SpokenLine(text)); }
                }
                else
                {
                    if (chosen is null) { transcript.Children.Add(Label("Conditions unmet · inspecting a recorded response")); }
                    line = Math.Min(line, variant.Lines.Length - 1);
                    var speech = SpokenLine(variant.Lines[line]);
                    speech.FontSize = 19;
                    var quote = new Border { Child = speech, Padding = new Thickness(14, 12, 14, 12), BorderThickness = new Thickness(3, 0, 0, 0) };
                    if (Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent))
                    {
                        quote.BorderBrush = accent as Microsoft.UI.Xaml.Media.Brush;
                    }
                    if (Application.Current.Resources.TryGetValue("ExplorePaneBrush", out var fill))
                    {
                        quote.Background = fill as Microsoft.UI.Xaml.Media.Brush;
                    }
                    transcript.Children.Add(quote);
                    transcript.Children.Add(Label($"Response {line + 1} of {variant.Lines.Length}", "ExploreMetadataStyle"));
                    if (chosen is null) { continue; }
                    if (line + 1 < variant.Lines.Length)
                    {
                        transcript.Children.Add(Command("Next response", () => Follow(current, line + 1)));
                        continue;
                    }
                }
                if (variant.End) { transcript.Children.Add(Label("Conversation ends", "ExploreMetadataStyle")); }
                else { AddLinks(variant.Choices ?? defaults); }
            }
            AddHistory();
            if (!flow)
            {
                details.Children.Add(Label("Then", "BodyStrongTextBlockStyle"));
                details.Children.Add(Label(shown.End ? "Ends the conversation" : shown.Choices is null
                    ? "Return to the first topics" : $"Offers {shown.Choices.Length} linked replies", "ExploreMetadataStyle"));
            }
            var records = new HyperlinkButton { Content = "Browse New Vegas records" };
            records.Click += (_, _) => _tabs.TrySelect("Records");
            var change = new HyperlinkButton { Content = flow ? "Open topic in Play" : "Inspect topic links" };
            change.Click += (_, _) => modes.SelectedItem = modes.Items[flow ? 0 : 1];
            details.Children.Add(records);
            details.Children.Add(change);
        }

        void AddLinks(string[] links)
        {
            var choices = new StackPanel { Style = StyleFor("ExploreDialogueChoicesStyle") };
            int number = 0;
            foreach (var key in links)
            {
                var target = graph[key];
                bool open = flow || Available(target) is not null;
                if (!open && blocked.IsChecked != true) { continue; }
                string prefix = open ? $"{++number}.  " : "";
                string suffix = open ? "" : target.Variants.Length == 0 ? " · Outside sample" : " · Conditions unmet";
                var choice = Command(target.Title, () => Follow(key));
                choice.IsEnabled = open;
                choice.Content = Label(prefix + target.Title + suffix);
                choice.Style = StyleFor("ExploreDialogueChoiceStyle");
                AutomationProperties.SetName(choice, target.Title);
                choices.Children.Add(choice);
            }
            transcript.Children.Add(Label(flow ? "Linked replies" : "Player replies", "BodyStrongTextBlockStyle"));
            if (!flow) { transcript.Children.Add(Label($"{number} of {links.Length} available", "ExploreMetadataStyle")); }
            if (choices.Children.Count > 0) { transcript.Children.Add(choices); }
            else { transcript.Children.Add(Label("No recorded reply is available. Open Flow to inspect the links.")); }
        }
    }

    private static TextBlock SpokenLine(string text)
    {
        var result = Label(text);
        result.IsTextSelectionEnabled = true;
        return result;
    }
}
