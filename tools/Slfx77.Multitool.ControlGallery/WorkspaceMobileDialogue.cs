// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Dialogue;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Dialogue of the phone and PSP games: menu pages or conversation states, followed through their choices.</summary>
/// <remarks>The texts come from the concept's files beside the site, which stay out of Git.</remarks>
internal sealed class WorkspaceMobileDialogue
{
    private readonly LocalizationController _localization;
    private readonly IReadOnlyList<Script> _scripts;
    private readonly bool _isMenu;
    private readonly StackPanel _stage = new();
    private readonly StackPanel _details = new();
    private readonly Button _copy = WorkspaceTool.Command("Copy text");
    private readonly Button _back = WorkspaceTool.Command("Back");
    private readonly Button _forward = WorkspaceTool.Command("Forward");
    private readonly Button _restart = WorkspaceTool.Command("Restart");
    private readonly CheckBox _ids = WorkspaceTool.Check("Show Editor ID");
    private readonly Dictionary<string, (Script Script, Page Page)> _entries = [];
    private readonly List<(Script Script, Page Page)> _visits = [];
    private readonly DocumentWorkspace _page;
    private int _at = -1;

    private WorkspaceMobileDialogue(LocalizationController localization, IReadOnlyList<Script> scripts, bool isMenu)
    {
        (_localization, _scripts, _isMenu) = (localization, scripts, isMenu);
        _page = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            ListTitleKey = Key(isMenu ? "Menus" : "States"), DetailsTitleKey = Key(isMenu ? "Script" : "State"), WrapsTitles = true, StageFills = true,
            Kinds =
            [
                new("page", Key(isMenu ? "ByMenu" : "ByConversation"), Key("Find"), Key(isMenu ? "CountPages" : "CountStates")),
                new("speaker", Key("BySpeaker"), Key("Find"), Key(isMenu ? "CountPages" : "CountStates")),
                new("line", Key("AllLines"), Key("Find"), Key("CountLines"))
            ],
            ListOptions = [_ids], HeadCommands = [_copy], Stage = new ScrollViewer { Content = _stage }, Details = _details,
            Sizes = new WorkspaceColumnSizes(List: 234, Panel: 309, Main: 519)
        }, "Dialogue.Mobile");
        _copy.Click += (_, _) => CodeView.Copy(string.Join("\r\n", _visits[_at].Page.Lines.Select(static line => (line.Target.Length > 0 ? "> " : string.Empty) + line.Text)));
        _back.Click += (_, _) => Move(_at - 1);
        _forward.Click += (_, _) => Move(_at + 1);
        _restart.Click += (_, _) => Move(0);
        _ids.Click += (_, _) => List(_page.List.Selected?.Id);
        _page.List.SelectionChanged += (_, _) =>
        {
            _visits.Clear();
            _at = -1;
            var (script, page) = _entries[_page.List.Selected!.Id];
            Visit(script, page);
        };
        var first = _scripts[0];
        var start = first.Pages.First(page => page.Key == first.Start);
        List("page " + start.Key);
        Visit(first, start);
    }

    /// <summary>Opens the first game's menus or the second one's conversations.</summary>
    internal static async Task<DocumentWorkspace> CreateAsync(string site, LocalizationController localization, bool isMenu)
    {
        var scripts = (await WorkspaceTool.ReadAsync(site, "models", "mobile-dialogue.json")).EnumerateArray().Select(Script.Read).Where(script => script.Member == "SMNU" == isMenu);
        return new WorkspaceMobileDialogue(localization, [.. scripts], isMenu)._page;
    }

    private static string Key(string name) => "Workspace.MobileDialogue." + name;

    // Every page stands in the list by its script and by its speaker, which these games don't name, and every line on its own.
    private void List(string? selected)
    {
        List<WorkspaceEntry> entries = [];
        _entries.Clear();
        foreach (string kind in new[] { "page", "speaker", "line" })
        {
            foreach (var script in _scripts)
            {
                string group = string.Join(" · ", new[] { kind == "speaker" ? "Speaker unknown" : string.Empty, script.Title, _ids.IsChecked == true ? script.Editor : string.Empty }.Where(static part => part.Length > 0));
                foreach (var page in script.Pages.Where(static page => !page.IsEnd))
                {
                    var rows = kind == "line" ? page.Lines.Select(line => (Id: $"line {page.Key} {line.Number}", line.Text, Detail: (string?)page.Title)) : [(kind + " " + page.Key, page.Title, null)];
                    foreach (var (id, title, detail) in rows)
                    {
                        _entries[id] = (script, page);
                        entries.Add(new WorkspaceEntry(id, title, detail, kind) { Group = group });
                    }
                }
            }
        }
        _page.List.SetEntries(entries);
        _page.List.Selected = entries.Find(entry => entry.Id == selected);
    }

    private void Visit(Script script, Page page)
    {
        _visits.RemoveRange(_at + 1, _visits.Count - _at - 1);
        _visits.Add((script, page));
        Move(_at + 1);
    }

    private void Move(int index)
    {
        _at = index;
        var (script, page) = _visits[index];
        (_back.IsEnabled, _restart.IsEnabled, _forward.IsEnabled, _copy.IsEnabled) = (index > 0, index > 0, index + 1 < _visits.Count, page.Lines.Count > 0);
        _page.ShowName(page.Title, script.Title);
        ShowPage(script, page);
        ShowDetails(script, page);
    }

    private void ShowPage(Script script, Page page)
    {
        // The history's buttons move to the new page's section.
        foreach (var button in new[] { _back, _forward, _restart }) (button.Parent as Panel)?.Children.Clear();
        _stage.Children.Clear();
        var choices = page.Lines.Where(static line => line.Target.Length > 0).ToList();
        string spoken = string.Join('\n', page.Lines.Where(static line => line.Target.Length == 0).Select(static line => line.Text));
        List<UIElement> said = spoken.Length > 0 ? [new LineQuote { Text = spoken }] : [];
        if (page.IsEnd) said.Add(PanelRow.Note("The menu closes."));
        else if (page.Next.Length > 0 && choices.Count == 0) said.Add(PanelRow.Note("Conversation ended."));
        if (said.Count > 0) _stage.Children.Add(PanelSection.Untitled([.. said]));
        if (choices.Count > 0)
        {
            var replies = new ReplyList { IsNumbered = true };
            replies.Show([.. choices.Select(static line => new DialogueReply(line.Text))]);
            replies.Chosen += (_, index) => Visit(script, script.Pages.First(next => next.Key == choices[index].Target));
            _stage.Children.Add(new PanelSection(_isMenu ? "Menu choices" : "Replies", replies));
        }
        var path = PanelRow.Note(string.Join(" › ", _visits.Take(_at + 1).Select(static visit => visit.Page.Title)));
        path.TextWrapping = TextWrapping.Wrap;
        _stage.Children.Add(new PanelSection("Conversation history", path, WorkspaceTool.Row(_back, _forward, _restart)));
    }

    private void ShowDetails(Script script, Page page)
    {
        _details.Children.Clear();
        _details.Children.Add(PanelSection.Untitled(PanelRow.Facts(
        [
            (_isMenu ? "Script" : "Conversation", script.Title), ("Source", script.Member), ("Speaker", "Unknown"),
            .. page.Next.Length == 0 ? Array.Empty<(string, string)>() : [("Next state", page.Next == "255" ? "None stored (255)" : "State " + page.Next)]
        ])));
        if (page.Hint.Length > 0)
            _details.Children.Add(new PanelSection(_isMenu ? "Condition" : "Entry", [Words(page.Hint), .. page.Rule.Length > 0 ? new UIElement[] { PanelRow.Note(page.Rule) } : []]));
        if (page.Actions.Count > 0)
            _details.Children.Add(new PanelSection("Stored actions", [.. page.Actions.Select(static action => Words(action, isCode: true))]));
        if (page.Lines.Count > 0)
            _details.Children.Add(new PanelSection(_isMenu ? "Statements and callbacks" : "Text keys and targets",
                PanelRow.Facts([.. page.Lines.Select(line => (_isMenu ? "Line " + line.Number : char.ToUpperInvariant(line.Number[0]) + line.Number[1..], line.Detail))])));
        if (script.Opening.Count > 0) _details.Children.Add(new PanelSection("Opening script", [.. script.Opening.Select(PanelRow.Note)]));
    }

    private static TextBlock Words(string text, bool isCode = false)
    {
        var words = WorkspaceTool.Text(text);
        (words.FontSize, words.LineHeight) = (13, 20);
        if (isCode) words.FontFamily = new FontFamily("Consolas");
        return words;
    }

    private sealed record Script(string Title, string Editor, string Member, string Start, IReadOnlyList<string> Opening, IReadOnlyList<Page> Pages)
    {
        internal static Script Read(JsonElement script) => new(Of(script, "title"), Of(script, "editor"), Of(script, "member"), Of(script, "start"), Texts(script, "opening"),
            [.. script.GetProperty("pages").EnumerateArray().Select(Page.Read)]);
    }

    private sealed record Page(string Key, string Title, string Hint, string Rule, string Next, bool IsEnd, IReadOnlyList<Line> Lines, IReadOnlyList<string> Actions)
    {
        internal static Page Read(JsonElement page) => new(Of(page, "key"), Of(page, "title"), Of(page, "hint"), Of(page, "rule"), Of(page, "nextTalk"), page.GetProperty("end").GetBoolean(),
            [.. page.GetProperty("lines").EnumerateArray().Select(static line => new Line(Of(line, "number"), Of(line, "text"), Of(line, "detail"), Of(line, "target")))], Texts(page, "actions"));
    }

    private sealed record Line(string Number, string Text, string Detail, string Target);

    private static string Of(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : string.Empty;

    private static IReadOnlyList<string> Texts(JsonElement element, string name) => [.. element.GetProperty(name).EnumerateArray().Select(static text => text.GetString()!)];
}
