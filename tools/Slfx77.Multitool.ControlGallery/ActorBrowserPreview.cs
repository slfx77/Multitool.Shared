using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises actor identity, filtering and batch checks across both retained browser layouts.</summary>
internal sealed class ActorBrowserPreview : IAsyncDisposable
{
    private sealed class ActorRow(string editorId, string race) : ThumbnailItem<string>
    {
        public override string Caption => race;
        public override string ListCaption => editorId + " · " + Reference;
        public override string AutomationKey => Reference;
        public override string Badge => string.Empty;
        public string? PortraitPath { get; set; }
        public override bool CanRequestThumbnail => PortraitPath is not null;
        public override string NoArtworkGlyph => "\uE77B";
    }

    private readonly ActorRow[] _rows =
    [
        new("CraigBoone", "Caucasian") { Reference = "00092BD2", DisplayName = "Boone" },
        new("AliceHostetler", "Caucasian") { Reference = "000F6371", DisplayName = "Alice Hostetler" },
    ];
    private readonly HashSet<string> _checked = [];
    private readonly BrowserFilterController<ActorRow> _filter = new(
        static row => new[] { row.DisplayName, row.ListCaption, row.Caption });
    private readonly TextBlock _name = new() { Margin = new Thickness(16), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _record = new() { Margin = new Thickness(12), IsTextSelectionEnabled = true };
    private readonly Task _initialization;
    private readonly Image _portrait = new() { MaxHeight = 320, MaxWidth = 320 };
    private readonly ThumbnailLoader<string>? _loader;

    public ActorBrowserPreview(LocalizationController localization)
    {
        foreach (var row in _rows)
        {
            row.BindExportCheck(() => _checked.Contains(row.Reference), value => SetChecked(row, value));
        }
        // The private review package supplies game portraits when the reviewer opts in.
        var samples = Environment.GetEnvironmentVariable("MULTITOOL_DESIGN_PUBLIC");
        if (!string.IsNullOrWhiteSpace(samples))
        {
            foreach (var row in _rows)
            {
                var relative = row.Reference == "00092BD2"
                    ? "boards/revised/img/boone-portrait.png" : $"demo/portraits/{row.Reference}.png";
                var file = Path.Combine(samples, relative);
                row.PortraitPath = File.Exists(file) ? file : null;
            }
            var files = _rows.Where(row => row.PortraitPath is not null)
                .ToDictionary(row => row.Reference, row => row.PortraitPath!, StringComparer.Ordinal);
            _loader = new ThumbnailLoader<string>(View.DispatcherQueue, 192, 1);
            _loader.BeginSession((reference, cell, token) =>
            {
                using var stream = File.OpenRead(files[reference]);
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(stream, 4096 * 4096, 4096, token), cell, token);
            });
            View.Gallery.RequestsThumbnailsInList = true;
            View.Gallery.ThumbnailRequested += OnThumbnail;
        }
        var preview = new StackPanel();
        preview.Children.Add(_name);
        preview.Children.Add(_portrait);
        View.Workspace.PreviewContent = preview;
        View.Workspace.InspectorContent = _record;
        View.Toolbar.SearchChanged += OnSearch;
        View.Toolbar.SelectionCommandsVisible = true;
        View.Toolbar.SelectAllRequested += OnSelectAll;
        View.Toolbar.SelectNoneRequested += OnClear;
        View.Gallery.ItemsView.SelectionChanged += OnSelection;
        View.Gallery.ItemsView.ItemsSource = _filter.VisibleItems;
        _filter.ReplaceItems(_rows);
        _initialization = View.InitializeAsync(localization);
        View.Gallery.ItemsView.SelectedItem = _rows[0];
    }

    public ActorBrowserView View { get; } = new() { Visibility = Visibility.Collapsed };

    private void SetChecked(ActorRow row, bool value)
    {
        if (value)
        {
            _checked.Add(row.Reference);
        }
        else
        {
            _checked.Remove(row.Reference);
        }
        row.RefreshExportCheck();
    }

    private void OnSelectAll(object sender, RoutedEventArgs args)
    {
        foreach (var row in _filter.VisibleItems)
        {
            SetChecked(row, true);
        }
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        foreach (var row in _rows)
        {
            SetChecked(row, false);
        }
    }

    private void OnThumbnail(object? sender, ThumbnailTile tile)
    {
        if (tile is ActorRow { CanRequestThumbnail: true } actor)
        {
            _loader?.Request(actor);
        }
    }

    private void OnSearch(object? sender, EventArgs args) => _filter.SetFilter(View.Toolbar.Query);

    private void OnSelection(object sender, SelectionChangedEventArgs args)
    {
        var row = View.Gallery.ItemsView.SelectedItem as ActorRow;
        _name.Text = row?.DisplayName ?? string.Empty;
        _record.Text = row?.ListCaption ?? string.Empty;
        _portrait.DataContext = row;
        _portrait.SetBinding(Image.SourceProperty, new Binding { Path = new PropertyPath(nameof(ActorRow.Thumbnail)) });
    }

    public async ValueTask DisposeAsync()
    {
        View.Toolbar.SearchChanged -= OnSearch;
        View.Toolbar.SelectAllRequested -= OnSelectAll;
        View.Toolbar.SelectNoneRequested -= OnClear;
        View.Gallery.ItemsView.SelectionChanged -= OnSelection;
        View.Gallery.ThumbnailRequested -= OnThumbnail;
        try
        {
            if (_loader is not null)
            {
                await _loader.DisposeAsync();
            }
            await _initialization;
        }
        finally
        {
            _filter.Dispose();
            await View.DisposeAsync();
        }
    }
}
