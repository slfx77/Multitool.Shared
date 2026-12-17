// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Layout;
using System.Text;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private static string[] DocumentActions(string type) => type switch
    {
        "PDF" => ["Save text", "Save page as PNG", "Save all pictures"],
        "Image" => ["Save as PNG"], "Database" => ["Save table as CSV"],
        "Audio" => ["Save as WAV"], "Text" => ["Save as UTF-8"],
        "Web" => ["Save text"], _ => ["Extract contents"]
    };

    private static (string, string, string) DocumentOutput(DocumentEntry entry)
    {
        var (format, extension) = entry.Type switch
        {
            "PDF" or "Web" => ("Text", ".txt"), "Text" => ("UTF-8", ".txt"),
            "Image" => ("PNG", ".png"), "Database" => ("CSV", ".csv"), "Audio" => ("WAV", ".wav"),
            _ => ("Folder", "/")
        };
        return (entry.Name, format, Path.GetFileNameWithoutExtension(entry.Name) + extension);
    }

    private static SolidColorBrush DocumentBrush(uint rgb) =>
        new(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    private static Image Harbor()
    {
        var image = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(image, "Sun rising over pines and a still blue lake");
        image.Loaded += async (_, _) =>
        {
            if (image.Source != null) { return; }
            var svg = new SvgImageSource { RasterizePixelWidth = 1040 };
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(DocumentData.Value.Art)).AsRandomAccessStream();
            try
            {
                if (await svg.SetSourceAsync(input) == SvgImageSourceLoadStatus.Success) { image.Source = svg; }
                else { AutomationProperties.SetName(image, "Harbor view unavailable"); }
            }
            catch (Exception e) { AutomationProperties.SetName(image, e.Message); }
        };
        return image;
    }

    private static void HighlightDocument(Button button, bool tile, bool selected)
    {
        button.ClearValue(Control.BackgroundProperty);
        button.ClearValue(Control.BorderBrushProperty);
        if (!tile && !selected) { button.Background = null; }
        if (selected && Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent))
        {
            button.BorderBrush = (Brush)accent;
        }
        else if (!tile) { button.BorderBrush = null; }
    }

    private static Grid DocumentItem(DocumentEntry file, bool tile, bool selected, bool marked,
        Action choose, Action openArchive, Action<bool> check)
    {
        var grid = new Grid();
        var body = new StackPanel { Spacing = 7, Orientation = tile ? Orientation.Vertical : Orientation.Horizontal };
        if (tile && file.Type is "PDF" or "Image")
        {
            var art = Harbor();
            art.Height = 73;
            body.Children.Add(art);
        }
        else
        {
            var tag = Label(file.Type switch
            {
                "Database" => "DB", "Web" => "HTM", "Audio" => "AIF",
                _ => Path.GetExtension(file.Name)[1..].ToUpperInvariant()
            }, "ExploreMetadataStyle");
            tag.FontSize = 10;
            tag.Foreground = DocumentBrush(0xFFFFFF);
            tag.HorizontalAlignment = HorizontalAlignment.Center;
            tag.VerticalAlignment = VerticalAlignment.Center;
            body.Children.Add(new Border
            {
                Width = tile ? 45 : 30, Height = tile ? 41 : 23, Child = tag,
                Margin = tile ? new Thickness(0, 16, 0, 16) : new Thickness(0),
                Background = DocumentBrush(file.Type switch
                {
                    "PDF" => 0x69362Du, "Archive" => 0x65491Eu,
                    "Database" or "Image" => 0x265342u, _ => 0x2D485Du
                })
            });
        }
        var name = Label(file.Name);
        name.FontSize = 13;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        body.Children.Add(name);
        var button = DocId(new Button
        {
            Content = body, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = tile ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            Padding = tile ? new Thickness(5) : new Thickness(32, 7, 5, 7),
            BorderThickness = tile ? new Thickness(1) : new Thickness(3, 0, 0, 0)
        }, "Files.Open." + file.Id);
        AutomationProperties.SetName(button, file.Name);
        ToolTipService.SetToolTip(button, file.Name);
        HighlightDocument(button, tile, selected);
        button.SizeChanged += (_, e) => name.MaxWidth = Math.Max(1, e.NewSize.Width - (tile ? 12 : 80));
        button.Click += (_, _) => choose();
        if (file.Id == "box") { button.DoubleTapped += (_, _) => openArchive(); }
        grid.Children.Add(button);
        var mark = DocId(new CheckBox
        {
            IsChecked = marked, MinWidth = 0, Width = 28, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = tile ? VerticalAlignment.Top : VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0), Opacity = marked ? 1 : 0
        }, "Files.Check." + file.Id);
        AutomationProperties.SetName(mark, "Check " + file.Name);
        grid.PointerEntered += (_, _) => mark.Opacity = 1;
        grid.PointerExited += (_, _) => mark.Opacity = mark.IsChecked == true || mark.FocusState != FocusState.Unfocused ? 1 : 0;
        mark.GotFocus += (_, _) => mark.Opacity = 1;
        mark.LostFocus += (_, _) => mark.Opacity = mark.IsChecked == true ? 1 : 0;
        mark.Click += (_, _) => check(mark.IsChecked == true);
        grid.Children.Add(mark);
        return grid;
    }

    private static FrameworkElement StationGrid(string[][] data, bool onPaper)
    {
        var grid = new Grid { ColumnSpacing = 0, MinWidth = onPaper ? 0 : 350 };
        int first = onPaper ? 1 : 0;
        string[] headers = ["No.", "Station", "Departure", "Boarding"];
        for (int c = first; c < headers.Length; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(c == 0 ? .45 : 1, GridUnitType.Star) });
        }
        foreach (var row in data.Prepend(headers))
        {
            int r = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int c = first; c < headers.Length; c++)
            {
                var text = Label(row[c], r == 0 ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle");
                text.FontSize = onPaper ? 12 : 13;
                if (onPaper) { text.Foreground = DocumentBrush(0x193938); }
                var cell = new Border
                {
                    Child = text, Padding = new Thickness(7, 6, 7, 6),
                    BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = DocumentBrush(onPaper ? 0xC4C9BAu : 0x555555u)
                };
                if (r == 0 && onPaper) { cell.Background = DocumentBrush(0xE4E7DA); }
                Grid.SetRow(cell, r); Grid.SetColumn(cell, c - first);
                grid.Children.Add(cell);
            }
        }
        return grid;
    }

    private static ScrollViewer DocumentScroll(FrameworkElement child) => new()
    {
        Content = child, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(14)
    };

    private static FrameworkElement Paper(int page)
    {
        var book = DocumentData.Value;
        var sheet = new StackPanel { Spacing = 16 };
        TextBlock Line(string text, double size, bool serif = false)
        {
            var line = Label(text);
            line.Foreground = DocumentBrush(0x193938);
            line.FontSize = size;
            line.IsTextSelectionEnabled = true;
            if (serif) { line.FontFamily = new FontFamily("Georgia"); }
            sheet.Children.Add(line);
            return line;
        }
        Line("NORTH SHORE RAILWAY    /    1996", 11).CharacterSpacing = 135;
        sheet.Children.Add(new Border { Height = 1, Background = DocumentBrush(0x3D6866) });
        Line(book.Chapters[page], 46, true).FontWeight = Microsoft.UI.Text.FontWeights.Bold;
        Line(page == 0 ? "A summer guide to the lakeside line" : "Travel notes", 13);
        if (page != 2) { sheet.Children.Add(Harbor()); }
        Line(book.Prose[page], 15, true).LineHeight = 23;
        if (page != 1) { sheet.Children.Add(StationGrid(book.Stops, true)); }
        sheet.Children.Add(new Border { Height = 1, Background = DocumentBrush(0x88988C) });
        var footer = Line($"FIELD GUIDE    ·    0{page + 1}", 11);
        footer.TextAlignment = TextAlignment.Right;
        return new Border { Background = DocumentBrush(0xF8F4E9), Child = sheet, Padding = new Thickness(32), MinHeight = 820 };
    }

    private static FrameworkElement DocumentDatabase()
    {
        var book = DocumentData.Value;
        var tables = Options("Documents.Database.Table", "Table", ["Stations", "Connections"]);
        var sections = Options("Documents.Database.Components", "Database section", book.Sections.Keys.ToArray());
        var profile = Options("Documents.Database.TextProfile", "Text profile", book.Profiles);
        var search = DocId(new TextBox { PlaceholderText = "Search database" }, "Database.Search");
        AutomationProperties.SetName(search, "Search database");
        var body = new StackPanel { Spacing = 9 };
        var table = ToolBar(tables, sections, profile);
        var bar = Column(table, search);
        int position = 0;
        void Draw()
        {
            body.Children.Clear();
            if (sections.SelectedItem is not string key) { return; }
            bool ticket = key == "Layout viewer";
            search.Visibility = ticket ? Visibility.Collapsed : Visibility.Visible;
            tables.Visibility = key is "Layout viewer" or "Records" or "Fields" ? Visibility.Visible : Visibility.Collapsed;
            string[][] stops = tables.SelectedIndex == 0 ? book.Stops : [book.Stops[0], book.Stops[2]];
            var rows = (key == "Records" || ticket ? stops : book.Sections[key])
                .Where(row => ticket || row.Any(value => value.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();
            body.Children.Add(Label($"{rows.Length} {(ticket || key == "Records" ? "records" : "items")} · {profile.SelectedItem}", "ExploreMetadataStyle"));
            if (rows.Length == 0) { body.Children.Add(Label("No matching items.")); return; }
            if (ticket)
            {
                position = Math.Clamp(position, 0, rows.Length - 1);
                var chosen = Options("Documents.Database.Layout.Record", "Layout record", rows.Select(r => r[1]).ToArray());
                chosen.SelectedIndex = position;
                chosen.SelectionChanged += (_, _) =>
                {
                    if (chosen.SelectedIndex >= 0) { position = chosen.SelectedIndex; Draw(); }
                };
                var previous = DocId(Command("‹", () => { position--; Draw(); }), "Database.Layout.Previous");
                var next = DocId(Command("›", () => { position++; Draw(); }), "Database.Layout.Next");
                AutomationProperties.SetName(previous, "Previous record");
                AutomationProperties.SetName(next, "Next record");
                previous.IsEnabled = position > 0;
                next.IsEnabled = position < rows.Length - 1;
                var navigation = new Grid { ColumnSpacing = 6 };
                navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                navigation.ColumnDefinitions.Add(new ColumnDefinition());
                navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(chosen, 1);
                Grid.SetColumn(next, 2);
                navigation.Children.Add(previous);
                navigation.Children.Add(chosen);
                navigation.Children.Add(next);
                body.Children.Add(navigation);
                var station = Label(rows[position][1]);
                station.FontFamily = new FontFamily("Georgia");
                station.FontSize = 25;
                var service = Label(rows[position][2] + "  ·  " + rows[position][3]);
                station.Foreground = service.Foreground = DocumentBrush(0x193938);
                body.Children.Add(new Border
                {
                    BorderThickness = new Thickness(10, 0, 0, 0),
                    BorderBrush = DocumentBrush(0x397174), Background = DocumentBrush(0xF8F4E9),
                    Padding = new Thickness(22), Margin = new Thickness(0, 9, 0, 0),
                    Child = new StackPanel { Spacing = 4, Children = { station, service } }
                });
            }
            else if (key == "Records") { body.Children.Add(StationGrid(rows, false)); }
            else
            {
                foreach (var row in rows) { body.Children.Add(ExplorePropertyRow.Text(row[0], row[1])); }
            }
        }
        tables.SelectionChanged += (_, _) => { position = 0; Draw(); };
        sections.SelectionChanged += (_, _) => { search.Text = ""; Draw(); };
        profile.SelectionChanged += (_, _) => Draw();
        search.TextChanged += (_, _) => Draw();
        Draw();
        return DocumentBar(bar, DocumentScroll(body));
    }

    private FrameworkElement DocumentPreview(DocumentEntry file, string mode, int page, int zoom,
        Action<int, int> move, Action wiki)
    {
        var book = DocumentData.Value;
        switch (mode)
        {
            case "Pages":
            case "Images":
                bool paper = mode == "Pages";
                int[] widths = paper ? [0, 372, 496, 744] : [0, 520, 1040];
                var size = Options("Documents.Viewer.Zoom", paper ? "Page zoom" : "Image zoom",
                    paper ? ["Fit width", "75%", "100%", "150%"] : ["Fit width", "100%", "200%"]);
                int current = paper ? zoom : 0;
                size.SelectedIndex = current;
                var body = paper ? Paper(page) : Harbor();
                var area = DocumentScroll(body);
                area.Background = DocumentBrush(0x191919);
                void Resize() => body.Width = current == 0 ? Math.Max(1, area.ActualWidth - 40) : widths[current];
                area.SizeChanged += (_, _) => Resize();
                size.SelectionChanged += (_, _) =>
                {
                    if (size.SelectedIndex < 0) { return; }
                    current = size.SelectedIndex;
                    if (paper) { move(page, current); } else { Resize(); }
                };
                if (!paper) { return DocumentBar(ToolBar(size, Label("Harbor view · 520 × 282")), area); }
                var prev = DocId(Command("‹", () => move(page - 1, current)), "Viewer.Previous");
                var next = DocId(Command("›", () => move(page + 1, current)), "Viewer.Next");
                AutomationProperties.SetName(prev, "Previous page");
                AutomationProperties.SetName(next, "Next page");
                prev.IsEnabled = page > 0;
                next.IsEnabled = page < 2;
                return DocumentBar(ToolBar(prev, Label($"{page + 1} of 3"), next, size), area);
            case "Text":
                var text = Label(file.Title + "\n\n" + string.Join("\n\n", book.Prose));
                text.IsTextSelectionEnabled = true;
                var wrap = DocId(ToolCheck("Wrap text", true), "Viewer.Text.Wrap");
                var container = Scroll(text);
                wrap.Click += (_, _) =>
                {
                    bool on = wrap.IsChecked == true;
                    container.HorizontalScrollMode = on ? ScrollMode.Disabled : ScrollMode.Auto;
                    container.HorizontalScrollBarVisibility = on ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
                    text.TextWrapping = on ? TextWrapping.Wrap : TextWrapping.NoWrap;
                };
                var status = Label("", "ExploreMetadataStyle");
                var copy = DocId(Command("Copy text", () =>
                {
                    try
                    {
                        var data = new DataPackage();
                        data.SetText(text.Text);
                        Clipboard.SetContent(data);
                        status.Text = "Copied";
                    }
                    catch (Exception ex) { status.Text = ex.Message; }
                }), "Viewer.Text.Copy");
                return DocumentBar(ToolBar(wrap, copy, status), container);
            case "Media":
                var audio = SilentResponse(20, out _documentPause);
                var player = Scroll(audio);
                player.VerticalContentAlignment = VerticalAlignment.Center;
                return player;
            case "Web":
                return Scroll(Column(Label("North Shore Railway", "TitleTextBlockStyle"), Label(book.Prose[0]), Command("Open Wiki", wiki)));
            case "Database":
                return DocumentDatabase();
            default:
                string[] parts = file.Id == "box" ? book.Inside.Select(f => f.Name).ToArray() : ["Header", "Contents", "Metadata"];
                var message = Label("Select a part to preview the save action.", "ExploreMetadataStyle");
                var save = DocId(new Button { Content = "Save part" }, "Viewer.SavePart");
                var list = Picker(parts, i => { save.IsEnabled = true; message.Text = ""; });
                save.IsEnabled = false;
                save.Click += (_, _) => message.Text = "Save part · " + parts[list.SelectedIndex] + " · Preview only";
                var actions = Column(save, list, message);
                return Scroll(actions);
        }
    }

    private FrameworkElement DocumentWiki()
    {
        var book = DocumentData.Value;
        var (header, bar) = SampleSource(DocumentOrigins[_documentOrigin]);
        bar.SourcePath = book.Folder;
        header.SourceLabel = "Document folder";
        var trail = new Stack<int>();
        string[] names = ["North Shore Railway", "Stations", "Ferry connection"];
        var article = new StackPanel { MaxWidth = 800, Spacing = 16, Margin = new Thickness(20) };
        var reader = Scroll(article);
        int current = 0;
        var back = DocId(new Button { Content = "Back" }, "Wiki.Back");
        var home = DocId(new Button { Content = "Home" }, "Wiki.Home");
        back.Click += (_, _) => { if (trail.TryPop(out int index)) { Show(index); } };
        home.Click += (_, _) => Go(0);
        DocumentSourceCommands(bar, "Documents.Wiki.Source", () => { trail.Clear(); Show(0); });
        void Go(int index) { trail.Push(current); Show(index); }
        void Show(int index)
        {
            current = index;
            back.IsEnabled = trail.Count > 0;
            home.IsEnabled = current != 0;
            article.Children.Clear();
            article.Children.Add(DocId(Label(names[index], "TitleTextBlockStyle"), "Wiki.Title"));
            article.Children.Add(Label(book.Prose[index]));
            if (index == 0) { article.Children.Add(Harbor()); }
            if (index == 1) { article.Children.Add(DocumentScroll(StationGrid(book.Stops, false))); }
            article.Children.Add(Label("Related pages", "BodyStrongTextBlockStyle"));
            foreach (int i in Enumerable.Range(0, names.Length).Where(i => i != index))
            {
                article.Children.Add(DocId(Command(names[i], () => Go(i)), $"Wiki.Open.{i}"));
            }
            reader.ChangeView(null, 0, null, true);
        }
        var view = DocumentBar(header, DocumentBar(ToolBar(back, home,
            Label(book.Folder + " / Wiki", "ExploreMetadataStyle")), reader));
        view.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
            header.PlatformLabel = DocumentOrigins[_documentOrigin]);
        Show(0);
        return view;
    }
}
