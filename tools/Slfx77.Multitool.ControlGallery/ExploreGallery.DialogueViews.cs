// SPDX-License-Identifier: 0BSD
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record DiagramNode(string Id, string Title, string Text, string[] Forms, bool Region, double[] Bounds);
    private sealed record DiagramPath(double Width, double[][] Points);
    private sealed record DiagramSheet(string File, DiagramNode[] Nodes, DiagramPath[] Links);
    private sealed record ViewRecord(string Type, string? Editor, string? Name, string? Quest, string[]? Links,
        string[]? Responses, string? Speaker, string? Start, string[]? Lines, string[]? Topics,
        string? Branch, string? Topic, string? Shared, int? Declared, int? Count, int? Conditions);
    private sealed record ViewIndex(string[] Views, Dictionary<string, ViewRecord> Records, DiagramSheet[] Diagrams,
        Dictionary<string, string[]> Outside);

    // Both sources share selection and the inspector. Only the XML source supplies coordinates.
    private SkyrimReview? DialogueViewsSample()
    {
        var data = PrivateModel<ViewIndex>("dialogue-views/catalog");
        if (data is not { Diagrams.Length: > 0, Views.Length: > 0 } ||
            !data.Records.Values.Any(r => r is { Type: "DIAL", Responses.Length: > 0 })) return null;
        var styles = PrivateModel<Dictionary<string, DiagramPaint>>("dialogue-views/authored");
        var tables = new CheckBox { Content = "XML tables" };
        var colors = new CheckBox { Content = "Original colors" };
        var xmlTools = Column(tables, colors);

        var view = Workspace("DialogueViews", "Views", "Selection", .36, .46);
        var scroll = new ScrollViewer
        {
            ZoomMode = ZoomMode.Enabled,
            MinZoomFactor = .1f,
            MaxZoomFactor = 4,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var stage = new Canvas();
        scroll.Content = stage;
        var title = Label("", "BodyStrongTextBlockStyle");
        var summary = Label("", "ExploreMetadataStyle");
        var zoom = Label("100%", "ExploreMetadataStyle");
        var filter = new TextBox { PlaceholderText = "Find a view" };
        var scope = Options("DialogueViews.Scope", "View filter", ["All plugin views", "Branches with no lines", "Other quest’s branch", "Outside any view", "Same quest"]);
        AutomationProperties.SetName(filter, "Find a dialogue view");
        AutomationProperties.SetAutomationId(title, "DialogueViews.Title");
        AutomationProperties.SetAutomationId(summary, "DialogueViews.Summary");
        var results = Label("", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(results, "DialogueViews.Count");
        string Name(string id) => data.Records.TryGetValue(id, out var r) ? r.Name ?? r.Editor ?? id : id;
        var plugins = data.Views.Concat(data.Outside.Keys.OrderBy(Name)).ToArray();
        var selected = new[] { 0, Math.Max(0, Array.IndexOf(plugins, "0003964E")) };
        string Quest(string id) => data.Records.GetValueOrDefault(id)?.Quest ?? id;
        string[] Links(string id) => data.Outside.GetValueOrDefault(id) ?? data.Records.GetValueOrDefault(id)?.Links ?? [];
        bool Cross(string quest, string branch) =>
            data.Records.GetValueOrDefault(branch) is { Type: "DLBR", Quest: { } other } && other != quest;
        bool Empty(string branch) => data.Records.GetValueOrDefault(branch) is { Type: "DLBR", Count: 0 };
        string BranchCounts(string id)
        {
            var branches = Links(id).Where(key => data.Records.GetValueOrDefault(key)?.Type == "DLBR").ToArray();
            var topics = Links(id).Count(key => data.Records.GetValueOrDefault(key)?.Type == "DIAL");
            if (branches.Length == 0 && topics > 0) return topics == 1 ? "1 topic link" : $"{topics} topic links";
            var empty = branches.Count(Empty);
            return (branches.Length == 1 ? "1 branch" : $"{branches.Length} branches")
                + (empty == 0 ? "" : $" · {empty} with no lines");
        }
        bool Includes(string id)
        {
            if (scope.SelectedIndex == 4) return Quest(id) == Quest(plugins[selected[1]]);
            if (data.Outside.ContainsKey(id)) return scope.SelectedIndex == 3;
            return scope.SelectedIndex switch
            {
                1 => Links(id).Any(Empty),
                2 => Links(id).Any(branch => Cross(Quest(id), branch)),
                3 => false,
                _ => true
            };
        }
        var picker = new ListView { SelectionMode = ListViewSelectionMode.Single };
        var mode = new ComboBox
        {
            ItemsSource = new[] { "Creation Kit XML", "Plugin records" },
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(mode, "Diagram source");
        AutomationProperties.SetAutomationId(mode, "DialogueViews.Mode");
        AutomationProperties.SetAutomationId(filter, "DialogueViews.Filter");
        AutomationProperties.SetAutomationId(picker, "DialogueViews.Documents");
        AutomationProperties.SetAutomationId(scroll, "DialogueViews.Canvas");
        void Scale(double value) => scroll.ChangeView(null, null, (float)Math.Clamp(value, .1, 4), true);
        void Fit()
        {
            if (scroll.ActualWidth > 0 && scroll.ActualHeight > 0)
            {
                scroll.ChangeView(0, 0, (float)Math.Clamp(Math.Min(scroll.ActualWidth / stage.Width,
                    scroll.ActualHeight / stage.Height), .1, 1), true);
            }
        }
        scroll.ViewChanged += (_, _) => zoom.Text = $"{Math.Round(scroll.ZoomFactor * 100)}%";
        var smaller = Command("−", () => Scale(scroll.ZoomFactor - .1));
        var larger = Command("+", () => Scale(scroll.ZoomFactor + .1));
        AutomationProperties.SetName(smaller, "Zoom out");
        AutomationProperties.SetName(larger, "Zoom in");
        Button? active = null;
        void FocusNode()
        {
            if (active is null || scroll.ActualWidth <= 42 || scroll.ActualHeight <= 42)
            {
                return;
            }
            var scale = Math.Clamp(Math.Min((scroll.ActualWidth - 42) / Math.Max(1, active.Width),
                (scroll.ActualHeight - 42) / Math.Max(1, active.Height)), .1, 2);
            var x = (Canvas.GetLeft(active) + active.Width / 2) * scale - scroll.ActualWidth / 2;
            var y = (Canvas.GetTop(active) + active.Height / 2) * scale - scroll.ActualHeight / 2;
            scroll.ChangeView(Math.Max(0, x), Math.Max(0, y), (float)scale, true);
        }
        var tools = ToolBar(smaller, zoom, larger, Command("Fit", Fit), Command("Focus", FocusNode));
        var match = new Button { HorizontalAlignment = HorizontalAlignment.Stretch };
        var openView = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        view.BrowserContent = WithToolbar(Column(mode, scope, match, xmlTools, filter, results, openView), picker);
        view.PreviewHeader = tools;
        view.PreviewContent = WithToolbar(Column(title, summary), scroll);
        var linkedIndex = -1;
        string displayed = "";
        int[] indices = [];
        bool populating = false;
        var review = new SkyrimReview(this, data);
        void ShowDiagram(string id)
        {
            // Returning to the same sheet keeps the live canvas, selection and zoom.
            if (id == displayed) return;
            int index = Array.IndexOf(plugins, id);
            int target = index >= 0 ? 1 : 0;
            if (target == 0) index = Array.FindIndex(data.Diagrams, sheet => sheet.File == id);
            if (index < 0) return;
            populating = true;
            selected[target] = index;
            filter.Text = "";
            mode.SelectedIndex = target;
            scope.SelectedIndex = data.Outside.ContainsKey(id) ? 3 : 0;
            populating = false;
            Populate();
            if (picker.SelectedItem is { } item) picker.ScrollIntoView(item);
        }
        match.Click += (_, _) =>
        {
            if (linkedIndex < 0) { return; }
            var target = mode.SelectedIndex == 0 ? 1 : 0;
            selected[target] = linkedIndex;
            mode.SelectedIndex = target;
            if (picker.SelectedItem is not null) { picker.ScrollIntoView(picker.SelectedItem); }
        };
        var accent = new SolidColorBrush(Colors.LightSkyBlue);
        var normal = new SolidColorBrush(Colors.DimGray);
        var selections = new Dictionary<(int Mode, int Index), string>();
        DiagramPaint? paint = null;
        Border? highlight = null;
        void Select(DiagramNode node, Button button)
        {
            if (highlight is not null)
            {
                highlight.Visibility = Visibility.Collapsed;
            }
            selections[(mode.SelectedIndex, selected[mode.SelectedIndex])] = node.Id;
            active = button;
            highlight = (Border)button.Tag;
            highlight.Visibility = Visibility.Visible;
            var details = Column(Label(node.Title, "BodyStrongTextBlockStyle"));
            if (mode.SelectedIndex == 1)
            {
                var quest = Quest(displayed);
                details.Children.Add(Label("Quest · " + Name(quest), "ExploreMetadataStyle"));
                if (data.Outside.ContainsKey(displayed))
                {
                    details.Children.Add(Label("These branches are outside every view in this sample. This does not establish whether the game uses them."));
                }
            }
            var response = Label(node.Text);
            response.IsTextSelectionEnabled = true;
            if (paint?.Nodes.GetValueOrDefault(node.Id)?.Table is { } table)
            {
                var metadata = DiagramTableDetails(table);
                metadata.Expanding += (_, _) => response.Visibility = Visibility.Collapsed;
                metadata.Collapsed += (_, _) => response.Visibility = Visibility.Visible;
                details.Children.Add(metadata);
            }
            if (!string.IsNullOrWhiteSpace(node.Text))
            {
                details.Children.Add(response);
            }
            void AddRecord(string id)
            {
                if (!data.Records.TryGetValue(id, out var record))
                {
                    details.Children.Add(Label(id + " · No matching record in this sample."));
                    return;
                }
                details.Children.Add(Label(record.Type + " · " + id, "ExploreMetadataStyle"));
                details.Children.Add(review.Reference(id, "Open in Records"));
                if (record is { Type: "DIAL", Responses.Length: > 0 })
                    details.Children.Add(review.Reference(id, "Open in Dialogue", true));
                if (record.Editor is { Length: > 0 })
                {
                    details.Children.Add(Label(record.Editor));
                }
                if (record.Type == "DLBR")
                {
                    if (record.Count == 0) details.Children.Add(Label("No response records under these topics."));
                    if (mode.SelectedIndex == 1 && Cross(Quest(displayed), id) && record.Quest is { } quest)
                        details.Children.Add(review.Reference(quest, "Other quest · " + Name(quest)));
                }
                if (record.Start is { } start)
                {
                    details.Children.Add(review.Reference(start, "Starting topic · " + Name(start), true));
                }
                foreach (var topic in record.Topics ?? [])
                {
                    var row = data.Records.GetValueOrDefault(topic);
                    details.Children.Add(review.Reference(topic, topic + " · " + Name(topic)));
                    if (row is { Responses.Length: > 0 })
                    {
                        details.Children.Add(review.Reference(topic, $"Open in Dialogue · {row.Count} INFO", true));
                    }
                }
                foreach (var info in record.Responses ?? [])
                {
                    if (!data.Records.TryGetValue(info, out var response))
                    {
                        continue;
                    }
                    details.Children.Add(review.Reference(info, "INFO · " + info));
                    if (response.Speaker is { } speaker)
                    {
                        details.Children.Add(review.Reference(speaker, Name(speaker) + " · " + speaker));
                    }
                    foreach (var line in response.Lines ?? [])
                    {
                        details.Children.Add(Label(line));
                    }
                }
            }
            foreach (var form in node.Forms)
            {
                AddRecord(form);
            }
            view.InspectorContent = Scroll(details);
        }
        DiagramSheet Plugin(string id)
        {
            var quest = Quest(id);
            // Only the plugin projection uses this tree. Keep XML coordinates and paths intact.
            List<DiagramNode> nodes = [new("quest", Name(quest), "Quest · " + quest, [quest], false, [0, 0, 480, 64])];
            List<DiagramPath> paths = [];
            var y = 80;
            foreach (var child in Links(id))
            {
                var info = data.Records.GetValueOrDefault(child);
                var count = Empty(child) ? " · No lines" : info?.Count is int n ? $" · {n} INFO" : "";
                var cross = Cross(quest, child) ? " · Other quest’s branch" : "";
                string tag = $"{info?.Type ?? "Unresolved"} · {child}{count}{cross}";
                var height = 66 + Math.Min(5, info?.Topics?.Length ?? 0) * 23;
                var key = info?.Type == "DIAL" ? child + "-" + paths.Count : child;
                nodes.Add(new(key, Name(child), tag, [child], false, [42, y, 438, height]));
                paths.Add(new(1, [[20, 64], [20, y + 32], [42, y + 32]]));
                y += height + 14;
            }
            return new DiagramSheet(Name(id), nodes.ToArray(), paths.ToArray());
        }
        FrameworkElement PluginCard(DiagramNode node)
        {
            var row = data.Records.GetValueOrDefault(node.Forms[0]);
            var body = new StackPanel { Margin = new Thickness(10, 7, 10, 0), Spacing = 3 };
            var titleText = Label(node.Title, "BodyStrongTextBlockStyle");
            titleText.MaxLines = 1;
            titleText.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(titleText);
            body.Children.Add(Label(node.Text, "ExploreMetadataStyle"));
            var topics = row?.Topics ?? [];
            for (var i = 0; i < Math.Min(5, topics.Length); i++)
            {
                if (i == 4 && topics.Length > 5)
                {
                    body.Children.Add(Label($"+ {topics.Length - i} more topics in Selection", "ExploreMetadataStyle"));
                    break;
                }
                var topic = topics[i];
                var count = data.Records.GetValueOrDefault(topic)?.Count;
                var line = Label((row?.Start == topic ? "Start · " : "") + Name(topic));
                line.MaxLines = 1;
                line.TextTrimming = TextTrimming.CharacterEllipsis;
                var number = Label(count == 0 ? "No lines" : count?.ToString() ?? "", "ExploreMetadataStyle");
                var cells = new Grid { ColumnSpacing = 8 };
                cells.ColumnDefinitions.Add(new ColumnDefinition());
                cells.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(number, 1);
                cells.Children.Add(line);
                cells.Children.Add(number);
                body.Children.Add(cells);
            }
            return new Border
            {
                Child = body, BorderThickness = new Thickness(1),
                BorderBrush = Empty(node.Id) ? DiagramBrush("#A37A47FF") : normal,
                Background = DiagramBrush(node.Id == "quest" ? "#304453FF" : Empty(node.Id) ? "#322D25FF" : "#292D33FF")
            };
        }
        void Draw(int index, bool preserve = false)
        {
            selected[mode.SelectedIndex] = index;
            var xml = mode.SelectedIndex == 0;
            var sheet = xml ? data.Diagrams[index] : Plugin(plugins[index]);
            paint = xml ? styles?.GetValueOrDefault(sheet.File) : null;
            xmlTools.Visibility = paint is null ? Visibility.Collapsed : Visibility.Visible;
            bool fixedLayout = paint is not null && tables.IsChecked == true;
            bool original = paint is not null && colors.IsChecked == true;
            linkedIndex = xml ? Array.IndexOf(data.Views, System.IO.Path.GetFileNameWithoutExtension(sheet.File))
                : Array.FindIndex(data.Diagrams, item => item.File == plugins[index] + ".xml");
            match.Visibility = linkedIndex >= 0 ? Visibility.Visible : Visibility.Collapsed;
            match.Content = xml ? "Matching plugin view" : "Matching XML";
            displayed = xml ? sheet.File : plugins[index];
            title.Text = xml ? sheet.File : data.Outside.ContainsKey(displayed)
                ? "Outside any view · " + Name(displayed) : sheet.File;
            openView.Visibility = xml ? Visibility.Collapsed : Visibility.Visible;
            openView.Content = xml ? null : review.Reference(displayed,
                data.Outside.ContainsKey(displayed) ? "Open quest record" : "Open view record");
            string file = xml ? "DialogueViews\\" + sheet.File :
                plugins[index].StartsWith("02", StringComparison.Ordinal) ? "HNT.esm" : "Skyrim.esm";
            review.DiagramChanged(file, displayed);
            summary.Text = xml ? $"{sheet.Nodes.Length} nodes · {sheet.Links.Length} links · " +
                (fixedLayout ? $"{paint!.Nodes.Values.Count(n => n.Table is not null)} XML tables" : "Authored positions")
                : $"{displayed} · {BranchCounts(displayed)}";
            active = null;
            highlight = null;
            stage.Children.Clear();
            var left = sheet.Nodes.Min(n => n.Bounds[0]) - 16;
            var top = sheet.Nodes.Min(n => n.Bounds[1]) - 16;
            stage.Width = sheet.Nodes.Max(n => n.Bounds[0] + n.Bounds[2]) - left + 16;
            stage.Height = sheet.Nodes.Max(n => n.Bounds[1] + n.Bounds[3]) - top + 16;
            for (int i = 0; i < sheet.Links.Length; i++)
            {
                var edge = sheet.Links[i];
                var style = paint?.Links.ElementAtOrDefault(i);
                var line = new Polyline
                {
                    StrokeThickness = edge.Width,
                    IsHitTestVisible = false,
                    Stroke = (original ? DiagramBrush(style?.Stroke) : null) ?? normal
                };
                foreach (var p in edge.Points)
                {
                    line.Points.Add(new Windows.Foundation.Point(p[0] - left, p[1] - top));
                }
                Canvas.SetZIndex(line, fixedLayout ? style?.Z ?? 0 : 1);
                stage.Children.Add(line);
            }
            var saved = selections.GetValueOrDefault((mode.SelectedIndex, index));
            var initial = (!xml && scope.SelectedIndex == 1 ? sheet.Nodes.FirstOrDefault(n => Empty(n.Id)) : null)
                ?? (!xml && scope.SelectedIndex == 2 ? sheet.Nodes.FirstOrDefault(n => Cross(Quest(displayed), n.Id)) : null)
                ?? sheet.Nodes.FirstOrDefault(n => n.Id == saved)
                ?? sheet.Nodes.FirstOrDefault(n => n.Forms.Contains("020026B8"))
                ?? (!xml && sheet.Nodes.Length > 1 ? sheet.Nodes[1] : null)
                ?? sheet.Nodes.FirstOrDefault(n => !n.Region) ?? sheet.Nodes[0];
            foreach (var node in sheet.Nodes)
            {
                var label = Label(node.Title + (node.Text.Length > 0 ? "\n" + node.Text : ""));
                var style = paint?.Nodes.GetValueOrDefault(node.Id);
                var table = fixedLayout ? style?.Table : null;
                label.FontSize = node.Region ? 12 : 13;
                label.MaxLines = node.Region ? 1 : 3;
                if (original && DiagramBrush(style?.Fg) is { } ink)
                {
                    label.Foreground = ink;
                }
                var selectedBorder = new Border
                {
                    BorderBrush = original ? DiagramBrush("#045C8AFF") : accent,
                    BorderThickness = new Thickness(2),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed
                };
                var body = new Grid { Width = node.Bounds[2], Height = node.Bounds[3] };
                if (!xml)
                {
                    body.Children.Add(PluginCard(node));
                }
                else if (table is not null)
                {
                    body.Children.Add(DiagramCells(table, body.Width, body.Height, original));
                }
                else
                {
                    label.Margin = new Thickness(7, 2, 7, 1);
                    label.VerticalAlignment = VerticalAlignment.Top;
                    body.Children.Add(new Border
                    {
                        Child = label,
                        BorderThickness = new Thickness(1),
                        BorderBrush = (original ? DiagramBrush(style?.Stroke) : null) ?? normal,
                        Background = (original ? DiagramBrush(style?.Bg) : null) ??
                            new SolidColorBrush(Windows.UI.Color.FromArgb(255, node.Region ? (byte)42 : (byte)55, 52, 60))
                    });
                }
                body.Children.Add(selectedBorder);
                var card = new Button
                {
                    Content = body,
                    Tag = selectedBorder,
                    Width = node.Bounds[2],
                    Height = node.Bounds[3],
                    MinHeight = 0,
                    MinWidth = 0,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    VerticalContentAlignment = VerticalAlignment.Top,
                    Background = new SolidColorBrush(Colors.Transparent)
                };
                AutomationProperties.SetName(card, node.Title + " " + node.Text);
                AutomationProperties.SetAutomationId(card, "DialogueViews.Node." + node.Id);
                card.Click += (_, _) =>
                {
                    Select(node, card);
                    view.InspectorPanel.SetCollapsed(false);
                };
                Canvas.SetLeft(card, node.Bounds[0] - left);
                Canvas.SetTop(card, node.Bounds[1] - top);
                Canvas.SetZIndex(card, fixedLayout ? style?.Z ?? 0 : node.Region ? 0 : 2);
                stage.Children.Add(card);
                if (node == initial)
                {
                    Select(node, card);
                }
            }
            if (!preserve)
            {
                scroll.ChangeView(0, 0, 1, true);
            }
        }
        tables.Click += (_, _) => Draw(selected[mode.SelectedIndex], true);
        colors.Click += (_, _) => Draw(selected[mode.SelectedIndex], true);
        string Caption(int index)
        {
            if (mode.SelectedIndex == 0) return data.Diagrams[index].File;
            var id = plugins[index];
            var label = data.Outside.ContainsKey(id) ? "Outside any view · " + Name(id) : Name(id);
            return $"{label}\n{id} · {BranchCounts(id)}";
        }
        int lastScope = -1;
        void Populate()
        {
            if (populating || mode.SelectedIndex < 0) return;
            populating = true;
            bool xml = mode.SelectedIndex == 0;
            scope.Visibility = xml ? Visibility.Collapsed : Visibility.Visible;
            var count = xml ? data.Diagrams.Length : plugins.Length;
            var term = filter.Text.Trim();
            bool Matches(string value) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
            bool RecordMatches(string id) => Matches(id) || Matches(Name(id)) || Matches(data.Records.GetValueOrDefault(id)?.Editor ?? "");
            indices = Enumerable.Range(0, count).Where(i => xml
                ? Matches(Caption(i)) || data.Diagrams[i].Nodes.Any(n => Matches(n.Title) || Matches(n.Text) || n.Forms.Any(RecordMatches))
                : Includes(plugins[i]) && (RecordMatches(plugins[i]) || RecordMatches(Quest(plugins[i])) ||
                    Matches(plugins[i].StartsWith("02", StringComparison.Ordinal) ? "HNT.esm" : "Skyrim.esm") ||
                    Links(plugins[i]).Any(RecordMatches))).ToArray();
            results.Text = indices.Length == 0 ? "No matching views" : $"{indices.Length:N0} matching";
            picker.ItemsSource = indices.Select(Caption).ToArray();
            int position = Array.IndexOf(indices, selected[mode.SelectedIndex]);
            if (position < 0 && indices.Length > 0)
            {
                position = xml ? 0 : Math.Max(0, Array.FindIndex(indices, i => Quest(plugins[i]) == Quest(plugins[selected[1]])));
            }
            picker.SelectedIndex = position;
            populating = false;
            var scopeChanged = lastScope != scope.SelectedIndex;
            lastScope = scope.SelectedIndex;
            tools.Visibility = position >= 0 ? Visibility.Visible : Visibility.Collapsed;
            if (position < 0)
            {
                active = null;
                linkedIndex = -1;
                displayed = "";
                stage.Children.Clear();
                title.Text = "No matching views";
                summary.Text = "Try a different name or Form ID.";
                match.Visibility = openView.Visibility = xmlTools.Visibility = Visibility.Collapsed;
                view.InspectorContent = null;
            }
            else if (scopeChanged || displayed != (xml ? data.Diagrams[indices[position]].File : plugins[indices[position]]))
            {
                Draw(indices[position]);
            }
            if (picker.SelectedItem is { } item) picker.ScrollIntoView(item);
        }
        picker.SelectionChanged += (_, _) =>
        {
            if (!populating && picker.SelectedIndex >= 0 && picker.SelectedIndex < indices.Length)
                Draw(indices[picker.SelectedIndex]);
        };
        filter.TextChanged += (_, _) => Populate();
        scope.SelectionChanged += (_, _) =>
        {
            if (populating) return;
            filter.Text = "";
            Populate();
        };
        mode.SelectionChanged += (_, _) =>
        {
            if (populating) return;
            populating = true;
            filter.Text = "";
            if (mode.SelectedIndex == 1)
                scope.SelectedIndex = data.Outside.ContainsKey(plugins[selected[1]]) ? 3 : 0;
            populating = false;
            Populate();
        };
        Populate();
        review.Initialize(view, ShowDiagram);
        return review;
    }
}
