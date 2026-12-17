// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Dialogue;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Fallout 4's Dialogue page: the phases of a scene, the player's four answers and what each one leads to.</summary>
/// <remarks>The texts come from the concept's files beside the site, which stay out of Git.</remarks>
internal sealed partial class WorkspaceBethesdaScene : IAsyncDisposable
{
    private const int Opens = 8;
    private readonly Phase[] _phases;
    private readonly StackPanel _stage = new();
    private readonly StackPanel _details = new();
    private readonly ComboBox _player = WorkspaceTool.Choice("Male player", "Female player");
    private readonly DocumentWorkspace _page;
    private Phase _open;

    private sealed record Answer(string Slot, string[] Labels, string? Challenge, string[] Lines);

    private sealed record Phase(int Number, string Name, string[] Lines, Answer[] Answers)
    {
        internal string Title => Number == 10 ? "Walk away" : "Phase " + Number.ToString(CultureInfo.CurrentCulture);

        internal string Caption => Name.Length > 0 ? Name : Answers.Length > 0 ? "Player dialogue" : Number == 9 ? "Start scene" : "CodsworthAlias";
    }

    private WorkspaceBethesdaScene(LocalizationController localization, Phase[] phases)
    {
        (_phases, _open) = (phases, phases[Opens]);
        _player.Width = 130;
        AutomationProperties.SetName(_player, "Player variant");
        _page = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            ListTitleKey = "Workspace.Dialogue.Timeline", DetailsTitleKey = "Workspace.Dialogue.Response", WrapsTitles = true, StageFills = true,
            Kinds = [new WorkspaceEntryKind("phases", "Workspace.Dialogue.Phases", "Workspace.Dialogue.FindPhase", "Workspace.Dialogue.CountPhases")],
            HeadCommands = [_player], Stage = new ScrollViewer { Content = _stage }, Details = _details,
            Sizes = new WorkspaceColumnSizes(List: 234, Panel: 309, Main: 519)
        }, "Dialogue.Scene");
        List<WorkspaceEntry> entries = [.. phases.Select(static phase => new WorkspaceEntry(phase.Number.ToString(CultureInfo.InvariantCulture), phase.Title, phase.Caption, "phases"))];
        _page.List.SetEntries(entries);
        _page.List.Selected = entries[Opens];
        _page.List.SelectionChanged += (_, _) => Show(_phases.First(phase => phase.Number.ToString(CultureInfo.InvariantCulture) == _page.List.Selected!.Id));
        _player.SelectionChanged += (_, _) => Show(_open);
        Show(_open);
    }

    /// <summary>Reads the concept's scene and opens it at the phase with the player's answers.</summary>
    internal static async Task<(WorkspaceBethesdaScene Owner, ModePages View)> CreateAsync(string site, LocalizationController localization)
    {
        var data = await WorkspaceTool.ReadAsync(site, "models", "bethesda-dialogue-data.json");
        var owner = new WorkspaceBethesdaScene(localization,
        [
            .. data.GetProperty("scene").EnumerateArray().Select(static phase => new Phase(phase.GetProperty("number").GetInt32(), phase.GetProperty("name").GetString()!,
                Texts(phase, "lines"), [.. phase.GetProperty("choices").EnumerateArray().Select(static answer => new Answer(answer.GetProperty("slot").GetString()!,
                    Texts(answer, "labels"), answer.TryGetProperty("challenge", out var challenge) ? challenge.ToString() : null, Texts(answer, "lines")))]))
        ]);
        var view = new ModePages(localization, "Dialogue");
        view.Add("scene", "Workspace.Dialogue.Scene", () => owner._page);
        return (owner, view);
    }

    public ValueTask DisposeAsync()
    {
        _page.Dispose();
        return ValueTask.CompletedTask;
    }

    private bool Female => _player.SelectedIndex == 1;

    private static string[] Texts(JsonElement element, string name) => [.. element.GetProperty(name).EnumerateArray().Select(static text => text.GetString()!)];

    private string Label(Answer answer) => answer.Labels[Female && answer.Labels.Length > 1 ? 1 : 0];

    // A line marked for the other player is left out, and the mark goes.
    private IEnumerable<string> Shown(string[] lines) => lines.Select(static line => (Line: line, Mark: Variant().Match(line)))
        .Where(line => !line.Mark.Success || line.Mark.Groups["who"].Value == (Female ? "F" : "M"))
        .Select(static line => !line.Mark.Success ? line.Line : (line.Mark.Groups["you"].Success ? "You: " : string.Empty) + line.Line[line.Mark.Length..]);

    private void Show(Phase phase)
    {
        _open = phase;
        _page.ShowName(phase.Title + (phase.Name.Length > 0 ? " · " + phase.Name : string.Empty), SampleNames.Get("scene.name"));
        _stage.Children.Clear();
        string[] lines = [.. Shown(phase.Lines)];
        if (lines.Length > 0) _stage.Children.Add(PanelSection.Untitled([.. lines.Select(static line => WorkspaceTool.Prose(line))]));
        if (phase.Answers.Length > 0)
        {
            var answers = new SlotList("Player choices", "Dialogue.Scene.Answers");
            answers.SelectionChanged += (_, index) => ShowAnswer(phase.Answers[index]);
            answers.Show([.. phase.Answers.Select(answer => new DialogueSlot(answer.Slot, Label(answer)))]);
            _stage.Children.Add(answers);
        }
        else
        {
            _details.Children.Clear();
            _details.Children.Add(PanelSection.Untitled([PanelRow.Facts(("Alias", SampleNames.Get("scene.alias")), ("Quest", SampleNames.Get("scene.quest"))),
                .. phase.Number < 9 ? [Continue(phase.Number + 1)] : Array.Empty<UIElement>()]));
        }
        _stage.Children.Add(new PanelSection("All scene phases", folds: true, open: false, Timeline()));
    }

    private void ShowAnswer(Answer answer)
    {
        _details.Children.Clear();
        List<UIElement> items = [];
        string? title = null;
        if (answer.Challenge is not null) items.Add(PanelRow.Facts(("Speech challenge", answer.Challenge)));
        foreach (string line in Shown(answer.Lines))
        {
            if (answer.Challenge is not null && line.StartsWith("if GetSpeechChallengeSuccessLevel", StringComparison.Ordinal))
            {
                Close("Speech check passed");
                continue;
            }
            if (title == "Speech check passed" && !line.StartsWith("ends this scene", StringComparison.Ordinal)) Close("Speech check failed");
            var jump = Jump().Match(line);
            if (jump.Success)
            {
                items.Add(Continue(int.Parse(jump.Groups["phase"].Value, CultureInfo.InvariantCulture)));
                continue;
            }
            var words = WorkspaceTool.Prose(line);
            if (line.StartsWith("You:", StringComparison.Ordinal)) (words.FontSize, words.LineHeight) = (16, 24);
            items.Add(words);
        }
        Close(null);

        void Close(string? next)
        {
            if (items.Count > 0) _details.Children.Add(title is null ? PanelSection.Untitled([.. items]) : new PanelSection(title, [.. items]));
            items.Clear();
            title = next;
        }
    }

    private HyperlinkButton Continue(int phase) => Link("Continue to phase " + phase.ToString(CultureInfo.CurrentCulture), phase);

    private HyperlinkButton Link(string text, int phase)
    {
        var link = new HyperlinkButton { Content = text, Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"] };
        link.Click += (_, _) =>
        {
            _page.List.Selected = _page.List.Shown.FirstOrDefault(entry => entry.Id == phase.ToString(CultureInfo.InvariantCulture));
            Show(_phases[phase]);
        };
        return link;
    }

    private StackPanel Timeline()
    {
        var rows = new StackPanel();
        foreach (var phase in _phases)
        {
            var answers = new StackPanel();
            foreach (var answer in phase.Answers) answers.Children.Add(Link(answer.Slot + " · " + Label(answer), phase.Number));
            rows.Children.Add(new ExplorePropertyRow(phase.Title, phase.Answers.Length > 0 ? answers : WorkspaceTool.Prose(string.Join(' ', Shown(phase.Lines)))) { LabelWidth = 112 });
        }
        return rows;
    }

    [GeneratedRegex(@"^(?<you>You )?\[(?<who>[MF])\]:?\s*")]
    private static partial Regex Variant();

    [GeneratedRegex(@"^(\(no answer\), )?then phase (?<phase>\d+)")]
    private static partial Regex Jump();
}
