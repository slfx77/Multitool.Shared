// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Document Multitool's Files page over the concept's invented North Shore folder.</summary>
internal sealed class WorkspaceDocuments : IAsyncDisposable
{
    private const double PageMargin = 16;
    private const double ScrollBarWidth = 15;
    private static readonly string[] ViewIds = ["Database", "Media", "Pages", "Web", "Text", "Images", "Structure"];
    private readonly string _site;
    private readonly JsonElement _data;
    private readonly HashSet<string> _checked;
    private readonly BrowserFilterController<Row> _filter = new(static row => [row.DisplayName]);
    private readonly List<Row> _rows;
    private readonly FileWorkspace _view;
    private readonly PageBar _pages;
    private readonly Image _page = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer _paper;
    private readonly StackPanel _details = new();
    private readonly StackPanel _export = new();
    private readonly ComboBox _types = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _textTitle = new() { Style = Style("SubtitleTextBlockStyle") };
    private readonly Grid _structure = new();
    private readonly Grid _play = new() { Padding = new Thickness(WorkspaceMetrics.Inset) };
    private WorkspaceVoice? _sound;
    private WorkspaceToolTable? _parts;
    private WorkspaceToolTable? _stations;

    private WorkspaceDocuments(string site, JsonElement data, LocalizationController localization, bool marked)
    {
        (_site, _data) = (site, data);
        _checked = marked ? ["guide", "stops", "cover", "sound"] : [];
        _rows = [.. data.GetProperty("files").EnumerateArray().Select(Read)];
        foreach (var row in _rows)
            row.BindExportCheck(() => _checked.Contains(row.Reference), on =>
            {
                if (on) _checked.Add(row.Reference);
                else _checked.Remove(row.Reference);
                Count();
            });
        _pages = new PageBar(localization, "Files.Pages");
        _paper = new ScrollViewer
        {
            Content = new Border { Child = _page, Padding = new Thickness(PageMargin) },
            HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        _types.ItemsSource = new[] { "All types" }.Concat(_rows.Select(row => row.Type).Distinct()).ToArray();
        _types.SelectedIndex = 0;
        AutomationProperties.SetName(_types, "File type");
        _view = new FileWorkspace(localization, new FileWorkspaceParts
        {
            Filters = PanelRow.Above("File type", _types),
            Views =
            [
                new("Database", "Workspace.Database", Database()), new("Media", "Workspace.Play", _play), new("Pages", "Workspace.Pages", Stack(_pages, Scene(_paper))),
                new("Web", "Workspace.WebPage", Web()), new("Text", "Workspace.Text", Text()), new("Images", "Workspace.Images", Images()),
                new("Structure", "Workspace.Structure", _structure)
            ],
            Pages = [new("Details", "Workspace.Details", _details), new("Export", "Workspace.ModelExport", _export)]
        });
        Place();
        _pages.SetPages(3);
        _pages.PageChanged += (_, _) => ShowPage();
        _pages.ZoomChanged += (_, _) => Fit();
        _paper.SizeChanged += (_, _) => Fit();
        _types.SelectionChanged += (_, _) => Filter();
        _view.Toolbar.SearchChanged += (_, _) => Filter();
        _view.ViewChanged += (_, _) => Play(localization);
        _view.SelectAllRequested += (_, _) => SetChecks(true);
        _view.DeselectAllRequested += (_, _) => SetChecks(false);
        _view.Gallery.ItemsView.SelectionChanged += (_, _) => { if (_view.Gallery.ItemsView.SelectedItem is Row row) Show(row); };
    }

    private sealed class Row : ThumbnailItem<string>, IFileKindRow
    {
        internal required string Type { get; init; }
        internal required string Size { get; init; }
        internal required string Title { get; init; }
        internal required IReadOnlyList<string> Modes { get; init; }
        public FileKindTone KindTone => Type switch
        {
            "PDF" => FileKindTone.Document, "Image" or "Database" => FileKindTone.Data, "Archive" => FileKindTone.Archive, _ => FileKindTone.Plain
        };
        public override string Caption => Size;
        public override string ListCaption => Type == "Archive" ? "Archive · ZIP" : $"{Type} · {Size}";
        public override string AutomationKey => Reference;
        public override string TypeLabel => Type switch
        {
            "Database" => "DB", "Archive" => "ZIP", "Image" => "PNG", "Audio" => "AIF", "Text" => "TXT", "Web" => "HTM", _ => "PDF"
        };
        public override string Badge => string.Empty;
        public override bool CanRequestThumbnail => false;
    }

    /// <summary>Opens the file the address names, or the folder's first.</summary>
    internal static async Task<(WorkspaceDocuments Owner, FileWorkspace View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var data = await WorkspaceTool.ReadAsync(site, "doc-tools", "north-shore.json");
        string[] address = route.Split('/');
        string mode = address.ElementAtOrDefault(3) ?? string.Empty;
        var owner = new WorkspaceDocuments(site, data, localization, marked: mode == "export");
        await owner.TablesAsync(localization);
        await owner._view.InitializeAsync();
        owner._view.Gallery.ViewMode = mode == "tiles" ? BrowserViewMode.Thumbnails : BrowserViewMode.List;
        owner._view.Toolbar.SetSearchCaption(static _ => "Find a file");
        owner._view.Gallery.ItemsView.ItemsSource = owner._filter.VisibleItems;
        owner._filter.ReplaceItems(owner._rows);
        owner.Filter();
        owner._view.Gallery.ItemsView.SelectedItem = owner._rows.FirstOrDefault(row => row.Reference == address.ElementAtOrDefault(2)) ?? owner._rows[0];
        if (mode == "export") owner._view.ShowPage("Export");
        else if (ViewIds.FirstOrDefault(id => id.Equals(mode, StringComparison.OrdinalIgnoreCase)) is { } view) owner._view.ShowView(view);
        return (owner, owner._view);
    }

    /// <summary>One page of the folder's generated wiki, under its own bar.</summary>
    internal static async Task<UIElement> CreateWikiAsync(string site)
    {
        var data = await WorkspaceTool.ReadAsync(site, "doc-tools", "north-shore.json");
        var bar = new ToolBar();
        bar.Add(new Button { Content = "Back", IsEnabled = false });
        bar.Add(new Button { Content = "Wiki home", IsEnabled = false });
        bar.Add(PanelRow.Note("North Shore Archive / Wiki"));
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20 };
        foreach (string name in new[] { "Stations", "Ferry connection" }) links.Children.Add(Link(name, () => { }));
        var article = new StackPanel
        {
            MaxWidth = 800, Padding = new Thickness(WorkspaceMetrics.Inset, 20, WorkspaceMetrics.Inset, 20), Spacing = 18,
            Children =
            {
                new TextBlock { Text = "North Shore Railway", FontSize = 32, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                Prose(data.GetProperty("prose")[0].GetString()!),
                new Image { Source = Picture(site, "landscape"), Stretch = Stretch.Uniform },
                WorkspaceTool.Text("Related pages", strong: true), links
            }
        };
        return Stack(bar, new ScrollViewer { Content = article });
    }

    public async ValueTask DisposeAsync()
    {
        _filter.Dispose();
        await _view.DisposeAsync();
        if (_sound is not null) await _sound.DisposeAsync();
        if (_parts is not null) await _parts.DisposeAsync();
        if (_stations is not null) await _stations.DisposeAsync();
    }

    private static Row Read(JsonElement file) => new()
    {
        Reference = file.GetProperty("id").GetString()!, DisplayName = file.GetProperty("name").GetString()!, Type = file.GetProperty("type").GetString()!,
        Size = file.GetProperty("size").GetString()!, Title = file.GetProperty("title").GetString()!,
        Modes = [.. file.GetProperty("modes").EnumerateArray().Select(mode => mode.GetString()!)]
    };

    private void Place()
    {
        _view.Location.Add(Icon("\uE74A", "Up one level (Alt+Up)", enabled: false));
        _view.Location.Add(Icon("\uE72C", "Refresh (F5)", enabled: true));
        _view.Location.Add(Link("North Shore Archive", () => { }));
        _view.Location.Add(PanelRow.Note($"{_rows.Count} files"), stretches: true);
        _view.Location.Add(WorkspaceTool.Text("Text origin"));
        var origin = WorkspaceTool.Choice("Classic Mac OS", "Windows", "DOS", "No hint");
        AutomationProperties.SetName(origin, "Text origin");
        _view.Location.Add(origin);
    }

    private async Task TablesAsync(LocalizationController localization)
    {
        _parts = await WorkspaceToolTable.CreateAsync(_site, localization, [new("Part")], [.. new[] { "Header", "Contents", "Metadata" }.Select(name => new ToolRow(name, name))]);
        _parts.Binding.ShowsHeader = false;
        var save = new Button { Content = "Save selected part…", IsEnabled = false };
        _parts.Binding.SelectionChanged += (_, _) => save.IsEnabled = _parts.Binding.SelectedItem is not null;
        var bar = new ToolBar();
        bar.Add(save);
        Fill(_structure, bar, _parts.View, Foot("Select a part to save it."));
        _stations = await WorkspaceToolTable.CreateAsync(_site, localization, [new("No.", 104), new("Station", 167), new("Departure", 154), new("Boarding") { Least = 96 }],
            [.. _data.GetProperty("stops").EnumerateArray().Select(stop => new ToolRow(stop[1].GetString()!, [.. stop.EnumerateArray().Select(cell => cell.GetString())]))]);
        _records.Content = _stations.View;
    }

    private readonly ContentPresenter _records = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };

    private Grid Database()
    {
        var find = new TextBox { PlaceholderText = "Search stored values" };
        var choices = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        ComboBox[] all = [WorkspaceTool.Choice("Stations", "Connections"), WorkspaceTool.Choice("Records", "Media", "Tables", "Fields", "Layout viewer"), WorkspaceTool.Choice("Automatic", "Mac Japanese", "Mac Roman")];
        string[] names = ["Table", "Database components", "Text encoding"];
        for (int i = 0; i < all.Length; i++)
        {
            choices.ColumnDefinitions.Add(new ColumnDefinition());
            AutomationProperties.SetName(all[i], names[i]);
            Grid.SetColumn(all[i], i);
            choices.Children.Add(all[i]);
        }
        var head = new StackPanel { Style = Style("WorkspaceFieldsStyle"), Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap), Children = { choices, find } };
        var page = new Grid();
        Fill(page, head, _records, Foot("4 records · Automatic"));
        return page;
    }

    private StackPanel Web() => new()
    {
        Padding = new Thickness(WorkspaceMetrics.Inset, 18, WorkspaceMetrics.Inset, 18), Spacing = 16,
        Children =
        {
            new TextBlock { Text = "North Shore Railway", Style = Style("SubtitleTextBlockStyle") },
            Prose(_data.GetProperty("prose")[0].GetString()!), Link("Open Wiki", () => { })
        }
    };

    private Grid Text()
    {
        var text = new StackPanel { Padding = new Thickness(WorkspaceMetrics.Inset, 18, WorkspaceMetrics.Inset, 18), Spacing = 18, Children = { _textTitle } };
        foreach (var line in _data.GetProperty("prose").EnumerateArray()) text.Children.Add(Prose(line.GetString()!));
        var scroll = new ScrollViewer { Content = text, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        var wrap = new ToggleButton { Content = "Wrap lines" };
        wrap.Checked += (_, _) => Wrap(true);
        wrap.Unchecked += (_, _) => Wrap(false);
        Wrap(false);
        var bar = new ToolBar();
        bar.Add(wrap);
        bar.Add(new Button { Content = "Copy all" });
        return Stack(bar, scroll);

        void Wrap(bool on)
        {
            scroll.HorizontalScrollMode = on ? ScrollMode.Disabled : ScrollMode.Auto;
            scroll.HorizontalScrollBarVisibility = on ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            foreach (var line in text.Children.OfType<TextBlock>()) line.TextWrapping = on ? TextWrapping.Wrap : TextWrapping.NoWrap;
        }
    }

    private Grid Images()
    {
        var picture = new Image { Source = Picture(_site, "landscape"), Stretch = Stretch.Uniform, Margin = new Thickness(PageMargin) };
        var choice = WorkspaceTool.Choice("Image 1");
        var zoom = WorkspaceTool.Choice("Fit width", "100%", "200%");
        AutomationProperties.SetName(choice, "Picture");
        AutomationProperties.SetName(zoom, "Image zoom");
        var bar = new ToolBar();
        bar.Add(WorkspaceTool.Text("Picture"));
        bar.Add(choice);
        bar.Add(zoom);
        bar.Count.Text = "520 × 282 · PNG";
        return Stack(bar, Scene(picture));
    }

    private void SetChecks(bool on)
    {
        foreach (var row in on ? _filter.VisibleItems.ToList() : _rows)
        {
            if (on) _checked.Add(row.Reference);
            else _checked.Remove(row.Reference);
            row.RefreshExportCheck();
        }
        Count();
    }

    private void Filter()
    {
        string? type = _types.SelectedIndex > 0 ? (string)_types.SelectedItem : null;
        _filter.SetFilter(_view.Toolbar.Query, row => type is null || row.Type == type);
        Count();
    }

    private void Count()
    {
        int shown = _filter.VisibleItems.Count;
        _view.Status = $"{(shown == _rows.Count ? $"{shown}" : $"{shown} of {_rows.Count}")} items · {_checked.Count} checked";
        _view.SetSelection(_filter.VisibleItems.Any(row => !_checked.Contains(row.Reference)), _checked.Count > 0);
        ShowExport();
    }

    private void Show(Row row)
    {
        _view.ShowName(row.DisplayName, command: row.Type == "Archive" ? new Button { Content = "Open archive" } : null);
        _view.ShowViews([.. row.Modes]);
        _view.ShowView(row.Modes[0]);
        _textTitle.Text = row.Title;
        ShowPage();
        _details.Children.Clear();
        _details.Children.Add(new PanelSection("File", folds: true, open: true, PanelRow.Facts(("Name", row.DisplayName), ("Format", row.Type), ("Size", row.Size))));
        (string, string)[] contents = [("Title", row.Title), ("Origin", "Classic Mac OS"), .. row.Type == "PDF" ? [("Pages", "3"), ("Images", "2"), ("Page size", "Letter")] : Array.Empty<(string, string)>()];
        _details.Children.Add(new PanelSection("Contents", folds: true, open: true, PanelRow.Facts(contents)));
        var links = new StackPanel();
        foreach (string mode in row.Modes)
        {
            var link = Link(mode switch { "Media" => "Play", "Web" => "Web page", _ => mode }, () => _view.ShowView(mode));
            (link.Height, link.VerticalContentAlignment) = (33, VerticalAlignment.Center);
            links.Children.Add(link);
        }
        _details.Children.Add(new PanelSection("Available views", folds: true, open: true, links));
        ShowExport();
    }

    private void ShowExport()
    {
        if (_view.Gallery.ItemsView.SelectedItem is not Row row) return;
        string[] saves = row.Type switch
        {
            "PDF" => ["Save recovered text…", "Save selected picture…", "Save all pictures…", "Save page as PNG"],
            "Database" => ["Save database preservation package…", "Save table as CSV…"],
            "Audio" => ["Save as WAV sound…"], "Text" or "Web" => ["Save recovered text…"], "Image" => ["Save selected picture…"], "Archive" => ["Extract contents"], _ => []
        };
        int shown = _filter.VisibleItems.Count;
        _export.Children.Clear();
        _export.Children.Add(new PanelSection("Save this file", folds: true, open: true, [new Button { Content = "Save original file…" }, .. saves.Select(name => new Button { Content = name })]));
        _export.Children.Add(new PanelSection("Convert", folds: true, open: true, new Button { Content = $"Convert selected ({_checked.Count})…", IsEnabled = _checked.Count > 0 },
            new Button { Content = $"Convert listed ({shown})…", IsEnabled = shown > 0 }, new Button { Content = $"Save listed originals ({shown})…", IsEnabled = shown > 0 }));
        if (_checked.Count == 0) return;
        var outputs = new StackPanel();
        foreach (var file in _rows.Where(file => _checked.Contains(file.Reference)))
        {
            string name = Path.GetFileNameWithoutExtension(file.DisplayName) + file.Type switch { "PDF" or "Text" or "Web" => ".txt", "Database" => ".csv", "Image" => ".png", "Audio" => ".wav", _ => string.Empty };
            var line = PanelRow.Amount(file.DisplayName, PanelRow.Note(name));
            line.Height = 32;
            outputs.Children.Add(new Border { Child = line, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush"));
        }
        _export.Children.Add(new PanelSection("Output review", folds: true, open: true, PanelRow.Note($"{_checked.Count} checked"), outputs));
    }

    // The player every sound has. Nothing plays by itself; a made-up tone stands for the sound.
    private void Play(LocalizationController localization)
    {
        if (_view.View != "Media" || _sound is not null) return;
        _sound = WorkspaceVoice.Create(localization, 20, volume: true);
        _sound.View.Volume = .8;
        _play.Children.Add(new StackPanel { Spacing = WorkspaceMetrics.Gap, Children = { PanelRow.Note("44,100 Hz · 16-bit · Stereo"), _sound.View } });
    }

    private void ShowPage()
    {
        _page.Source = Picture(_site, $"page-{_pages.Page + 1}");
        Fit();
    }

    private void Fit()
    {
        double width = 496, height = _pages.Page == 0 ? 722 : 642;
        double scale = _pages.Zoom.ScaleFor(width, height, _paper.ActualWidth - (2 * PageMargin) - ScrollBarWidth, _paper.ActualHeight - (2 * PageMargin));
        (_page.Width, _page.Height) = (width * scale, height * scale);
        _pages.ShownScale = scale;
    }

    private static TextBlock Prose(string text)
    {
        var line = WorkspaceTool.Text(text);
        (line.TextWrapping, line.LineHeight) = (TextWrapping.Wrap, 21);
        return line;
    }

    private static Style Style(string key) => (Style)Application.Current.Resources[key];

    private static BitmapImage Picture(string site, string name) => new(new Uri(Path.Combine(site, "doc-tools", name + ".png")));

    private static Border Scene(UIElement content)
    {
        var scene = new Border { Child = content };
        scene.Paint(Border.BackgroundProperty, "ExploreSceneBrush");
        return scene;
    }

    private static ContentPresenter Foot(string text) => new() { Style = Style("WorkspaceFooterStyle"), Content = PanelRow.Note(text) };

    private static Grid Stack(FrameworkElement bar, FrameworkElement body)
    {
        var page = new Grid();
        Fill(page, bar, body);
        return page;
    }

    private static void Fill(Grid page, params FrameworkElement[] rows)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            page.RowDefinitions.Add(new RowDefinition { Height = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetRow(rows[i], i);
            page.Children.Add(rows[i]);
        }
    }

    private static Button Icon(string glyph, string name, bool enabled)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 14 }, Style = Style("WorkspaceIconButtonStyle"), IsEnabled = enabled };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    private static HyperlinkButton Link(string text, Action open)
    {
        var link = new HyperlinkButton { Content = text, Style = Style("WorkspaceLinkStyle") };
        link.Click += (_, _) => open();
        return link;
    }
}
