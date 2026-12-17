// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Actors page of an application: its actors with their portraits, the open one on the stage and the panel's pages.</summary>
internal sealed class WorkspaceActors : IAsyncDisposable
{
    private const int LargestSheet = 16384;
    private readonly WorkspaceActorSource _source;
    private readonly HashSet<string> _checked;
    private readonly ThumbnailLoader<string> _loader;
    private readonly BrowserFilterController<WorkspaceActor> _filter = new(static row => [row.DisplayName, .. row.Words]);
    private readonly Grid _stage = new();
    private readonly ComboBox? _groups;
    private readonly LocalizationController _localization;
    private ActorWorkspace? _view;

    private WorkspaceActors(WorkspaceActorSource source, LocalizationController localization, double scale)
    {
        (_source, _localization) = (source, localization);
        _checked = [.. source.Checked];
        _loader = new ThumbnailLoader<string>(DispatcherQueue.GetForCurrentThread(), (int)Math.Round(128 * scale), scale);
        if (source.Groups.Count > 0) _groups = WorkspaceTool.Choice([.. source.Groups.Select(group => group.Name)]).Named("Group");
    }

    /// <summary>Reads the concept's actors and opens the one the address names, or the first.</summary>
    internal static async Task<(WorkspaceActors Owner, ActorWorkspace View)> CreateAsync(string site, LocalizationController localization, double scale, string route)
    {
        string[] address = route.Split('?')[0].Split('/');
        WorkspaceActorSource source = address.ElementAtOrDefault(1) switch
        {
            "t2" => new WorkspaceNeversoftActors(site),
            "jimmy" => new WorkspaceAweActors(site),
            _ => new WorkspaceBethesdaActors(site)
        };
        await source.LoadAsync();
        var owner = new WorkspaceActors(source, localization, scale);
        var view = owner.Build(localization);
        var sheet = await Task.Run(() => Decode(source.Sheet));
        var art = source.Rows.Where(row => row.Art is not null).ToDictionary(row => row.Reference, row => row.Art!.Value);
        owner._loader.BeginSession((id, size, token) => ImageThumbnailFitter.Fit(WorkspaceActorSource.Cut(sheet, art[id]), size, token));
        view.Gallery.ThumbnailRequested += (_, tile) => { if (tile is WorkspaceActor { CanRequestThumbnail: true } row) owner._loader.Request(row); };
        await view.InitializeAsync();
        view.Toolbar.SetSearchCaption(_ => source.SearchHint);
        view.Gallery.ItemsView.ItemsSource = owner._filter.VisibleItems;
        owner._filter.ReplaceItems(source.Rows);
        owner.Filter();
        view.Gallery.ItemsView.SelectedItem = source.Rows.FirstOrDefault(row => address.Contains(row.Reference)) ?? source.Rows[0];
        if (source.StartsWithCards || route.Contains("view=thumbnails", StringComparison.Ordinal)) view.Gallery.ViewMode = BrowserViewMode.Thumbnails;
        if (route.Contains("view=details", StringComparison.Ordinal)) view.Gallery.ViewMode = BrowserViewMode.List;
        if (route.Split("tab=").ElementAtOrDefault(1) is { Length: > 0 } page) view.ShowPage(page);
        return (owner, view);
    }

    /// <summary>Reads one of the concept's picture sheets.</summary>
    internal static DecodedImage Decode(string path)
    {
        using var input = File.OpenRead(path);
        return ImageThumbnailDecoder.Decode(input, 4096 * 4096, LargestSheet, CancellationToken.None);
    }

    internal static WriteableBitmap Bitmap(DecodedImage image) => BitmapHelper.CreateFromRgba(image.Width, image.Height, image.Pixels.Span);

    public async ValueTask DisposeAsync()
    {
        await _loader.DisposeAsync();
        _filter.Dispose();
        if (_view is not null) await _view.DisposeAsync();
    }

    private ActorWorkspace Build(LocalizationController localization)
    {
        foreach (var row in _source.Rows)
            row.BindExportCheck(() => _checked.Contains(row.Reference), on =>
            {
                if (on) _checked.Add(row.Reference);
                else _checked.Remove(row.Reference);
                Count();
            });
        _view = new ActorWorkspace(localization, new ActorWorkspaceParts
        {
            Kinds = _source.Kinds, Groups = _groups, Filters = _source.Filters, Stage = _stage, Display = _source.Display, Commands = _source.Commands,
            View = [WorkspaceTool.Choice([.. _source.Cameras]).Named("View"), new Button { Content = "Frame" }, WorkspaceActorSource.Toggle("Wireframe", false), WorkspaceActorSource.Toggle("Grid", _source.ShowsGrid)],
            Animation = Animation(), Pages = _source.Pages
        });
        _view.KindChanged += (_, _) => Filter();
        if (_groups is not null) _groups.SelectionChanged += (_, _) => Filter();
        _view.Toolbar.SearchChanged += (_, _) => Filter();
        _view.SelectAllRequested += (_, _) => SetChecks(true);
        _view.DeselectAllRequested += (_, _) => SetChecks(false);
        _view.Gallery.ItemsView.SelectionChanged += (_, _) => { if (_view.Gallery.ItemsView.SelectedItem is WorkspaceActor row) Show(row); };
        return _view;
    }

    private void SetChecks(bool on)
    {
        foreach (var row in on ? _filter.VisibleItems.ToList() : _source.Rows)
        {
            if (on) _checked.Add(row.Reference);
            else _checked.Remove(row.Reference);
            row.RefreshExportCheck();
        }
        Count();
    }

    private void Filter()
    {
        string? kind = _source.Kinds.Count > 0 ? _view!.SelectedKind : _groups is { SelectedIndex: > 0 } ? _source.Groups[_groups.SelectedIndex].Id : null;
        _filter.SetFilter(_view!.Toolbar.Query, row => kind is null || row.Kind == kind);
        _view.Gallery.ShowNoMatches(_localization, _filter.VisibleItems.Count == 0);
        Count();
    }

    private void Count()
    {
        int shown = _filter.VisibleItems.Count, marked = _filter.VisibleItems.Count(row => _checked.Contains(row.Reference)), hidden = _checked.Count - marked;
        _view!.Status = $"{shown} shown · {marked} checked" + (hidden > 0 ? $" · {hidden} hidden" : string.Empty);
        _view.SetSelection(marked < shown, _checked.Count > 0);
        _source.CheckedChanged(_checked.Count);
    }

    private void Show(WorkspaceActor row)
    {
        _view!.ShowName(row.DisplayName, row.Origin);
        _view.StageStatus = _source.StageStatus(row);
        _stage.Children.Clear();
        if (row == _source.Rows[0] && WorkspaceTool.Still(_source.Site, _source.Still) is { } still) _stage.Children.Add(still);
        else _stage.Children.Add(new Image { Source = row.Thumbnail, MaxWidth = 192, MaxHeight = 192, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        _source.Show(row);
    }

    private StackPanel Animation()
    {
        var label = new TextBlock { Text = "Animation", Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
        var clips = WorkspaceTool.Choice("Select animation").Named("Animation");
        var (play, time) = (new Button { Content = "Play", IsEnabled = false }, new Slider { IsEnabled = false, MinWidth = 120 });
        var (browse, state) = (new Button { Content = "Browse…" }, PanelRow.Note("No clip selected"));
        WorkspaceWindows.Opens(browse, () => WorkspaceWindows.AnimationsAsync(_source.Site, _localization, clip =>
        {
            (clips.ItemsSource, clips.SelectedIndex) = ((string[])["Select animation", clip], 1);
            (state.Text, play.IsEnabled, time.IsEnabled) = (clip, true, true);
        }));
        var loop = WorkspaceTool.Check("Loop", _source.Loops);
        return new StackPanel
        {
            Spacing = 8, Children =
            {
                _source.BrowsesClips ? Line(clips, label, clips, browse) : Line(clips, label, clips),
                _source.BrowsesClips ? Line(time, Arrow("\uE76B"), play, Arrow("\uE76C"), time, loop) : Line(time, play, time, loop),
                state
            }
        };

        static Button Arrow(string glyph) => new()
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 }, Style = (Style)Application.Current.Resources["WorkspaceIconButtonStyle"], IsEnabled = false
        };
    }

    private static Grid Line(FrameworkElement grows, params FrameworkElement[] items)
    {
        var line = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        foreach (var item in items)
        {
            Grid.SetColumn(item, line.ColumnDefinitions.Count);
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = item == grows ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            line.Children.Add(item);
        }
        return line;
    }
}
