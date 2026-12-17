// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ScenePhase(int Number, string Name, string[] Lines, SceneReply[] Choices);
    private sealed record SceneReply(string Slot, string[] Labels, string[] Lines, int? Challenge);

    private BrowserWorkspace SceneTimeline(ScenePhase[] phases)
    {
        var view = Workspace("DialogueScene", "Scene timeline", "Response", .38, .56);
        var player = Options("Dialogue.Scene.Player", "Player variant", ["Male player", "Female player"]);
        var title = Label("", "ExploreSectionHeadingStyle");
        AutomationProperties.SetAutomationId(title, "Dialogue.Scene.Title");
        view.PreviewHeader = Label("LighthouseDialogue · SCEN 00C088B5", "ExploreMetadataStyle");
        var body = new StackPanel { Spacing = 10 };
        var scroll = Scroll(body);
        var result = new StackPanel { Spacing = 10 };
        var detailScroll = Scroll(result);
        view.PreviewContent = WithToolbar(Column(title, player), scroll);
        view.InspectorContent = detailScroll;
        var trail = new Stack<(int Phase, int Slot)>();
        int phase = 8, slot = 0;
        bool syncing = false;
        var back = new Button { Content = "Back" };
        ListView timeline = null!;
        timeline = Picker(phases.Select(PhaseTitle), i =>
        {
            if (!syncing) { Visit(i, 0); }
        });
        for (int i = 0; i < phases.Length; i++)
        {
            var step = phases[i];
            var row = (ListViewItem)timeline.Items[i];
            var subtitle = step.Name.Length > 0 ? step.Name : step.Choices.Length > 0 ? "Player dialogue" :
                step.Number == 9 ? "Start scene" : "KeeperAlias";
            row.Content = new StackPanel
            {
                Children = { Label($"Phase {step.Number}"), Label(subtitle, "ExploreMetadataStyle") }
            };
            AutomationProperties.SetAutomationId(row, "Dialogue.Scene.Phase." + step.Number);
        }
        back.Click += (_, _) =>
        {
            if (trail.TryPop(out var previous)) { Select(previous.Phase, previous.Slot); }
        };
        var start = Command("Start scene", () => Visit(0, 0));
        view.BrowserContent = WithToolbar(Column(Label("001_LighthouseArrival", "ExploreMetadataStyle"),
            ToolBar(back, start)), timeline);
        player.SelectionChanged += (_, _) => Draw();
        Select(8, 0);
        return view;

        static string PhaseTitle(ScenePhase step) =>
            $"Phase {step.Number}" + (string.IsNullOrEmpty(step.Name) ? "" : " · " + step.Name);

        void Visit(int index, int choice)
        {
            if ((index, choice) == (phase, slot)) { return; }
            trail.Push((phase, slot));
            Select(index, choice);
        }

        void Select(int index, int choice)
        {
            phase = index;
            slot = choice;
            syncing = true;
            timeline.SelectedIndex = index;
            syncing = false;
            timeline.ScrollIntoView(timeline.SelectedItem);
            Draw();
        }

        IEnumerable<string> ForPlayer(string[] lines)
        {
            string mark = player.SelectedIndex == 1 ? "[F]" : "[M]";
            foreach (string text in lines)
            {
                bool spoken = text.StartsWith("You [", StringComparison.Ordinal);
                var line = spoken ? text[4..] : text;
                if (line.StartsWith("[M]", StringComparison.Ordinal) || line.StartsWith("[F]", StringComparison.Ordinal))
                {
                    if (line.StartsWith(mark, StringComparison.Ordinal))
                    {
                        yield return (spoken ? "You: " : "") + line[3..].TrimStart(':', ' ');
                    }
                }
                else { yield return text; }
            }
        }

        void Continue(int destination)
        {
            var go = Command($"Continue to phase {destination}", () => Visit(destination, 0));
            AutomationProperties.SetAutomationId(go, "Dialogue.Scene.Continue");
            result.Children.Add(go);
        }

        void AddOverview()
        {
            var overview = new Expander
            {
                Header = "All scene phases", HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            AutomationProperties.SetAutomationId(overview, "Dialogue.Scene.Overview");
            overview.Expanding += (_, _) =>
            {
                if (overview.Content is not null) { return; }
                var rows = new StackPanel { Spacing = 10 };
                foreach (var step in phases)
                {
                    var heading = Command(PhaseTitle(step), () => Visit(step.Number, 0));
                    rows.Children.Add(heading);
                    foreach (string text in ForPlayer(step.Lines)) { rows.Children.Add(SpokenLine(text)); }
                    for (int i = 0; i < step.Choices.Length; i++)
                    {
                        int index = i;
                        var reply = step.Choices[i];
                        string text = reply.Labels[player.SelectedIndex == 1 && reply.Labels.Length > 1 ? 1 : 0];
                        var branch = Command(text, () => Visit(step.Number, index));
                        branch.Content = Label(reply.Slot + " · " + text);
                        branch.Style = StyleFor("ExploreDialogueChoiceStyle");
                        rows.Children.Add(branch);
                    }
                }
                overview.Content = rows;
            };
            body.Children.Add(overview);
        }

        void Draw()
        {
            var step = phases[phase];
            back.IsEnabled = trail.Count > 0;
            title.Text = PhaseTitle(step);
            body.Children.Clear();
            result.Children.Clear();
            scroll.ChangeView(null, 0, null, true);
            detailScroll.ChangeView(null, 0, null, true);
            foreach (var text in ForPlayer(step.Lines)) { body.Children.Add(SpokenLine(text)); }
            if (step.Choices.Length == 0)
            {
                view.InspectorHeader = Label("Scene action", "ExploreSectionHeadingStyle");
                result.Children.Add(ExplorePropertyRow.Text("Alias", "KeeperAlias"));
                result.Children.Add(ExplorePropertyRow.Text("Quest", "00C088C0"));
                if (phase < 9) { Continue(phase + 1); }
                AddOverview();
                return;
            }

            var options = new StackPanel { Style = StyleFor("ExploreDialogueChoicesStyle") };
            for (int i = 0; i < step.Choices.Length; i++)
            {
                int index = i;
                var choice = step.Choices[i];
                string prompt = choice.Labels[player.SelectedIndex == 1 && choice.Labels.Length > 1 ? 1 : 0];
                var button = Command(prompt, () => Visit(phase, index));
                button.Style = StyleFor("ExploreDialogueChoiceStyle");
                button.Content = new StackPanel
                {
                    Children =
                    {
                        Label(choice.Slot, "ExploreMetadataStyle"),
                        Label(prompt, i == slot ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle")
                    }
                };
                AutomationProperties.SetName(button, choice.Slot + " · " + prompt);
                AutomationProperties.SetAutomationId(button, "Dialogue.Scene.Reply." + choice.Slot);
                if (i == slot && Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent) &&
                    accent is Microsoft.UI.Xaml.Media.Brush brush)
                {
                    button.BorderBrush = brush;
                    button.BorderThickness = new Thickness(2, 0, 0, 0);
                }
                options.Children.Add(button);
            }
            body.Children.Add(options);
            AddOverview();
            var selected = step.Choices[slot];
            view.InspectorHeader = Label(selected.Slot + " response", "ExploreSectionHeadingStyle");
            if (selected.Challenge is int level)
            {
                result.Children.Add(ExplorePropertyRow.Text("Speech challenge", level.ToString(System.Globalization.CultureInfo.CurrentCulture)));
            }
            bool success = false;
            foreach (var text in ForPlayer(selected.Lines))
            {
                if (text.StartsWith("if GetSpeechChallengeSuccessLevel", StringComparison.Ordinal))
                {
                    success = true;
                    result.Children.Add(Label("Speech check passed", "BodyStrongTextBlockStyle"));
                    result.Children.Add(SpokenLine(text));
                    continue;
                }
                if (success && !text.StartsWith("ends this scene", StringComparison.Ordinal))
                {
                    success = false;
                    result.Children.Add(Label("Speech check failed", "BodyStrongTextBlockStyle"));
                }
                const string jump = "then phase ";
                if ((text.StartsWith(jump, StringComparison.Ordinal) ||
                    text.StartsWith("(no answer), then phase ", StringComparison.Ordinal)) &&
                    int.TryParse(text[(text.IndexOf(jump, StringComparison.Ordinal) + jump.Length)..], out int next))
                {
                    if (text.StartsWith('(')) { result.Children.Add(Label("No answer", "ExploreMetadataStyle")); }
                    Continue(next);
                }
                else { result.Children.Add(SpokenLine(text)); }
            }
        }
    }
}
