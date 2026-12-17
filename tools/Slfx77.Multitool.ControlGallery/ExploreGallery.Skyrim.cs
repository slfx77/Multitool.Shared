// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.Core.Navigation;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Only records in the sample's index are destinations. An authored ID, an
    // editor name or a link in a response alone cannot establish a record.
    private sealed class SkyrimReview
    {
        private sealed record Visit(string Tab, string Id);
        private readonly ViewIndex _data;
        private readonly ExploreGallery _gallery;
        // This instance owns one immutable catalog and its navigation lifetime.
        private const long CatalogGeneration = 1;
        private readonly RecordNavigationHistory<Visit> _history = new();
        private readonly List<(Button Back, Button Forward)> _buttons = [];
        private readonly Dictionary<string, Action<string>> _select = [];
        private readonly Dictionary<string, string> _current = [];
        private Action<string>? _showDiagram;
        private string _source = "Skyrim.esm";
        public DataTabHost Tabs { get; } = new();

        public SkyrimReview(ExploreGallery gallery, ViewIndex data)
        {
            _gallery = gallery;
            _data = data;
            var first = data.Records.First(p => HasDialogue(p.Value)).Key;
            if (data.Records.TryGetValue("020026B8", out var initial) && HasDialogue(initial)) first = "020026B8";
            _current["Records"] = _current["Dialogue"] = first;
            _current["Views"] = "";
        }

        private static bool HasDialogue(ViewRecord row) => row is { Type: "DIAL", Responses.Length: > 0 };
        private static string Plugin(string id) => id.StartsWith("02", StringComparison.Ordinal) ? "HNT.esm" : "Skyrim.esm";
        private string Name(string id) => _data.Records.TryGetValue(id, out var row)
            ? row.Name ?? row.Editor ?? row.Lines?.FirstOrDefault(line => line.Length > 0) ?? id : id;
        public string Source => Tabs.SelectedKey is "Records" or "Dialogue" ? Plugin(_current[Tabs.SelectedKey]) : _source;

        public void DiagramChanged(string file, string id)
        {
            _source = file;
            _current["Views"] = id;
            _gallery.UpdateSkyrimPath();
        }

        public void Initialize(BrowserWorkspace diagram, Action<string> showDiagram)
        {
            _showDiagram = showDiagram;
            diagram.BrowserHeader = History("Views");
            Tabs.Initialize(_gallery._localization);
            Tabs.SetTabs([
                new("Records", "Data.Tab.Records", () => Browser(false)),
                new("Dialogue", "Data.Tab.Dialogue", () => Browser(true)),
                new("Views", "Gallery.DialogueViews", () => diagram)
            ]);
            Tabs.TrySelect("Views");
            Tabs.SelectionChanged += (_, _) => _gallery.UpdateSkyrimPath();
        }

        private StackPanel History(string tab)
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var back = Command("Back", () => Move(false));
            var forward = Command("Forward", () => Move(true));
            AutomationProperties.SetAutomationId(back, $"Skyrim.{tab}.Back");
            AutomationProperties.SetAutomationId(forward, $"Skyrim.{tab}.Forward");
            bar.Children.Add(back);
            bar.Children.Add(forward);
            _buttons.Add((back, forward));
            RefreshHistory();
            return bar;
        }

        private void RefreshHistory()
        {
            foreach (var (back, forward) in _buttons)
            {
                back.IsEnabled = _history.BackCount > 0;
                forward.IsEnabled = _history.ForwardCount > 0;
            }
        }

        private Visit Current => new(Tabs.SelectedKey!, _current[Tabs.SelectedKey!]);

        private void Move(bool forward)
        {
            Visit? target;
            if (forward) _history.TryForward(Current, CatalogGeneration, out target);
            else _history.TryBack(Current, CatalogGeneration, out target);
            if (target is not null) VisitPage(target);
        }

        private void Open(string tab, string id)
        {
            if (tab != "Views" && (!_data.Records.TryGetValue(id, out var row) ||
                (tab == "Dialogue" && !HasDialogue(row)))) return;
            var target = new Visit(tab, id);
            if (target == Current) return;
            _history.Push(Current, CatalogGeneration);
            VisitPage(target);
        }

        private void VisitPage(Visit target)
        {
            _current[target.Tab] = target.Id;
            Tabs.TrySelect(target.Tab);
            if (target.Tab == "Views") _showDiagram?.Invoke(target.Id);
            else _select[target.Tab](target.Id);
            _gallery.UpdateSkyrimPath();
            RefreshHistory();
        }

        public FrameworkElement Reference(string id, string? caption = null, bool dialogue = false)
        {
            if (!_data.Records.TryGetValue(id, out var row))
                return Label(id + " · No matching record in this sample.", "ExploreMetadataStyle");
            var tab = dialogue && HasDialogue(row) ? "Dialogue" : "Records";
            var text = caption ?? Name(id);
            var link = new HyperlinkButton
            {
                Content = Label(text), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(2, 3, 2, 3)
            };
            AutomationProperties.SetAutomationId(link, $"Skyrim.Open.{tab}.{id}");
            AutomationProperties.SetName(link, text + " · " + id);
            ToolTipService.SetToolTip(link, $"{Plugin(id)} · {row.Type} · {id}");
            link.Click += (_, _) => Open(tab, id);
            return link;
        }

        private BrowserWorkspace Browser(bool talk)
        {
            var tab = talk ? "Dialogue" : "Records";
            var view = _gallery.Workspace("Skyrim." + tab, tab, talk ? "Topic details" : "Related records", .5, .6);
            view.BrowserHeader = History(tab);
            string[] types = ["DLVW", "QUST", "DLBR", "DIAL", "INFO", "NPC_"];
            var kind = Options("Skyrim.Kind", "Record type", ["Dialogue views", "Quests", "Branches", "Topics", "Responses", "Speakers"]);
            var find = new TextBox { PlaceholderText = "Search linked records", MinWidth = 0 };
            AutomationProperties.SetAutomationId(find, $"Skyrim.{tab}.Search");
            var count = Label("", "ExploreMetadataStyle");
            var list = new ListView
            {
                ItemContainerStyle = StyleFor("ExploreLayoutEntryItemStyle"),
                ItemTemplate = (DataTemplate)Application.Current.Resources["ExploreLayoutEntryTemplate"]
            };
            AutomationProperties.SetAutomationId(list, $"Skyrim.{tab}.List");
            var back = Command("Back to diagram", () => Open("Views", _current["Views"]));
            AutomationProperties.SetAutomationId(back, $"Skyrim.{tab}.Diagram");
            var controls = Column(back, talk ? Label("Dialogue topics", "BodyStrongTextBlockStyle") : kind, find, count);
            view.BrowserContent = WithToolbar(controls, list);
            var heading = Label("", "ExploreSectionHeadingStyle");
            view.PreviewHeader = heading;

            LayoutEntry Entry(string id) => new(_data.Records[id].Type, id, Name(id), id + " · " + Plugin(id), id);
            var catalog = _data.Records.Where(p => !talk || HasDialogue(p.Value)).Select(p => Entry(p.Key)).ToArray();
            bool updating = false;
            LayoutEntry[] matches = [];
            var queries = new Dictionary<string, string>();
            bool Matches(LayoutEntry item) => item.Kind == types[kind.SelectedIndex] &&
                (item.Title.Contains(find.Text, StringComparison.OrdinalIgnoreCase) ||
                 item.Detail!.Contains(find.Text, StringComparison.OrdinalIgnoreCase) ||
                 _data.Records[item.Id].Editor?.Contains(find.Text, StringComparison.OrdinalIgnoreCase) == true);

            void SelectRow()
            {
                list.SelectedIndex = Array.FindIndex(matches, item => item.Id == _current[tab]);
                if (list.SelectedItem is { } entry) list.ScrollIntoView(entry);
                updating = false;
            }
            void Filter()
            {
                updating = true;
                matches = catalog.Where(Matches).ToArray();
                count.Text = matches.Length == 0 ? "No matching records" : $"{matches.Length:N0} matching";
                list.ItemsSource = matches;
                SelectRow();
            }
            void Show(string id)
            {
                var row = _data.Records[id];
                updating = true;
                _current[tab] = id;
                int index = Array.IndexOf(types, row.Type);
                var query = queries.GetValueOrDefault(row.Type, "");
                bool refresh = kind.SelectedIndex != index || find.Text != query || matches.Length == 0;
                kind.SelectedIndex = index;
                find.Text = query;
                if (query.Length > 0 && !Matches(Entry(id)))
                {
                    find.Text = "";
                    refresh = true;
                }
                if (refresh) Filter();
                else SelectRow();
                heading.Text = Name(id);
                var detail = Label($"{Plugin(id)} · {row.Type} · {id}", "ExploreMetadataStyle");
                AutomationProperties.SetAutomationId(detail, $"Skyrim.{tab}.Identity");
                Present(view, id, row, talk, detail);
            }
            _select[tab] = Show;
            kind.SelectionChanged += (_, _) =>
            {
                if (updating || kind.SelectedIndex < 0) return;
                updating = true;
                find.Text = queries.GetValueOrDefault(types[kind.SelectedIndex], "");
                Filter();
            };
            find.TextChanging += (_, _) =>
            {
                if (updating || kind.SelectedIndex < 0) return;
                queries[types[kind.SelectedIndex]] = find.Text;
                Filter();
            };
            list.SelectionChanged += (_, _) =>
            {
                if (!updating && list.SelectedItem is LayoutEntry entry) Open(tab, entry.Id);
            };
            Show(_current[tab]);
            return view;
        }

        private void Present(BrowserWorkspace view, string id, ViewRecord row, bool talk, TextBlock detail)
        {
            var body = Column(detail);
            var links = Column();
            var facts = talk ? links : body;
            if (talk) links.Children.Add(Reference(id, "Open in Records"));
            else if (HasDialogue(row)) links.Children.Add(Reference(id, "Open in Dialogue", true));
            if (row.Type == "DLVW" && _data.Views.Contains(id))
                links.Children.Add(Command("View plugin diagram", () => Open("Views", id)));
            if (_data.Outside.ContainsKey(id))
                links.Children.Add(Command("Branches outside views", () => Open("Views", id)));
            void Fact(string label, string? value)
            {
                if (!string.IsNullOrEmpty(value)) facts.Children.Add(ExplorePropertyRow.Text(label, value));
            }
            Fact("Editor ID", row.Editor);
            Fact("Name", row.Name);
            Fact("Response records", row.Count?.ToString());
            Fact("Declared count", row.Declared?.ToString());
            Fact("Conditions", row.Conditions?.ToString());

            void Related(string label, string? target)
            {
                if (target is not null) facts.Children.Add(Reference(target, label + " · " + Name(target)));
            }
            Related("Quest", row.Quest);
            Related("Branch", row.Branch);
            Related("Topic", row.Topic);
            Related("Starting topic", row.Start);
            Related("Speaker", row.Speaker);
            Related("Shared response", row.Shared);
            void Lines(ViewRecord record)
            {
                foreach (var text in record.Lines ?? [])
                {
                    var line = Label(text);
                    line.IsTextSelectionEnabled = true;
                    body.Children.Add(line);
                }
            }
            Lines(row);
            foreach (string key in row.Topics ?? []) links.Children.Add(Reference(key, dialogue: true));
            foreach (string key in row.Links ?? []) links.Children.Add(Reference(key, "Follow · " + Name(key), true));
            if (_data.Outside.TryGetValue(id, out var outside))
            {
                links.Children.Add(Label("Branches outside views", "BodyStrongTextBlockStyle"));
                foreach (string key in outside) links.Children.Add(Reference(key));
            }
            if (row.Type == "NPC_")
                foreach (var info in _data.Records.Where(p => p.Value.Speaker == id))
                    links.Children.Add(Reference(info.Key, "INFO · " + info.Key));

            foreach (var key in row.Responses ?? [])
            {
                body.Children.Add(Reference(key, "INFO · " + key));
                if (!_data.Records.TryGetValue(key, out var response)) continue;
                if (response.Speaker is { } speaker) body.Children.Add(Reference(speaker));
                Lines(response);
                if (response.Lines is null || !response.Lines.Any(s => s.Length > 0))
                    body.Children.Add(Label("No response text in this sample.", "ExploreMetadataStyle"));
                if (response.Shared is { } shared) body.Children.Add(Reference(shared, "Shared response · " + shared));
                if (response.Conditions is > 0)
                    body.Children.Add(Label("Conditions · " + response.Conditions, "ExploreMetadataStyle"));
                foreach (string target in response.Links ?? [])
                    body.Children.Add(Reference(target, "Follow · " + Name(target), true));
            }
            links.Children.Add(Label("Response details cover Hestra’s Nest and The Golden Claw. Stored links do not establish which choices are playable.", "ExploreMetadataStyle"));
            view.PreviewContent = Scroll(body);
            view.InspectorContent = Scroll(links);
        }
    }
}
