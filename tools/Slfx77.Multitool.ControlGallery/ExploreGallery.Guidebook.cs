// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record GuidePage(int Id, string Title, string Body);
    private sealed record GuideButton(string Name, int Id, bool Pressed, int Width, int Height, int X, int Y);
    private sealed record GuideBook(int Width, int Height, string Module, GuidePage[] Pages, GuideButton[] Buttons);

    // Both tabs navigate the same resource when the review source contains the Win95 module pair.
    private sealed class GuidebookSample(ExploreGallery gallery, DataTabHost tabs, GuideBook book)
    {
        private readonly List<Action> _refresh = [];
        private readonly List<Action> _reset = [];
        public bool FromMap { get; set; }
        public int PageIndex => _index;
        private int _index = Math.Min(13, book.Pages.Length - 1);
        private bool _folder;

        public void Open(bool folder)
        {
            _folder = folder;
            FromMap = false;
            _index = Math.Min(13, book.Pages.Length - 1);
            foreach (var reset in _reset) reset();
            foreach (var refresh in _refresh) refresh();
        }

        public Action<int>? OpenRecordView { get; set; }

        public void SelectPage(int index)
        {
            _index = index;
            foreach (var refresh in _refresh) refresh();
        }

        public FrameworkElement Create(bool records)
        {
            var view = BrowserWorkspace.CreateExploreWorkspace();
            view.Initialize(gallery._localization, "Explore.Data", null, records ? "Gallery.GuideRecords" : "Gallery.Guidebook");
            gallery._workspaces.Add(view);
            view.BrowserHeader = Label(records ? "Guidebook records" : "Guidebook", "ExploreSectionHeadingStyle");
            var find = new TextBox { PlaceholderText = "Find a page", MinWidth = 0 };
            AutomationProperties.SetName(find, "Find a page");
            var list = new ListView();
            var entries = book.Pages.Select((page, i) =>
            {
                var name = Label($"{i + 1}. {page.Title}");
                var snippet = Label(page.Body.ReplaceLineEndings(" ").Trim(), "ExploreMetadataStyle");
                snippet.TextWrapping = TextWrapping.NoWrap;
                snippet.TextTrimming = TextTrimming.CharacterEllipsis;
                var lines = new StackPanel { Padding = new Thickness(0, 4, 0, 4) };
                lines.Children.Add(name);
                lines.Children.Add(snippet);
                var item = new ListViewItem { Content = lines, Tag = i, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                AutomationProperties.SetName(item, $"Page {i + 1}. {page.Title}");
                return item;
            }).ToArray();
            var count = Label("", "ExploreMetadataStyle");
            var reveal = Command("Show current page", () => find.Text = "");
            view.BrowserContent = JobLayout(find, list, Column(reveal, count));
            var previous = new Button { Content = "Previous" };
            var next = new Button { Content = "Next" };
            var pageNumber = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(pageNumber, records ? "GuideRecord.Number" : "Guidebook.Number");
            var nav = ToolBar(previous, pageNumber, next);
            var save = new Button { Content = "Export PNG" };
            var status = Label("", "ExploreMetadataStyle");
            var target = Command(records ? "Open guidebook page" : "Open record", () => {
                tabs.TrySelect(records ? "Layouts" : "Records");
                if (!records) OpenRecordView?.Invoke(_index);
            });
            var picture = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var scale = new ComboBox { ItemsSource = new[] { "Fit", "1×", "2×" }, SelectedIndex = 0 };
            AutomationProperties.SetName(scale, "Preview scale");
            var imageScroll = new ScrollViewer { Content = picture, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            void ScalePicture()
            {
                imageScroll.HorizontalScrollBarVisibility = scale.SelectedIndex == 0 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
                picture.Width = scale.SelectedIndex == 0 ? double.NaN : book.Width * scale.SelectedIndex;
            }
            scale.SelectionChanged += (_, _) => ScalePicture();
            var text = Label("");
            text.IsTextSelectionEnabled = true;
            var transcript = new Expander { Header = "Page text", Content = text };
            var imageTools = ToolBar(Label("Scale"), scale, save);
            var mode = new ComboBox { ItemsSource = new[] { "Released", "Pressed" }, SelectedIndex = 0 };
            var body = records ? Column(nav, Label("")) : Column(nav, imageScroll, imageTools, transcript);
            var recordText = records ? (TextBlock)body.Children[1] : null;
            body.Children.Add(status);
            var pageBody = Scroll(body);
            var empty = Label("Open the OTWIN32 folder to load the dialog and its button artwork.");
            var details = new StackPanel();
            var back = Command("Back to map", () =>
            {
                FromMap = false;
                foreach (var refresh in _refresh) refresh();
                gallery._shell.Navigation.SelectedItem = gallery._explore.NavigationItems.Single(i => i.Tag is "maps");
            });
            AutomationProperties.SetAutomationId(back, records ? "GuideRecord.BackToMap" : "Guidebook.BackToMap");
            var inspectorBody = Column(back, details, target);
            if (!records)
            {
                AutomationProperties.SetName(mode, "Button artwork state");
                var sprites = new StackPanel { Spacing = 5 };
                void DrawSprites()
                {
                    sprites.Children.Clear();
                    foreach (var button in book.Buttons.Where(b => b.Pressed == (mode.SelectedIndex == 1)))
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                        var sprite = gallery.Picture($"demo/models/oregon-guidebook/button-{button.Id}.png", button.Name);
                        sprite.Width = button.Width; sprite.Height = button.Height;
                        row.Children.Add(sprite);
                        row.Children.Add(Label($"{button.Name}   0x{button.Id:X4}"));
                        sprites.Children.Add(row);
                    }
                }
                mode.SelectionChanged += (_, _) => DrawSprites();
                DrawSprites();
                inspectorBody.Children.Add(Label("Button artwork", "BodyStrongTextBlockStyle"));
                inspectorBody.Children.Add(mode);
                inspectorBody.Children.Add(sprites);
            }
            var inspector = Scroll(inspectorBody);
            bool drawing = false;
            string FramePath(GuidePage p) => Path.Combine("demo", "models", "oregon-guidebook", p.Id + ".png");

            FrameworkElement PageImage(GuidePage page)
            {
                // Keep the original pixel coordinates together while the Viewbox resizes the whole page.
                var canvas = new Canvas { Width = book.Width, Height = book.Height };
                var art = gallery.Picture(FramePath(page), "Guide book: " + page.Title);
                art.Width = book.Width;
                art.Height = book.Height;
                canvas.Children.Add(art);
                if (art is Image)
                {
                    foreach (var button in book.Buttons.Where(b => !b.Pressed && b.Name is "Previous" or "Next" or "Index"))
                    {
                        var destination = _index + (button.Name == "Previous" ? -1 : 1);
                        if (button.Name != "Index" && (uint)destination >= (uint)book.Pages.Length) continue;
                        var hit = new Border { Width = button.Width, Height = button.Height,
                            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
                        Canvas.SetLeft(hit, button.X);
                        Canvas.SetTop(hit, button.Y);
                        ToolTipService.SetToolTip(hit, button.Name == "Index" ? "Find a page" : button.Name + " page");
                        hit.Tapped += (_, _) =>
                        {
                            if (button.Name == "Index") find.Focus(FocusState.Programmatic);
                            else SelectPage(destination);
                        };
                        canvas.Children.Add(hit);
                    }
                }
                return new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
            }

            void DrawList()
            {
                drawing = true;
                try
                {
                    var query = find.Text.Trim();
                    var rows = _folder ? entries.Where((_, i) =>
                    {
                        var p = book.Pages[i];
                        return $"{i+1} {p.Title} {p.Body} 0x{p.Id:X4}".Contains(query, StringComparison.OrdinalIgnoreCase);
                    }).ToArray() : [];
                    list.ItemsSource = rows;
                    count.Text = $"{rows.Length} of {(_folder ? book.Pages.Length : 0)} pages";
                    var visible = _folder && rows.Contains(entries[_index]);
                    reveal.Visibility = _folder && !visible ? Visibility.Visible : Visibility.Collapsed;
                    if (visible)
                    {
                        list.SelectedItem = entries[_index];
                        list.ScrollIntoView(entries[_index]);
                    }
                }
                finally { drawing = false; }
            }

            void Draw()
            {
                back.Visibility = FromMap ? Visibility.Visible : Visibility.Collapsed;
                DrawList();
                status.Text = "";
                if (!_folder)
                {
                    view.PreviewHeader = Label("No guidebook layout", "ExploreSectionHeadingStyle");
                    view.PreviewContent = empty;
                    view.InspectorHeader = view.InspectorContent = null;
                    return;
                }
                var p = book.Pages[_index];
                previous.IsEnabled = _index > 0;
                next.IsEnabled = _index + 1 < book.Pages.Length;
                pageNumber.Text = $"Page {_index+1} of {book.Pages.Length}";
                view.PreviewHeader = Label(p.Title, "ExploreSectionHeadingStyle");
                if (recordText is not null) recordText.Text = p.Body;
                else
                {
                    picture.Content = PageImage(p);
                    text.Text = p.Body;
                }
                view.PreviewContent = pageBody;
                view.InspectorHeader = Label(records ? "Record details" : "Document details", "ExploreSectionHeadingStyle");
                details.Children.Clear();
                foreach (var (name, value) in new[] {
                    ("Page", (_index+1).ToString()), ("Body resource", $"RCDATA 0x{p.Id:X4}"),
                    ("Title string", (2000+_index).ToString()), ("Module", book.Module), ("Dialog", "RT_DIALOG 250"),
                    ("Button artwork", "Oregon32.exe"), ("Language", "0x0409") })
                    details.Children.Add(ExplorePropertyRow.Text(name, value));
                view.InspectorContent = inspector;
            }
            _reset.Add(() =>
            {
                find.Text = "";
                mode.SelectedIndex = scale.SelectedIndex = 0;
                transcript.IsExpanded = false;
            });
            find.TextChanged += (_, _) => DrawList();
            list.SelectionChanged += (_, _) => {
                if (!drawing && list.SelectedItem is ListViewItem { Tag: int index } && index != _index) SelectPage(index);
            };
            previous.Click += (_, _) => { if (_index > 0) { SelectPage(_index - 1); } };
            next.Click += (_, _) => { if (_index + 1 < book.Pages.Length) { SelectPage(_index + 1); } };
            save.Click += async (_, _) => {
                var p = book.Pages[_index];
                try
                {
                    var file = await gallery._picker.PickSaveFileAsync($"Guidebook-{p.Id}.png", "PNG image", [".png"]);
                    if (file is not null) await File.WriteAllBytesAsync(file, await File.ReadAllBytesAsync(Path.Combine(gallery._artwork!, FramePath(p))));
                }
                catch (Exception error) { status.Text = error.Message; }
            };
            _refresh.Add(Draw);
            Draw();
            return view;
        }
    }
}
