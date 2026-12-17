using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Supplies reviewed New Vegas records to the same reusable native gallery an application hosts.</summary>
internal sealed partial class ActorBrowserPreview : IAsyncDisposable
{
    private const string FeaturedId = "00C00678";

    private sealed record Sample(string Id, string Editor, string Name, string Kind, string? Race,
        string[][]? Display, string[][]? Statistics, string[][]? Inventory);

    private sealed class ActorRow(Sample sample) : ThumbnailItem<string>
    {
        public Sample Record => sample;
        public override string Caption => ShowEditorId ? sample.Editor : Reference;
        public override string ListCaption => sample.Editor + " · " + Reference;
        public override string AutomationKey => Reference;
        public override string Badge => string.Empty;
        public string? PortraitPath { get; init; }
        public override bool CanRequestThumbnail => PortraitPath is not null;
        public override string NoArtworkGlyph => "\uE77B";
        private bool ShowEditorId { get; set; }
        public void SetEditorCaption(bool show)
        {
            ShowEditorId = show;
            OnPropertyChanged(nameof(Caption));
        }
    }

    private readonly ActorRow[] _rows;
    private readonly HashSet<string> _checked = [];
    private readonly BrowserFilterController<ActorRow> _filter = new(
        static row => [row.DisplayName, row.ListCaption, "0x" + row.Reference, row.Record.Race ?? string.Empty]);
    private readonly Task _initialization;
    private readonly ThumbnailLoader<string>? _loader;
    private readonly string? _samples = Environment.GetEnvironmentVariable("MULTITOOL_DESIGN_PUBLIC");
    private readonly TextBlock _title = Heading("ExploreSectionHeadingStyle");
    private readonly TextBlock _name = Heading("ExploreSectionHeadingStyle");
    private readonly TextBlock _source = new() { TextWrapping = TextWrapping.Wrap, Opacity = .8 };
    private readonly TextBlock _count = new() { FontSize = 12 };
    private readonly TextBlock _description = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly Image _appearance = new() { Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
    private readonly StackPanel _fields = new();
    private readonly SelectorBar _kinds = Selector("NPCs", "Creatures");
    private readonly SelectorBar _sections = Selector("Display", "Statistics", "Inventory");
    private readonly Button _select = new() { Content = "Select visible" };
    private readonly Button _clear = new() { Content = "Clear checks" };

    public ActorBrowserPreview(LocalizationController localization)
    {
        using var stream = typeof(ActorBrowserPreview).Assembly.GetManifestResourceStream("ActorSampleRecords")
            ?? throw new InvalidDataException("Actor review records are missing.");
        var samples = JsonSerializer.Deserialize<Sample[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        _rows = samples.Select(sample => new ActorRow(sample)
        {
            Reference = sample.Id, DisplayName = sample.Name,
            PortraitPath = SampleFile($"demo/portraits/{sample.Id}.png"),
        }).ToArray();
        foreach (var row in _rows)
            row.BindExportCheck(() => _checked.Contains(row.Reference), value => SetChecked(row, value));

        var images = _rows.Where(row => row.CanRequestThumbnail).ToDictionary(row => row.Reference, row => row.PortraitPath!);
        if (images.Count != 0)
        {
            _loader = new ThumbnailLoader<string>(View.DispatcherQueue, 192, 1);
            _loader.BeginSession((id, cell, token) =>
            {
                using var file = File.OpenRead(images[id]);
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(file, 4096 * 4096, 4096, token), cell, token);
            });
            View.Gallery.RequestsThumbnailsInList = true;
            View.Gallery.ThumbnailRequested += OnThumbnail;
        }

        View.Workspace.BrowserHeader = _kinds;
        var ids = new CheckBox { Content = "Show editor IDs" };
        ids.Click += (_, _) => Array.ForEach(_rows, row => row.SetEditorCaption(ids.IsChecked == true));
        _named.Click += (_, _) => Filter();
        View.Toolbar.Filters = new StackPanel { Children = { _named, ids } };
        ConfigureOutput();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        buttons.Children.Add(_select);
        buttons.Children.Add(_clear);
        var batch = new StackPanel { Spacing = 4 };
        batch.Children.Add(buttons);
        batch.Children.Add(_count);
        View.BrowserFooter = batch;
        _select.Click += (_, _) => SetBatch(true);
        _clear.Click += (_, _) => SetBatch(false);
        _kinds.SelectionChanged += (_, _) => Filter();
        View.Toolbar.SearchChanged += OnSearch;

        var preview = new StackPanel { Spacing = 12 };
        View.Workspace.PreviewHeader = _title;
        var stage = new Border { Child = _appearance, Style = (Style)Application.Current.Resources["ExploreStageStyle"] };
        stage.SizeChanged += (_, e) => { if (e.NewSize.Width > 0) stage.Height = e.NewSize.Width; };
        preview.Children.Add(stage);
        preview.Children.Add(_description);
        View.Workspace.PreviewContent = new ScrollViewer { Content = preview, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        View.Workspace.InspectorHeader = _name;
        _source.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        var inspector = new StackPanel { Spacing = 12, Margin = new Thickness(0, 6, 0, 0) };
        inspector.Children.Add(_source);
        AutomationProperties.SetAutomationId(_sections.Items[2], "Actors.Inventory");
        inspector.Children.Add(_sections);
        inspector.Children.Add(_fields);
        inspector.Children.Add(_files);
        var openRecord = new Button { Content = "Open actor record" };
        AutomationProperties.SetAutomationId(openRecord, "Actors.OpenRecord");
        openRecord.Click += (_, _) =>
        {
            if (SelectedActor is { Record.Kind: "NPC" } row) { OpenRecord?.Invoke(row.Reference); }
        };
        View.Gallery.ItemsView.SelectionChanged += (_, _) =>
            openRecord.Visibility = SelectedActor?.Record.Kind == "NPC" ? Visibility.Visible : Visibility.Collapsed;
        inspector.Children.Add(openRecord);
        inspector.Children.Add(_output);
        _sections.SelectionChanged += (_, _) => UpdateFields();
        View.Workspace.InspectorContent = new ScrollViewer { Content = inspector, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        View.Gallery.ItemsView.SelectionChanged += OnSelection;
        View.Gallery.ItemsView.ItemsSource = _filter.VisibleItems;
        _filter.ReplaceItems(_rows);
        Filter();
        View.Gallery.ItemsView.SelectedItem = _rows.Single(row => row.Reference == FeaturedId);
        _initialization = View.InitializeAsync(localization);
    }

    public ActorBrowserView View { get; } = new(useLabeledViews: false);

    internal Action<string>? OpenRecord { get; set; }

    internal void OpenActor(string form)
    {
        if (_rows.FirstOrDefault(r => r.Reference == form && r.Record.Kind == "NPC") is not { } row)
        {
            return;
        }
        _kinds.SelectedItem = _kinds.Items[0];
        if (!_filter.VisibleItems.Contains(row)) { View.Toolbar.Query = ""; }
        Filter();
        if (SelectedActor != row) { _sections.SelectedItem = _sections.Items[0]; }
        View.Gallery.ItemsView.SelectedItem = row;
        View.DispatcherQueue.TryEnqueue(() =>
        {
            if (!_retired && View.Gallery.ItemsView.SelectedItem == row) { View.Gallery.ItemsView.ScrollIntoView(row); }
        });
    }

    private string? SampleFile(string relative)
    {
        if (string.IsNullOrWhiteSpace(_samples)) return null;
        var path = Path.Combine(_samples, relative);
        return File.Exists(path) ? path : null;
    }

    private static TextBlock Heading(string styleKey, string text = "") => new()
    {
        Text = text, Style = (Style)Application.Current.Resources[styleKey],
    };

    private static SelectorBar Selector(params string[] labels)
    {
        var bar = new SelectorBar { Padding = new Thickness(0) };
        foreach (var label in labels) bar.Items.Add(new SelectorBarItem { Text = label, Style = (Style)Application.Current.Resources["ExploreChoiceStyle"] });
        bar.SelectedItem = bar.Items[0];
        return bar;
    }

    private void OnThumbnail(object? sender, ThumbnailTile tile)
    {
        if (tile is ActorRow { CanRequestThumbnail: true } row) _loader?.Request(row);
    }

    private void OnSearch(object? sender, EventArgs args) => Filter();

    private void Filter()
    {
        var kind = _kinds.SelectedItem == _kinds.Items[0] ? "NPC" : "Creature";
        _filter.SetFilter(View.Toolbar.Query, row => row.Record.Kind == kind &&
            (_named.IsChecked != true || !string.IsNullOrEmpty(row.Record.Name)));
        if (View.Gallery.ItemsView.SelectedItem is null)
            View.Gallery.ItemsView.SelectedItem = _filter.VisibleItems.FirstOrDefault();
        UpdateCount();
    }

    private void SetChecked(ActorRow row, bool value)
    {
        if (value) _checked.Add(row.Reference); else _checked.Remove(row.Reference);
        row.RefreshExportCheck();
        UpdateCount();
    }

    private void SetBatch(bool value)
    {
        if (value) _checked.UnionWith(_filter.VisibleItems.Select(row => row.Reference));
        else _checked.Clear();
        foreach (var row in _rows) row.RefreshExportCheck();
        UpdateCount();
    }

    private void UpdateCount()
    {
        var marked = _filter.VisibleItems.Count(row => _checked.Contains(row.Reference));
        var hidden = _checked.Count - marked;
        _count.Text = $"{_filter.VisibleItems.Count} visible · {marked} checked" + (hidden == 0 ? "" : $" · {hidden} hidden");
        UpdatePlan();
        _select.IsEnabled = _filter.VisibleItems.Any(row => !_checked.Contains(row.Reference));
        _clear.IsEnabled = _checked.Count != 0;
    }

    private void OnSelection(object sender, SelectionChangedEventArgs args)
    {
        var row = View.Gallery.ItemsView.SelectedItem as ActorRow;
        if (_inventoryActor != row?.Reference)
        {
            _inventoryActor = row?.Reference;
            _appliedSeed = null;
        }
        _name.Text = row?.DisplayName ?? string.Empty;
        _title.Text = _name.Text;
        _source.Text = row is null ? "" : $"FalloutNV.esm · {row.Record.Kind} · {row.Reference}";
        var assembled = row is null ? null : SampleFile($"demo/portraits/{row.Reference}-front.png");
        UpdateFiles(row, assembled);
        var path = assembled ?? row?.PortraitPath;
        _appearance.Source = null;
        _description.Text = "";
        if (path is not null)
        {
            using var stream = File.OpenRead(path);
            var bitmap = new BitmapImage();
            bitmap.SetSource(stream.AsRandomAccessStream());
            _appearance.Source = bitmap;
            _description.Text = assembled is null ? "Saved actor portrait" : "Saved render of the assembled NPC";
        }
        else if (row is not null) _description.Text = "No review image available.";
        UpdateFields();
    }

    private void UpdateFields()
    {
        UpdatePlan();
        _fields.Children.Clear();
        if (View.Gallery.ItemsView.SelectedItem is not ActorRow row) return;
        _fields.Spacing = 0;
        if (_sections.SelectedItem == _sections.Items[2])
        {
            ShowInventory(row);
            return;
        }
        var record = row.Record;
        IEnumerable<string[]> fields = _sections.SelectedItem?.Text switch
        {
            "Statistics" => record.Statistics ?? [],
            _ => new List<string[]> { new[] { "Editor ID", record.Editor }, new[] { "Type", record.Kind },
                new[] { "Race", record.Race ?? "—" } }.Concat(record.Display ?? []),
        };
        foreach (var pair in fields)
            _fields.Children.Add(ExplorePropertyRow.Text(pair[0], pair[1]));
        if (_fields.Children.Count == 0)
            _fields.Children.Add(new TextBlock { Text = "No entries in this sample.", TextWrapping = TextWrapping.Wrap });
    }

    public async ValueTask DisposeAsync()
    {
        _retired = true;
        View.Toolbar.SearchChanged -= OnSearch;
        View.Gallery.ItemsView.SelectionChanged -= OnSelection;
        View.Gallery.ThumbnailRequested -= OnThumbnail;
        try
        {
            if (_loader is not null) await _loader.DisposeAsync();
            await _initialization;
        }
        finally
        {
            _filter.Dispose();
            await View.DisposeAsync();
        }
    }
}
