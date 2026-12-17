// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record DialogueSource(string Game, string File, string Folder, string[] Modes,
        string Platform = "PC", bool Empty = false);
    private static readonly DialogueSource[] DialogueSources =
    [
        new(Game, "FalloutNV.esm", "Fallout New Vegas/Data", ["Play", "Flow", "Lines"]),
        new("The Elder Scrolls III: Morrowind", "Morrowind.esm", "Morrowind/Data Files", ["Lines"]),
        new("Fallout 4", "Fallout4.esm", "Fallout 4/Data", ["Scene"]),
        new("The Elder Scrolls V: Skyrim", "Skyrim.esm", "Skyrim/Data", ["Views"]),
        new("The Elder Scrolls Travels: Shadowkey", "6r51.app", "Shadowkey/6r51", ["Menus"], "N-Gage"),
        new("The Elder Scrolls Travels: Oblivion", "iND-TESTO270407.chd", "Oblivion/2007-04-27", ["Conversation"], "PSP"),
        new("The Elder Scrolls Travels: Shadowkey", "No menus (sample)", "Shadowkey/No menus (sample)", ["Menus"], "N-Gage", true),
        new("The Elder Scrolls Travels: Oblivion", "iND-TESTO090606.chd", "Oblivion/2006-06-09", ["Conversation"], "PSP", true)
    ];

    private sealed record DialogueLibrary(ResponseTopic[] Nv, ResponseTopic[] Mw, ScenePhase[] Scene);
    private readonly Lazy<DialogueLibrary> _dialogueLibrary = new(() => Read<DialogueLibrary>("BethesdaDialogue"));
    private DialogueSource _dialogueSource = DialogueSources[0];
    private bool _dialogueFolder, _wasDialogue;
    private Action? _changeDialogue;

    private bool DialoguePicker(FrameworkElement anchor, bool folder, Func<Task> browse)
    {
        if (_booksActive || _explore.SelectedView != "data" || _tabs.SelectedKey != "Dialogue")
        {
            return false;
        }
        var menu = new MenuFlyout();
        foreach (var source in DialogueSources)
        {
            var item = new MenuFlyoutItem { Text = folder ? source.Folder : source.File };
            AutomationProperties.SetAutomationId(item, "Dialogue.Source." + source.File);
            item.Click += (_, _) => ShowDialogueSource(source, folder);
            menu.Items.Add(item);
        }
        var other = new MenuFlyoutItem { Text = folder ? "Browse for folder…" : "Browse for file…" };
        other.Click += async (_, _) => await browse();
        menu.Items.Add(other);
        menu.ShowAt(anchor);
        return true;
    }

    // Skyrim has separate Records, Dialogue and Dialogue Views tabs. Keep the other
    // samples mounted in their original host so returning restores the last selection.
    private SkyrimReview? _skyrim;
    private bool InSkyrim => _dialogueSource.Modes[0] == "Views";

    private void ShowDialogueSource(DialogueSource source, bool folder)
    {
        RestoreDataTabs();
        if (_dialogueSource != source) _dialogueVoice?.SetActive(false);
        _dialogueFolder = folder;
        _dialogueSource = source;
        if (_header.Toolbar?.ContextContent is InfoBar notice) notice.IsOpen = false;
        if (InSkyrim)
        {
            _skyrim ??= DialogueViewsSample();
            if (_skyrim is not null)
            {
                _explore.DataContent = _skyrim.Tabs;
                _skyrim.Tabs.TrySelect("Views");
            }
            else
            {
                _explore.DataContent = MissingModel();
            }
        }
        else
        {
            if (!ReferenceEquals(_explore.DataContent, _tabs)) _explore.DataContent = _tabs;
            _changeDialogue?.Invoke();
        }
        UpdateTerminalHeader();
    }

    private void LeaveSkyrim()
    {
        if (InSkyrim) ShowDialogueSource(DialogueSources[0], false);
    }

    private void UpdateSkyrimPath()
    {
        if (!InSkyrim || _skyrim is null || _explore.SelectedView != "data") return;
        _header.Toolbar!.SourcePath = _dialogueFolder ? _dialogueSource.Folder : _skyrim.Source;
    }

    private bool UpdateDialogueHeader(bool inData)
    {
        if (inData && !_booksActive && _tabs.SelectedKey == "Dialogue")
        {
            _wasDialogue = true;
            UpdateDialogueVoice();
            _header.SourceLabel = _dialogueSource.Game;
            _header.PlatformLabel = _dialogueSource.Platform;
            _header.Toolbar!.SourcePath = _dialogueFolder ? _dialogueSource.Folder : _dialogueSource.File;
            UpdateSkyrimPath();
            if (_orderCommand is not null) { _orderCommand.IsEnabled = _dialogueSource == DialogueSources[0]; }
            return true;
        }
        if (_wasDialogue)
        {
            _wasDialogue = false;
            _dialogueVoice?.SetActive(false);
            if (_orderCommand is not null) { _orderCommand.IsEnabled = true; }
            if (inData)
            {
                _header.SourceLabel = Game;
                _header.PlatformLabel = "PC";
                _header.Toolbar!.SourcePath = "FalloutNV.esm";
            }
        }
        return false;
    }

    private ContentControl Dialogue()
    {
        var host = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        var pages = new Dictionary<DialogueSource, FrameworkElement>();
        _changeDialogue = () =>
        {
            if (!pages.TryGetValue(_dialogueSource, out var page))
            {
                page = _dialogueSource.Modes[0] switch
                {
                    "Menus" or "Conversation" => MobileDialogue(_dialogueSource),
                    "Lines" => ResponseLines(_dialogueLibrary.Value.Mw),
                    "Scene" => SceneTimeline(_dialogueLibrary.Value.Scene),
                    _ => NewVegasDialogue()
                };
                if (_dialogueSource.Modes.Length == 1 && _dialogueSource.Platform == "PC")
                {
                    var strip = Choices(_dialogueSource.Modes, _ => { });
                    AutomationProperties.SetAutomationId(strip, "Dialogue.Views");
                    page = WithToolbar(strip, page);
                }
                pages.Add(_dialogueSource, page);
            }
            host.Content = page;
            UpdateDialogueVoice();
        };
        _changeDialogue();
        return host;
    }

    private static TextBox TopicPicker(BrowserWorkspace view, ListView list, string id)
    {
        var filter = new TextBox { PlaceholderText = "Find a topic", MinWidth = 0 };
        AutomationProperties.SetAutomationId(filter, "Gallery." + id + ".SearchSources");
        filter.TextChanged += (_, _) =>
        {
            foreach (ListViewItem item in list.Items)
            {
                item.Visibility = AutomationProperties.GetName(item).Contains(filter.Text, StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible : Visibility.Collapsed;
            }
        };
        view.BrowserContent = WithToolbar(filter, list);
        return filter;
    }
}
