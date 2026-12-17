// SPDX-License-Identifier: 0BSD
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record TravelsSlot(string Store, string Modified, string Cell, string Path, string FormId, string FileId);
    private sealed record TravelsSection(string Title, string[][] Fields);
    private sealed record TravelsGame(string Id, string Name, TravelsSlot[] Slots, TravelsSection[] Sections);

    private TravelsBrowser? _travels;
    private bool _travelsActive;

    private void AddTravelsSources(MenuFlyout menu, bool folder)
    {
        Add("Stormhold", false);
        Add("Dawnstar", false);
        if (!folder)
        {
            Add("Stormhold", true);
            Add("Dawnstar", true);
        }

        void Add(string game, bool direct)
        {
            var extension = game == "Stormhold" ? ".rms" : ".1";
            var label = direct ? game + " · Saved game (" + extension + ")" : folder ? game + " / J2ME" : game + ".jar";
            var item = new MenuFlyoutItem { Text = label };
            AutomationProperties.SetAutomationId(item, (direct ? "Travels.Direct." : "Travels.Open.") + game);
            item.Click += (_, _) =>
            {
                RestoreDataTabs();
                _travels ??= new TravelsBrowser(this);
                _travels.Open(game, item.Text, direct);
                _travelsActive = true;
                _explore.DataContent = _travels.Tabs;
                UpdateTerminalHeader();
            };
            menu.Items.Add(item);
        }
    }

    // Read-only record sample. The paired visits share all fields except store, time and cell.
    private sealed class TravelsBrowser
    {
        private readonly ExploreGallery _gallery;
        private readonly TravelsGame[] _games = Read<TravelsGame[]>("TravelsSaveExamples");
        private readonly BrowserWorkspace _view;
        private readonly TextBox _search = new() { PlaceholderText = "Find a field or value", MinWidth = 0 };
        private readonly ComboBox _example = Options("Travels.State", "Example state",
            ["Saved games", "Unreadable save", "No saves"]);
        private readonly StackPanel _fields = Column();
        private readonly ScrollViewer _scroll;
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly StackPanel _navigation = Column();
        private readonly ListView _slots = new() { SelectionMode = ListViewSelectionMode.Single };
        private readonly TextBox _filter = new() { PlaceholderText = "Find a save or Form ID", MinWidth = 0 };
        private readonly ComboBox _sort = Options("Travels.Sort", "Sort saved games",
            ["By name", "By editor ID", "By Form ID", "Newest first"]);
        private readonly TextBlock _noMatches = Label("No matching saves.", "ExploreMetadataStyle");
        private int _slot, _section;
        private bool _reset;
        private TravelsSection[] _sections = [];

        public DataTabHost Tabs { get; } = new();
        public TravelsGame Game { get; private set; }
        public string Source { get; private set; } = "";

        public TravelsBrowser(ExploreGallery gallery)
        {
            _gallery = gallery;
            Game = _games[0];
            _view = gallery.Workspace("Travels", "Game data", "Save details", .49, .62);
            _view.BrowserContent = Scroll(Column(_example, _filter, _sort, _slots, _noMatches, _navigation));
            AutomationProperties.SetAutomationId(_filter, "Travels.Filter");
            AutomationProperties.SetName(_filter, "Find a save or Form ID");
            _filter.TextChanged += (_, _) => RefreshSlots();
            _sort.SelectionChanged += (_, _) => RefreshSlots();
            _slots.SelectionChanged += (_, _) =>
            {
                if (!_reset && _slots.SelectedItem is ListViewItem { Tag: int index })
                {
                    SelectSlot(index);
                }
            };
            _view.PreviewHeader = _search;
            _scroll = Scroll(_fields);
            _view.PreviewContent = WithToolbar(_count, _scroll);
            AutomationProperties.SetAutomationId(_search, "Travels.Search");
            AutomationProperties.SetName(_search, "Find a field or value");
            AutomationProperties.SetAutomationId(_count, "Travels.Count");
            _example.SelectionChanged += (_, _) =>
            {
                if (!_reset)
                {
                    SelectSlot(_slot);
                }
            };
            _search.TextChanged += (_, _) =>
            {
                if (!_reset)
                {
                    ShowFields();
                }
            };
            Tabs.Initialize(gallery._localization);
            Tabs.SetTabs([new("Records", "Data.Tab.Records", () => _view)]);
            Tabs.TrySelect("Records");
        }

        public void Open(string name, string source, bool direct)
        {
            _reset = true;
            Game = _games.Single(g => g.Name == name);
            Source = source;
            if (direct)
            {
                // The two original single-store visits exercise .rms and its numbered record alias.
                var single = Game.Slots[1];
                var file = System.IO.Path.GetFileName(single.Path);
                Game = Game with { Slots = [single with { Path = file, FormId = single.FileId }] };
                Source = name == "Dawnstar" ? System.IO.Path.ChangeExtension(file, ".1") : file;
            }
            _example.SelectedIndex = 0;
            _filter.Text = "";
            _sort.SelectedIndex = 0;
            _slot = 0;
            _reset = false;
            RefreshSlots();
            SelectSlot(0);
        }

        private void RefreshSlots()
        {
            if (_reset)
            {
                return;
            }
            _reset = true;
            _slots.Items.Clear();
            var query = _filter.Text.Trim();
            var visible = Game.Slots.Where(s => s.Path.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                s.FormId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                s.Store.Contains(query, StringComparison.OrdinalIgnoreCase));
            var ordered = _sort.SelectedIndex switch
            {
                2 => visible.OrderBy(s => s.FormId, StringComparer.Ordinal),
                3 => visible.OrderByDescending(s => s.Modified, StringComparer.Ordinal),
                _ => visible.OrderBy(s => s.Path, StringComparer.OrdinalIgnoreCase)
            };
            foreach (var entry in ordered)
            {
                var text = Column(Label(entry.Store, "BodyStrongTextBlockStyle"),
                    Label(entry.Path, "ExploreMetadataStyle"), Label(entry.FormId, "ExploreMetadataStyle"));
                text.Spacing = 2;
                var item = new ListViewItem
                {
                    Content = text,
                    Tag = Array.IndexOf(Game.Slots, entry),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(8, 6, 6, 6)
                };
                AutomationProperties.SetName(item, entry.Store + " · " + entry.Path);
                AutomationProperties.SetAutomationId(item, "Travels.Save." + entry.Store);
                _slots.Items.Add(item);
                if (Equals(item.Tag, _slot))
                {
                    _slots.SelectedItem = item;
                }
            }
            _noMatches.Visibility = _slots.Items.Count == 0 && _example.SelectedIndex != 2
                ? Visibility.Visible : Visibility.Collapsed;
            _reset = false;
        }

        private void SelectSlot(int index)
        {
            _reset = true;
            _slot = index;
            _section = 0;
            _search.Text = "";
            _navigation.Children.Clear();
            var slot = Game.Slots[index];
            _gallery._pendingTour = Game.Id;
            _gallery._tourFolders[Game.Id] = Source.EndsWith("/ J2ME", StringComparison.Ordinal);
            _gallery._pendingCell = _example.SelectedIndex == 0 ? slot.Cell : null;
            bool empty = _example.SelectedIndex == 2;
            bool readable = _example.SelectedIndex == 0;
            _search.IsEnabled = readable;
            _slots.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            _filter.Visibility = _sort.Visibility = _slots.Visibility;

            var details = Column();
            _view.InspectorContent = Scroll(details);
            _sections = [];
            if (readable)
            {
                _sections = Game.Sections.Select(section => ForSlot(section, slot, Game.Slots[0])).ToArray();
                var kinds = Picker(["All sections", .. _sections.Select(s => $"{s.Title} · {s.Fields.Length}")], chosen =>
                {
                    _section = chosen;
                    if (!_reset)
                    {
                        ShowFields();
                    }
                });
                AutomationProperties.SetAutomationId(kinds, "Travels.Sections");
                kinds.SelectedIndex = 0;
                _navigation.Children.Add(Label("Sections", "BodyStrongTextBlockStyle"));
                _navigation.Children.Add(kinds);
                ShowDetails(details, slot);
            }
            else
            {
                details.Children.Add(Label(empty ? "No saved games in this folder." : slot.Path));
                details.Children.Add(Label("Example state · Choose Saved games to return to the captured data.",
                    "ExploreMetadataStyle"));
            }
            _slots.SelectedItem = _slots.Items.OfType<ListViewItem>().FirstOrDefault(item => Equals(item.Tag, index));
            _noMatches.Visibility = !empty && _slots.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _reset = false;
            ShowFields();
        }

        private static TravelsSection ForSlot(TravelsSection section, TravelsSlot slot, TravelsSlot latest)
        {
            if (section.Title is not ("Save" or "Place"))
            {
                return section;
            }

            string Resolve(string[] pair) => (section.Title, pair[0]) switch
            {
                ("Save", "Store") => slot.Store,
                ("Save", "Last modified") => slot.Modified,
                ("Place", "Cell") => slot.Cell,
                _ => pair[1]
            };
            var fields = section.Fields.Select(pair => new[] { pair[0], Resolve(pair) }).ToList();
            if (slot != latest && section.Title == "Save")
            {
                fields.Add(["Store the game loads", latest.Store]);
            }
            return new TravelsSection(section.Title, [.. fields]);
        }

        private void ShowDetails(StackPanel details, TravelsSlot slot)
        {
            string Field(string title, string key) =>
                _sections.Single(s => s.Title == title).Fields.First(pair => pair[0] == key)[1];

            var latest = Game.Slots[0];
            var sections = _sections;
            details.Children.Add(Label(Field("Character", "Name"), "ExploreSectionHeadingStyle"));
            details.Children.Add(Label($"{Field("Character", "Race")} · {Field("Character", "Class")} · Level {Field("Character", "Level")}",
                "ExploreMetadataStyle"));
            details.Children.Add(ExplorePropertyRow.Text("Map", Field("Place", "Map")));
            details.Children.Add(ExplorePropertyRow.Text("Cell", slot.Cell));
            details.Children.Add(ExplorePropertyRow.Text("Facing", Field("Place", "Facing")));
            details.Children.Add(Label("Selected save", "BodyStrongTextBlockStyle"));
            details.Children.Add(Label(slot.Store));
            details.Children.Add(Label(slot.Modified, "ExploreMetadataStyle"));
            details.Children.Add(Label(slot == latest ? "The game loads this save." : "The game loads " + latest.Store + "."));
            if (slot != latest)
            {
                details.Children.Add(Command("Show newest save", () =>
                {
                    _filter.Text = "";
                    SelectSlot(0);
                }));
            }
            var path = Label(slot.Path, "ExploreMetadataStyle");
            path.IsTextSelectionEnabled = true;
            details.Children.Add(path);
            var status = Label("", "ExploreMetadataStyle");
            var save = _gallery.SaveSample("Export all fields", slot.Store + ".csv", status, () => Csv(sections));
            AutomationProperties.SetAutomationId(save, "Travels.Export");
            details.Children.Add(save);
            details.Children.Add(status);
            details.Children.Add(Label(Game.Slots.Length == 1
                ? "Read-only sample · One directly opened save."
                : "Read-only sample · Two recorded visits in one review folder.", "ExploreMetadataStyle"));
        }

        private static byte[] Csv(TravelsSection[] sections)
        {
            static string Quote(string text) => "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            var csv = new StringBuilder("Section,Field,Value\r\n");
            foreach (var section in sections)
            {
                foreach (var pair in section.Fields)
                {
                    csv.Append(Quote(section.Title)).Append(',').Append(Quote(pair[0])).Append(',').Append(Quote(pair[1])).Append("\r\n");
                }
            }
            return Encoding.UTF8.GetBytes(csv.ToString());
        }

        private void ShowFields()
        {
            _fields.Children.Clear();
            _scroll.ChangeView(null, 0, null, true);
            if (_sections.Length == 0)
            {
                _count.Text = _example.SelectedIndex == 2 ? "No saved games" : "This save could not be read.";
                _fields.Children.Add(Label("Choose Saved games in the example menu to restore the sample."));
                return;
            }
            string query = _search.Text.Trim();
            bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
            int total = 0, count = 0;
            var list = _section == 0 ? _sections : new[] { _sections[_section - 1] };
            foreach (var section in list)
            {
                total += section.Fields.Length;
                var found = section.Fields.Where(p => Matches(section.Title) || Matches(p[0]) || Matches(p[1])).ToArray();
                if (found.Length == 0)
                {
                    continue;
                }
                count += found.Length;
                _fields.Children.Add(Label(section.Title, "BodyStrongTextBlockStyle"));
                if (found.Length <= 24)
                {
                    _fields.Children.Add(Properties(found));
                    continue;
                }
                for (int start = 0; start < found.Length; start += 100)
                {
                    var page = found.Skip(start).Take(100).ToArray();
                    var group = new Expander
                    {
                        Header = $"{start + 1}–{start + page.Length} of {found.Length}",
                        MinWidth = 0,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        HorizontalContentAlignment = HorizontalAlignment.Stretch
                    };
                    AutomationProperties.SetName(group, section.Title + " · " + group.Header);
                    group.Expanding += (_, _) => group.Content ??= Properties(page);
                    _fields.Children.Add(group);
                }
            }
            _count.Text = $"{count} of {total} fields";
            if (count == 0)
            {
                _fields.Children.Add(Command("Clear search", () => _search.Text = ""));
            }
        }

        private static StackPanel Properties(string[][] rows)
        {
            var panel = new StackPanel();
            foreach (var row in rows)
            {
                panel.Children.Add(ExplorePropertyRow.Text(row[0], row[1]));
            }
            return panel;
        }
    }
}
