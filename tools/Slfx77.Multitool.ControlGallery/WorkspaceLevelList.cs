// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The list of every Neversoft level source: its levels with their format or as pictures in the shared table, with checks.</summary>
internal sealed class WorkspaceLevelList : IAsyncDisposable
{
    private readonly BrowserSession _session = new();
    private readonly ItemTable _table = new();
    private readonly ThumbnailLoader<string> _loader = new(DispatcherQueue.GetForCurrentThread(), 256, 1);

    private WorkspaceLevelList()
    {
    }

    /// <summary>One level; the files are named in the Source section.</summary>
    internal sealed record Level(string Name, string Stem, string Format, IReadOnlyList<(string Label, string Value)> Files);

    private sealed class Rows(IReadOnlyList<Level> levels) : ITableRows<Level>
    {
        public IReadOnlyList<Level> Roots { get; } = levels;
        public bool CanExpand(Level row) => false;
        public ValueTask<IReadOnlyList<Level>> ChildrenAsync(Level row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<Level>>([]);
        public bool CanCheck(Level row) => true;
        public string? CheckBlockedReason(Level row) => null;
        public TableStatus? Status(Level row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }

    private sealed class Tile : ThumbnailItem<string>
    {
        internal required string Format { get; init; }
        public override string Caption => Format;
        public override string Detail => string.Empty;
        public override string Badge => string.Empty;
        public override bool CanRequestThumbnail => true;
        public override string AutomationKey => Reference;
    }

    /// <summary>The search box, the view choice and the table.</summary>
    internal FrameworkElement View { get; private set; } = null!;

    /// <summary>The commands for the whole list.</summary>
    internal FrameworkElement Commands { get; private set; } = null!;

    /// <summary>The line under the list.</summary>
    internal TextBlock Count { get; } = PanelRow.Note(string.Empty);

    /// <summary>Fills the list and opens its first level.</summary>
    /// <param name="site">The concept's folder; the pictures stand beside it.</param>
    /// <param name="localization">The texts.</param>
    /// <param name="pictures">The name the levels' pictures begin with, such as "gba2".</param>
    /// <param name="levels">The levels.</param>
    /// <param name="open">Called with the level that is opened.</param>
    /// <param name="isChecked">Whether every level starts checked.</param>
    /// <param name="showsPictures">Whether the list starts with pictures.</param>
    internal static async Task<WorkspaceLevelList> CreateAsync(string site, LocalizationController localization, string pictures, IReadOnlyList<Level> levels, Action<Level> open, bool isChecked = false, bool showsPictures = false)
    {
        var owner = new WorkspaceLevelList();
        await owner._session.ReplaceAsync(new FolderAssetSource(Path.Combine(site, "nmt-levels")));
        var files = levels.Select((level, at) => (level.Stem, Path: Path.GetFullPath(Path.Combine(site, "..", "native-pictures", $"level-{pictures}-{at}.png"))))
            .Where(static level => File.Exists(level.Path)).ToDictionary(static level => level.Stem, static level => level.Path, StringComparer.Ordinal);
        owner._loader.BeginSession((stem, size, token) => ImageThumbnailFitter.Fit(WorkspaceActors.Decode(files[stem]), size, token));
        owner.Build(localization, levels, files.Keys, open, isChecked, showsPictures);
        return owner;
    }

    public async ValueTask DisposeAsync()
    {
        _table.Dispose();
        await _loader.DisposeAsync();
        await _session.DisposeAsync();
    }

    private void Build(LocalizationController localization, IReadOnlyList<Level> levels, IReadOnlyCollection<string> pictured, Action<Level> open, bool isChecked, bool showsPictures)
    {
        var tiles = levels.ToDictionary(static level => level.Stem, static level => new Tile { DisplayName = level.Name, Reference = level.Stem, Format = level.Format }, StringComparer.Ordinal);
        _table.Gallery.UseExploreTiles(inset: WorkspaceMetrics.Inset);
        _table.Gallery.RevealUncheckedCheckForSelection = false;
        _table.Gallery.ThumbnailRequested += (_, tile) => { if (tile is Tile level && pictured.Contains(level.Reference)) _loader.Request(level); };
        var binding = _table.Bind<Level>(
        [
            new("check", "Workspace.Check", TableColumnKind.Check, _ => null),
            new("level", "Workspace.Level", TableColumnKind.Text, level => level.Name) { Star = true, MinWidth = 80, Wrap = true },
            new("format", "Workspace.Format", TableColumnKind.Text, level => level.Format) { Width = 62 }
        ], new Rows(levels), new TableOptions { Checks = TableCheckMode.Rows, Selection = TableSelection.One, Views = TableViews.ListAndThumbnails }, localization, tileOf: level => tiles[level.Stem]);
        var snapshot = _session.Current!;
        var checks = binding.AttachChecks(snapshot, level => new AssetReference(snapshot.Source.Id, level.Stem));
        Button selectVisible = new() { Content = "Select visible" }, clear = new() { Content = "Clear checks" };
        selectVisible.Click += (_, _) => checks.SelectAll();
        clear.Click += (_, _) => checks.SelectNone();
        checks.Changed += (_, _) => CountChecks();
        CountChecks();
        if (isChecked) checks.SelectAll();
        binding.SelectionChanged += (_, level) => { if (level is not null) open(level); };
        binding.SelectedItem = levels[0];
        open(levels[0]);

        var search = new TextBox { PlaceholderText = "Search levels" };
        search.TextChanged += (_, _) => binding.Projection.SetSearch(search.Text);
        var layout = WorkspaceLevels.Tabs("ExploreChoiceStyle", "Details", "Thumbnails");
        layout.SelectionChanged += (_, _) => ShowView();
        if (showsPictures) layout.SelectedItem = layout.Items[1];
        ShowView();
        var top = new StackPanel { Spacing = 8, Padding = new Thickness(12, 8, 12, 8), Children = { search, layout } };
        Grid.SetRow(_table, 1);
        View = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { top, _table } };
        Commands = WorkspaceTool.Row(selectVisible, clear);

        // Pictures stand 12 px under the buttons, a table's header 8.
        void ShowView()
        {
            bool list = layout.SelectedItem == layout.Items[0];
            _table.Gallery.ViewMode = list ? BrowserViewMode.List : BrowserViewMode.Thumbnails;
            _table.Margin = new Thickness(0, list ? 0 : 4, 0, 0);
        }

        void CountChecks()
        {
            Count.Text = $"{levels.Count} visible · {checks.SelectedCount} checked";
            clear.IsEnabled = checks.SelectedCount > 0;
        }
    }
}
