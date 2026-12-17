// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record MobileScript(string Title, string Editor, string Member, string Start,
        string[] Opening, MobilePage[] Pages);
    private sealed record MobilePage(string Key, string Title, string Hint, string Rule, string NextTalk,
        bool End, MobileLine[] Lines, string[] Actions);
    private sealed record MobileLine(string Number, string Text, string Detail, string Target);

    // The gallery reads a bounded, text-only projection of the two formats. Targets
    // are scoped to the source script. Neither conditions nor actions run here.
    private FrameworkElement MobileDialogue(DialogueSource source)
    {
        bool menu = source.Platform == "N-Gage";
        const string id = "Dialogue.Mobile.";
        if (source.Empty)
        {
            var empty = Label(menu ? "No menu pages were found in this source." :
                "No conversation states were found in this prototype.");
            AutomationProperties.SetAutomationId(empty, id + "Empty");
            return new Border { Padding = new Thickness(16), Child = Column(empty,
                Label("Use Open file or Open folder to choose another source.", "ExploreMetadataStyle")) };
        }

        var scripts = Read<MobileScript[]>("MobileDialogue").Where(s => (s.Member == "SMNU") == menu).ToArray();
        var view = Workspace("MobileDialogue", menu ? "Menu pages" : "Conversation states",
            menu ? "Script details" : "State details", .58, .70);
        static TextBlock Hint(string text) => Label(text, "ExploreMetadataStyle");
        static TextBlock Heading(string text) => Label(text, "BodyStrongTextBlockStyle");
        var search = new TextBox { PlaceholderText = "Find dialogue", MinWidth = 0 };
        AutomationProperties.SetName(search, "Find dialogue");
        AutomationProperties.SetAutomationId(search, id + "Search");
        var browse = new ComboBox { ItemsSource = new[] { menu ? "Menu" : "Conversation", "NPC", "All lines" },
            SelectedIndex = 0, MinWidth = 0 };
        AutomationProperties.SetName(browse, "Browse by");
        var editor = ToolCheck("Show Editor ID", false);
        var count = Hint("");
        var entries = new ListView { SelectionMode = ListViewSelectionMode.Single };
        AutomationProperties.SetAutomationId(entries, id + "Topics");
        view.BrowserContent = WithToolbar(Column(search, ToolBar(Label("Browse by"), browse), editor, count), entries);

        var history = new List<(MobileScript Script, MobilePage Page)>();
        int cursor = -1;
        bool updating = false;
        var back = new Button { Content = "Step back" };
        var forward = new Button { Content = "Forward" };
        var restart = new Button { Content = "Restart" };
        back.Click += (_, _) => Move(cursor - 1);
        forward.Click += (_, _) => Move(cursor + 1);
        restart.Click += (_, _) => Move(0);
        AutomationProperties.SetAutomationId(back, id + "Back");
        AutomationProperties.SetAutomationId(forward, id + "Forward");
        AutomationProperties.SetAutomationId(restart, id + "Restart");
        view.PreviewHeader = ToolBar(back, forward, restart);

        void Visit(MobileScript script, MobilePage page, bool start)
        {
            if (start) cursor = -1;
            history.RemoveRange(cursor + 1, history.Count - cursor - 1);
            history.Add((script, page));
            Move(cursor + 1);
        }

        void Move(int index)
        {
            if (index < 0 || index >= history.Count) return;
            cursor = index;
            var (script, page) = history[index];
            back.IsEnabled = restart.IsEnabled = index > 0;
            forward.IsEnabled = index + 1 < history.Count;
            var title = Label(page.Title, "ExploreSectionHeadingStyle");
            AutomationProperties.SetAutomationId(title, id + "Page");
            var body = Column(Hint(script.Title), title);
            var details = Column(Heading(script.Title), Hint(script.Member), Label("Speaker unknown"));
            if (page.Hint.Length > 0)
            {
                details.Children.Add(Heading(menu ? "Condition" : "Entry"));
                details.Children.Add(Label(page.Hint));
            }
            if (page.Rule.Length > 0) details.Children.Add(Hint(page.Rule));
            if (page.End) body.Children.Add(Label("This callback closes the menu."));
            var speech = new StackPanel { Spacing = 5 };
            var quote = new Border { Child = speech, Padding = new Thickness(14, 12, 14, 12),
                BorderThickness = new Thickness(3, 0, 0, 0) };
            if (Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent))
                quote.BorderBrush = accent as Microsoft.UI.Xaml.Media.Brush;
            if (Application.Current.Resources.TryGetValue("ExplorePaneBrush", out var fill))
                quote.Background = fill as Microsoft.UI.Xaml.Media.Brush;
            bool choices = false;
            var transcript = new List<string>();
            int reply = 0;
            foreach (var line in page.Lines)
            {
                bool choice = line.Target.Length > 0;
                transcript.Add((choice ? "> " : "") + line.Text);
                if (choice)
                {
                    if (!choices) body.Children.Add(Heading(menu ? "Menu choices" : "Replies"));
                    choices = true;
                    var destination = script.Pages.Single(p => p.Key == line.Target);
                    var button = Command(line.Text, () => Visit(script, destination, false));
                    button.Content = Label(line.Text);
                    button.HorizontalAlignment = HorizontalAlignment.Stretch;
                    button.HorizontalContentAlignment = HorizontalAlignment.Left;
                    AutomationProperties.SetName(button, line.Text);
                    AutomationProperties.SetAutomationId(button, id + "Reply" + ++reply);
                    body.Children.Add(button);
                }
                else
                {
                    var text = Label(line.Text);
                    text.IsTextSelectionEnabled = true;
                    text.FontSize = 17;
                    if (speech.Children.Count == 0) body.Children.Add(quote);
                    speech.Children.Add(text);
                }
            }
            if (page.NextTalk.Length > 0)
            {
                details.Children.Add(Heading("Next conversation"));
                details.Children.Add(Label(page.NextTalk == "255" ? "No stored next state (255)" : "State " + page.NextTalk));
                if (!choices) body.Children.Add(Label("Conversation ends here."));
            }
            if (page.Actions.Length > 0)
            {
                details.Children.Add(Heading("Stored actions"));
                foreach (string action in page.Actions) details.Children.Add(Label(action));
            }
            if (page.Lines.Length > 0)
            {
                details.Children.Add(Heading(menu ? "Statements and callbacks" : "Text keys and targets"));
                foreach (var line in page.Lines)
                    details.Children.Add(Hint((menu ? "Line " : "") + line.Number + " · " + line.Detail));
                var result = Hint("");
                body.Children.Add(Command("Copy text", () =>
                {
                    try
                    {
                        var data = new DataPackage();
                        data.SetText(string.Join("\r\n", transcript));
                        Clipboard.SetContent(data);
                        result.Text = "Text copied.";
                    }
                    catch (Exception error) { result.Text = error.Message; }
                }));
                body.Children.Add(result);
            }
            if (script.Opening.Length > 0)
            {
                details.Children.Add(Heading("Opening script"));
                foreach (string line in script.Opening) details.Children.Add(Hint(line));
            }
            if (menu) details.Children.Add(Hint("The game evaluates conditions and runs the stored actions."));
            view.PreviewContent = Scroll(body);
            view.InspectorContent = Scroll(details);
        }

        void RefreshTopics()
        {
            updating = true;
            entries.Items.Clear();
            bool lines = browse.SelectedIndex == 2;
            string query = search.Text.Trim();
            int matches = 0;
            var first = history[0].Page;
            foreach (var script in scripts)
            {
                bool added = false;
                foreach (var page in script.Pages.Where(p => !p.End))
                {
                    string common = $"{script.Title} {script.Editor} {page.Title} {page.Hint} {page.Rule} " +
                        string.Join(" ", page.Actions);
                    var rows = page.Lines.Where(row => $"{common} {row.Text} {row.Detail}"
                        .Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (rows.Length == 0) continue;
                    if (!added)
                    {
                        string name = browse.SelectedIndex == 1 ? "Speaker unknown · " + script.Title : script.Title;
                        if (editor.IsChecked == true) name += " · " + script.Editor;
                        entries.Items.Add(new ListViewItem { Content = Heading(name), IsHitTestVisible = false,
                            IsEnabled = false, Padding = new Thickness(4) });
                        added = true;
                    }
                    foreach (var line in rows)
                    {
                        string name = lines ? line.Text : page.Title;
                        var item = new ListViewItem { Content = lines ? Column(Label(name), Hint(page.Title)) : Label(name),
                            Tag = (script, page), Padding = new Thickness(10, 4, 6, 4) };
                        AutomationProperties.SetName(item, name);
                        entries.Items.Add(item);
                        if (page == first && entries.SelectedIndex < 0) entries.SelectedItem = item;
                        matches++;
                        if (!lines) break;
                    }
                }
            }
            count.Text = matches switch
            {
                0 => "No matches. Try another search.",
                1 => lines ? "1 line" : "1 topic",
                _ => $"{matches} " + (lines ? "lines" : "topics")
            };
            updating = false;
        }

        entries.SelectionChanged += (_, _) =>
        {
            if (!updating && entries.SelectedItem is ListViewItem { Tag: ValueTuple<MobileScript, MobilePage> target })
                Visit(target.Item1, target.Item2, true);
        };
        search.TextChanged += (_, _) => RefreshTopics();
        browse.SelectionChanged += (_, _) => RefreshTopics();
        editor.Checked += (_, _) => RefreshTopics();
        editor.Unchecked += (_, _) => RefreshTopics();
        Visit(scripts[0], scripts[0].Pages.Single(p => p.Key == scripts[0].Start), true);
        RefreshTopics();
        return view;
    }
}
