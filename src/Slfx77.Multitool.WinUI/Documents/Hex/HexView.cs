// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using Windows.System;
using Windows.UI.Core;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     Shows the bytes of any byte source: BMT Raw View's colored hex and ASCII columns, legend, minimap and search,
///     with AWE Contents' mode, encoding, page history, offset box and statuses.
/// </summary>
/// <remarks>
///     <para>
///         All public calls belong to the window's UI thread. <see cref="SetSourceAsync" /> takes ownership of the
///         source at once and disposes the one before it after its reads and scans drained; nothing else the view is
///         given (the localization owner, region sets, setups) is disposed. Hidden, the view cancels its reads and
///         searches and keeps its source, position, mode and matches; shown again, it reads the retained page again and
///         starts the setup's regions factory the first time.
///     </para>
///     <para>
///         The view is a shell over collaborators: <see cref="HexNavigator" /> holds the position, each source lives in
///         a <see cref="HexSourceSession" />, <see cref="HexPageRenderer" /> draws pages,
///         <see cref="HexSearchRunner" /> searches, keys go through <see cref="HexKeyboardRouter" />, and the parts
///         draw themselves. It replaces BMT HexViewerControl and Shared AssetContentView.
///     </para>
///     <para>
///         In a pane narrower than the offset, hex and ASCII columns, the columns scroll sideways under a slider of
///         their own inside <see cref="HexRowsPresenter" /> (BMT review update 141); the search bar and the position
///         line sit below the rows in the bytes grid, outside the scrolled area, and the search row keeps Search and
///         the count in view (<see cref="HexSearchRow" />). Rows stay virtualized: the rows that fit above the slider
///         are read, and the scroll bar and the minimap follow them. A search match, or an offset a host goes to,
///         moves the columns sideways to its bytes (<see cref="HexRowsPresenter.ShowBytes" />). The whole view fits a
///         pane of 288 DIP, BMT's narrowest preview column: the bytes column's floor, the minimap's width and the
///         offset box's width come from <see cref="HexNarrowFit" />, and the position line wraps instead of being cut.
///         A minimap width the user drags is kept.
///     </para>
/// </remarks>
public sealed class HexView : UserControl, IAsyncDisposable
{
    /// <summary>The window-wide keys of <see cref="HexKeyboardRouter.WindowKeys" />, removed on disposal.</summary>
    private readonly KeyboardAccelerator[] _accelerators = CreateAccelerators();

    private readonly PresentationActivity _activity;
    private readonly HexLegendBar _legend = new();
    private readonly HexMinimap _minimap = new();

    /// <summary>The minimap's column: HexNarrowFit's width for the view's width until the user drags the splitter.</summary>
    private readonly ColumnDefinition _minimapColumn = new()
    {
        Width = new GridLength(HexNarrowFit.MinimapDefault), MinWidth = HexNarrowFit.MinimapMinimum
    };

    private readonly HexNavigator _navigator = new();
    private readonly HexPositionLine _position = new();
    private readonly HexPageRenderer _renderer;
    private readonly HexSourceRetirement _retired;
    private readonly HexRowsPresenter _rows = new();
    private readonly HexScrollBar _scroll = new();
    private readonly HexSearchPanel _search;
    private readonly HexSearchRunner _searchRunner;
    private readonly GridSplitter _splitter = new();
    private readonly HexTextPresenter _text = new();
    private readonly HexViewTheme _theme;
    private readonly HexToolbar _toolbar;
    private bool _active = true;
    private long _binding;
    private Task? _disposal;
    private bool _disposed;
    private AssetContentEncoding _encoding = AssetContentEncoding.Utf8;
    private LocalizationController? _localization;

    /// <summary>Whether the user dragged the minimap's splitter; from then on the column keeps their width.</summary>
    private bool _minimapDragged;

    /// <summary>The minimap column's width the view set last (HexNarrowFit.MinimapWidthFor).</summary>
    private double _minimapWidthSet = HexNarrowFit.MinimapDefault;

    private bool _needsRender;
    private HexSourceSession? _session;
    private bool _sessionReady;
    private Task _transition = Task.CompletedTask;

    /// <summary>Builds the view and its parts; call <see cref="Initialize" /> before giving it a source.</summary>
    public HexView() : this(alignBrowserCommands: false)
    {
    }

    /// <summary>Creates a hex view with the same commands in two aligned columns when hosted in Assets.</summary>
    /// <param name="alignBrowserCommands">Use the asset browser's paired paging, offset and search rows.</param>
    public HexView(bool alignBrowserCommands)
    {
        var resources = Application.Current.Resources;
        _toolbar = new HexToolbar(alignBrowserCommands);
        _search = new HexSearchPanel(alignBrowserCommands);
        _theme = new HexViewTheme(this);
        _retired = new HexSourceRetirement(ReportFailure);
        _renderer = new HexPageRenderer(_navigator, _rows, _text, _position, _theme, OnRenderStateChanged,
            ReportFailure);
        _searchRunner = new HexSearchRunner(_search, _position, ShowMatch, OnSearchFinished, ReportFailure);
        _splitter.Style = (Style)resources["MultitoolColumnSplitterStyle"];
        var bytes = new Grid();
        bytes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bytes.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bytes.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        bytes.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bytes.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Place(bytes, _rows, 0, 0);
        Place(bytes, _text, 0, 0);
        Place(bytes, _scroll, 0, 1);
        if (!alignBrowserCommands)
        {
            Place(bytes, _search, 1, 0, 2);
        }
        Place(bytes, _position, 2, 0, 2);
        _text.Visibility = Visibility.Collapsed;
        _search.Visibility = Visibility.Collapsed;
        var main = new Grid { RowSpacing = 4 };
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Place(main, _legend, 0, 0);
        var surface = new Border { Style = (Style)resources[HexViewThemeRules.SurfaceBorderStyleKey], Child = bytes };
        Place(main, surface, 1, 0);
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1, GridUnitType.Star), MinWidth = HexNarrowFit.MainMinimum
        });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(HexNarrowFit.SplitterWidth) });
        body.ColumnDefinitions.Add(_minimapColumn);
        Place(body, main, 0, 0);
        Place(body, _splitter, 0, 1);
        Place(body, _minimap, 0, 2);
        var root = new Grid { RowSpacing = 8 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        if (alignBrowserCommands)
        {
            var commands = new StackPanel
            {
                Spacing = HexCommandColumns.Gap, MinWidth = 0, MaxWidth = HexCommandColumns.MaximumWidth,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            commands.Children.Add(_toolbar);
            commands.Children.Add(_search);
            Place(root, commands, 0, 0);
        }
        else
        {
            Place(root, _toolbar, 0, 0);
        }
        Place(root, body, 1, 0);
        Content = root;
        IsTabStop = true;
        _activity = new PresentationActivity(this, UpdatePresentationActivity, UpdatePresentationActivity);
        _toolbar.ModeChanged += (_, mode) => ApplyMode(mode);
        _toolbar.EncodingChanged += (_, encoding) => ApplyEncoding(encoding);
        _toolbar.PreviousRequested += (_, _) => Moved(IsAvailable && _navigator.PreviousPage());
        _toolbar.NextRequested += (_, _) => Moved(IsAvailable && _navigator.NextPage());
        _toolbar.GoRequested += (_, _) => GoToTypedOffset();
        _toolbar.CancelRequested += (_, _) => CancelWork(false);
        _legend.SearchToggleRequested += (_, _) => ToggleSearch();
        _search.SearchRequested += (_, _) => StartSearch(false);
        _search.FindNextRequested += (_, _) => StartSearch(false);
        _search.FindPreviousRequested += (_, _) => StartSearch(true);
        _search.CancelRequested += (_, _) => _searchRunner.Cancel();
        _scroll.ScrollRequested += (_, row) => Moved(IsAvailable && _navigator.ScrollTo(row));
        _minimap.RowRequested += (_, row) => ShowRow(row);
        _rows.VisibleRowsChanged += (_, _) => Moved(_navigator.SetVisibleRows(_rows.VisibleRows));
        _rows.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnRowsWheel), true);
        _theme.Changed += (_, _) => OnThemeChanged();
        SizeChanged += (_, e) => FitMinimapColumn(e.NewSize.Width);
        PreviewKeyDown += OnPreviewKeyDown;
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        foreach (var accelerator in _accelerators)
        {
            accelerator.Invoked += OnAcceleratorInvoked;
            KeyboardAccelerators.Add(accelerator);
        }

        RefreshCommands();
    }

    /// <summary>Reports read, search, region and disposal failures to the host's diagnostics.</summary>
    public event EventHandler<Exception>? Failed;

    /// <summary>Raised after the shown offset, the visible rows, the Text page or the mode changed.</summary>
    public event EventHandler? PositionChanged;

    /// <summary>The source the view shows, or null.</summary>
    public IByteSource? Source => _session?.Source;

    /// <summary>Hex or Text mode; kept for the next source unless its setup names one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
    public HexViewMode Mode
    {
        get => _navigator.Mode;
        set => ApplyMode(value);
    }

    /// <summary>
    ///     The encoding of Text mode and text search; kept for the next source unless its setup names one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined encoding.</exception>
    public AssetContentEncoding Encoding
    {
        get => _encoding;
        set => ApplyEncoding(value);
    }

    /// <summary>The source offset of the shown page: the top row's first byte, or the Text page's start.</summary>
    public long Offset => _navigator.Offset;

    /// <summary>The first highlighted source offset (the search match or the host's highlight), or null.</summary>
    public long? HighlightOffset { get; private set; }

    /// <summary>The highlighted byte count; zero for none.</summary>
    public int HighlightLength { get; private set; }

    /// <summary>Whether the search bar is open.</summary>
    public bool IsSearchOpen { get; private set; }

    /// <summary>Whether the view is shown and its host's workflow is active.</summary>
    private bool IsPresentationActive => _active && _activity.IsActive;

    /// <summary>Whether commands may act: a source is ready and the view is shown.</summary>
    private bool IsAvailable => !_disposed && IsPresentationActive && _sessionReady && _session is not null;

    /// <summary>Cancels and drains all work, then disposes the current and every retired source exactly once.</summary>
    /// <returns>
    ///     A task that completes when every source is disposed; a failed disposal is retried by a later call.
    /// </returns>
    public ValueTask DisposeAsync()
    {
        if (_disposal is { IsCompleted: false } ||
            (_disposal is { IsCompletedSuccessfully: true } && _retired.Count == 0))
        {
            return new ValueTask(_disposal);
        }

        _disposed = true;
        ++_binding;
        CancelWork(true);
        RetireCurrent();
        _activity.Dispose();
        _theme.Dispose();
        PreviewKeyDown -= OnPreviewKeyDown;
        foreach (var accelerator in _accelerators)
        {
            accelerator.Invoked -= OnAcceleratorInvoked;
            _ = KeyboardAccelerators.Remove(accelerator);
        }

        _disposal = RetireAsync(_transition, _searchRunner.Work);
        return new ValueTask(_disposal);
    }

    /// <summary>Uses the window's localization owner and names the view's parts under an automation prefix.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix; AWE keeps "Archive.Contents".</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="ObjectDisposedException">The view was disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Another window's localization owner initialized the view.
    /// </exception>
    public void Initialize(LocalizationController localization, string automationPrefix = "HexView")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_localization is not null)
        {
            if (!ReferenceEquals(_localization, localization))
            {
                throw new InvalidOperationException("The hex view belongs to another window.");
            }

            return;
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(this, automationPrefix);
        HexViewStrings.Bind(localization, this, AutomationProperties.NameProperty, "AssetContent.Content");
        // Only the id: the column splitter style supplies its localized name (SplitterPresentation.NameKey).
        AutomationProperties.SetAutomationId(_splitter,
            HexViewStrings.AutomationId(automationPrefix, "MinimapSplitter"));
        _toolbar.Initialize(localization, automationPrefix);
        _legend.Initialize(localization, automationPrefix, _theme);
        _rows.Initialize(localization, automationPrefix, _theme);
        _text.Initialize(localization, automationPrefix);
        _scroll.Initialize(localization, automationPrefix);
        _minimap.Initialize(localization, automationPrefix, _theme);
        _search.Initialize(localization, automationPrefix);
        _position.Initialize(localization, automationPrefix);
        _toolbar.Mode = _navigator.Mode;
        _toolbar.Encoding = _encoding;
        RefreshCommands();
    }

    /// <summary>Shows a source, taking ownership of it at once; null clears the view.</summary>
    /// <param name="source">
    ///     The new source, or null. The view disposes it when it is replaced, cleared or disposed.
    /// </param>
    /// <param name="setup">
    ///     Its offset base, first offset, highlight, mode, encoding and regions; null for the defaults.
    /// </param>
    /// <returns>
    ///     A task that completes when the previous source is disposed and, when the view is shown, the first page was
    ///     asked for. The same source again changes nothing.
    /// </returns>
    /// <remarks>
    ///     When the view refuses the source (not initialized, disposed, or the offset base plus the length does not fit
    ///     in a long) the source is still disposed and the task faults with the reason.
    /// </remarks>
    public Task SetSourceAsync(IByteSource? source, HexViewSetup? setup = null)
    {
        if (_disposed || _localization is null)
        {
            return RejectAsync(source, _disposed
                ? new ObjectDisposedException(nameof(HexView))
                : new InvalidOperationException("Initialize the hex view first."));
        }

        if (source is not null && ReferenceEquals(source, _session?.Source))
        {
            return _transition;
        }

        var options = setup ?? HexViewSetup.Default;
        HexSourceSession? incoming = null;
        if (source is not null)
        {
            try
            {
                incoming = new HexSourceSession(source, options);
            }
            catch (ArgumentOutOfRangeException error)
            {
                return RejectAsync(source, error);
            }
        }

        var pending = _navigator.IsLoaded ? null : _navigator.PendingOffset;
        CancelWork(true);
        RetireCurrent();
        _session = incoming;
        var binding = ++_binding;
        _needsRender = incoming is not null;
        if (incoming is not null)
        {
            Begin(incoming, options, pending, binding);
        }

        _transition = ReplaceAsync(_transition, binding);
        return _transition;
    }

    /// <summary>Retires the current source and empties the view; mode and encoding stay.</summary>
    /// <returns>A task that completes when the source is disposed.</returns>
    public Task ClearAsync() => SetSourceAsync(null);

    /// <summary>
    ///     Replaces the regions of the shown source, such as coverage gaps that arrive later. A set for a source the
    ///     view no longer shows is dropped; a set given here supersedes the setup's factory.
    /// </summary>
    /// <param name="source">The source the set was built for.</param>
    /// <param name="regions">The set; the view keeps it and never changes it.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public void SetRegions(IByteSource source, HexRegionSet regions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(regions);
        if (!_disposed && _session is { } session && ReferenceEquals(session.Source, source) &&
            session.SetRegions(regions))
        {
            ShowRegions(session);
        }
    }

    /// <summary>
    ///     Shows a source offset for a host (a record or carved file selected elsewhere) without touching the Previous
    ///     page history, with the columns moved sideways to its bytes in a pane narrower than they are. Before a
    ///     source is set the offset waits for the next one whose setup names no first offset.
    /// </summary>
    /// <param name="offset">A source offset; past the end shows the end.</param>
    /// <param name="highlightLength">
    ///     Bytes to highlight from the offset; zero keeps the current highlight, as BMT did.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is negative.</exception>
    public void NavigateToOffset(long offset, int highlightLength = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(highlightLength);
        if (_disposed)
        {
            return;
        }

        if (highlightLength > 0)
        {
            HighlightOffset = offset;
            HighlightLength = highlightLength;
        }

        _ = _navigator.NavigateToOffset(offset);
        _rows.ShowBytes(offset, highlightLength);
        RequestRender();
    }

    /// <summary>Highlights bytes in both columns without moving.</summary>
    /// <param name="offset">The first source offset.</param>
    /// <param name="length">The byte count; zero clears the highlight.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is negative.</exception>
    public void SetHighlight(long offset, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        HighlightOffset = length > 0 ? offset : null;
        HighlightLength = length;
        RequestRender();
    }

    /// <summary>Removes the highlight.</summary>
    public void ClearHighlight() => SetHighlight(0, 0);

    /// <summary>Opens the search bar and focuses its query box (Ctrl+F).</summary>
    public void OpenSearch()
    {
        if (_disposed)
        {
            return;
        }

        IsSearchOpen = true;
        _search.Visibility = Visibility.Visible;
        _legend.IsSearchOpen = true;
        _search.FocusQuery();
    }

    /// <summary>
    ///     Closes the search bar (Esc), cancels a running scan, empties the result line, removes the highlight and
    ///     returns focus to the view, as BMT's CloseSearch did. The highlight goes whether a match or the host set it,
    ///     since BMT kept both in one place. The matches stay, so F3 goes on from the current one without a new scan.
    /// </summary>
    public void CloseSearch()
    {
        if (_disposed || !IsSearchOpen)
        {
            return;
        }

        _searchRunner.Cancel();
        IsSearchOpen = false;
        _search.Visibility = Visibility.Collapsed;
        _legend.IsSearchOpen = false;
        _search.ClearResult();
        ClearHighlight();
        _ = Focus(FocusState.Programmatic);
    }

    /// <summary>Stops hidden work without forgetting the source, position, mode or matches.</summary>
    /// <param name="active">Whether the host's workflow shows the view.</param>
    public void SetPresentationActive(bool active)
    {
        if (_disposed || _active == active)
        {
            return;
        }

        _active = active;
        UpdatePresentationActivity();
    }

    /// <summary>Starts a source's first view: mode, encoding, first offset, highlight and empty regions.</summary>
    private void Begin(HexSourceSession session, HexViewSetup setup, long? pending, long binding)
    {
        var length = session.Layout.Length;
        _ = _navigator.SetMode(setup.Mode ?? _navigator.Mode);
        _encoding = setup.Encoding ?? _encoding;
        _toolbar.Mode = _navigator.Mode;
        _toolbar.Encoding = _encoding;
        _navigator.Load(length);
        var fromSetup = setup.InitialOffset > 0 || setup.InitialHighlightLength > 0 || pending is null;
        if (fromSetup)
        {
            HighlightOffset = setup.InitialHighlightLength > 0 ? setup.InitialOffset : null;
            HighlightLength = setup.InitialHighlightLength;
        }

        _ = _navigator.NavigateToOffset(Math.Min(fromSetup ? setup.InitialOffset : pending ?? 0, length));
        _minimap.SetSource(length, session.Regions);
        _legend.SetLegend(session.Regions.Legend);
        ShowModeParts();
        session.OnSourceRetired(() => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed && binding == _binding)
            {
                _ = ClearRetiredSourceAsync();
            }
        }));
        PublishState();
    }

    /// <summary>
    ///     Moves the current source to the retired set and empties the parts. A highlight asked for while no source was
    ///     shown stays for the next one.
    /// </summary>
    private void RetireCurrent()
    {
        if (_session is { } session)
        {
            _retired.Add(session);
            HighlightOffset = null;
            HighlightLength = 0;
        }

        _session = null;
        _sessionReady = false;
        _navigator.Unload();
        _rows.Clear();
        _text.Clear();
        _minimap.Clear();
        _legend.SetLegend([]);
        _search.ClearResult();
        _position.ShowEmpty();
        _position.Settle(HexViewStatus.Ready);
        PublishState();
    }

    /// <summary>
    ///     Waits for earlier replacements, disposes retired sources, then shows the new one when visible.
    /// </summary>
    private async Task ReplaceAsync(Task prior, long binding)
    {
        await Task.Yield();
        await HexSourceRetirement.DrainAsync(prior);
        Exception? failure = null;
        try
        {
            await _retired.DisposeAllAsync();
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (!_disposed && binding == _binding && _session is not null)
        {
            _sessionReady = true;
            UpdatePresentationActivity();
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Cancels hidden work, or resumes the retained page and starts the regions factory when shown.</summary>
    private void UpdatePresentationActivity()
    {
        if (_disposed)
        {
            return;
        }

        if (!IsPresentationActive)
        {
            _needsRender |= _renderer.IsReading || _searchRunner.IsSearching;
            CancelWork(true);
        }
        else if (_sessionReady && _session is { } session)
        {
            StartRegions(session);
            if (_needsRender)
            {
                RequestRender();
            }
        }

        RefreshCommands();
    }

    /// <summary>
    ///     Shows the new position at once and reads its page, superseding any read before it. The read waits while the
    ///     view is hidden, and while a scan runs over a forward-only source, whose reads would make the scan replay.
    /// </summary>
    private void RequestRender()
    {
        PublishState();
        if (_disposed || _session is not { } session)
        {
            return;
        }

        if (!_sessionReady || !IsPresentationActive ||
            (_searchRunner.IsSearching && session.Source.Access == ByteSourceAccess.ForwardReplay))
        {
            _needsRender = true;
            return;
        }

        _needsRender = false;
        _renderer.Render(session, _encoding, HighlightOffset, HighlightLength);
        RefreshCommands();
    }

    /// <summary>
    ///     The renderer started or ended a wait, or a Text page moved the position or changed its length.
    /// </summary>
    private void OnRenderStateChanged(bool moved)
    {
        if (_disposed)
        {
            return;
        }

        if (moved)
        {
            PublishState();
        }
        else
        {
            RefreshCommands();
        }
    }

    /// <summary>Starts a search step, or opens the search bar when the query is empty.</summary>
    private void StartSearch(bool backward)
    {
        if (!IsAvailable || _session is not { } session)
        {
            return;
        }

        if (string.IsNullOrEmpty(_search.Query))
        {
            OpenSearch();
            return;
        }

        _searchRunner.Start(session, _encoding, _navigator.Offset, backward);
        RefreshCommands();
    }

    /// <summary>
    ///     A search found a match: highlight it and go there, remembering the page it leaves, with the columns moved
    ///     sideways to it in a pane narrower than they are.
    /// </summary>
    private void ShowMatch(long offset, int length)
    {
        HighlightOffset = offset;
        HighlightLength = length;
        _ = _navigator.GoToOffset(offset);
        _rows.ShowBytes(offset, length);
        _needsRender = true;
    }

    /// <summary>The latest search step ended: draw a page it deferred or moved to.</summary>
    private void OnSearchFinished()
    {
        if (_disposed)
        {
            return;
        }

        if (_needsRender)
        {
            RequestRender();
        }
        else
        {
            RefreshCommands();
        }
    }

    /// <summary>
    ///     Reads the offset box as the offset column shows offsets, with the layout's offset base, and goes to that
    ///     source offset, remembering the page it leaves.
    /// </summary>
    private void GoToTypedOffset()
    {
        if (!IsAvailable || _session is not { } session)
        {
            return;
        }

        var layout = session.Layout;
        if (!HexOffsetInput.TryParse(_toolbar.OffsetText, layout.Length, layout.OffsetBase, out var offset))
        {
            _position.SettleRefusedOffset(layout);
            return;
        }

        _position.Settle(HexViewStatus.Ready);
        Moved(_navigator.GoToOffset(offset));
    }

    /// <summary>Switches Hex and Text mode at the same offset; the history is cleared.</summary>
    private void ApplyMode(HexViewMode mode)
    {
        if (_disposed || !_navigator.SetMode(mode))
        {
            return;
        }

        _toolbar.Mode = mode;
        _position.Settle(HexViewStatus.Ready);
        ShowModeParts();
        RequestRender();
    }

    /// <summary>Changes the encoding of Text mode and text search; the history is cleared, as AWE does.</summary>
    private void ApplyEncoding(AssetContentEncoding encoding)
    {
        if (!Enum.IsDefined(encoding))
        {
            throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Unknown text encoding.");
        }

        if (_disposed || encoding == _encoding)
        {
            return;
        }

        _encoding = encoding;
        _toolbar.Encoding = encoding;
        _navigator.ClearHistory();
        _position.Settle(HexViewStatus.Ready);
        if (_navigator.Mode == HexViewMode.Text)
        {
            RequestRender();
        }
        else
        {
            RefreshCommands();
        }
    }

    /// <summary>The minimap asked for a row: the top row in Hex mode, the page start in Text mode.</summary>
    private void ShowRow(long row)
    {
        if (!IsAvailable || _session is not { } session)
        {
            return;
        }

        Moved(_navigator.Mode == HexViewMode.Hex
            ? _navigator.ScrollTo(row)
            : _navigator.NavigateToOffset(Math.Min(row * HexRowLayout.BytesPerRow, session.Layout.Length)));
    }

    /// <summary>Reads the new page after a move, or only refreshes the bars when nothing moved.</summary>
    private void Moved(bool changed)
    {
        if (changed)
        {
            RequestRender();
        }
        else
        {
            PublishState();
        }
    }

    /// <summary>
    ///     Routes a key through the key table. The view handles every key the table maps, except a command that needs a
    ///     ready source while none is ready: that key goes on to the focused control and the host's own accelerators.
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (_disposed || _localization is null)
        {
            return;
        }

        var command = HexKeyboardRouter.Route((int)args.Key, IsDown(VirtualKey.Control), IsDown(VirtualKey.Shift),
            TargetOf(args.OriginalSource), _navigator.Mode, IsSearchOpen);
        if (command == HexViewCommand.None || (!IsAvailable && HexKeyboardRouter.NeedsSource(command)))
        {
            return;
        }

        args.Handled = true;
        if (!args.KeyStatus.WasKeyDown || HexKeyboardRouter.Repeats(command))
        {
            Execute(command);
        }
    }

    /// <summary>
    ///     A window-wide key, pressed while focus is elsewhere in the window (inside the view the PreviewKeyDown
    ///     handler takes it first): Ctrl+F opens the search bar, as BMT's toggle and AWE's find accelerator did, and F3
    ///     and Shift+F3 step through the matches while the bar is open, as BMT's Find buttons did. While no source is
    ///     ready the key stays unhandled, so the host's own accelerator for it still runs.
    /// </summary>
    private void OnAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!IsAvailable)
        {
            return;
        }

        var command = HexKeyboardRouter.RouteWindowKey((int)sender.Key,
            (sender.Modifiers & VirtualKeyModifiers.Control) != 0, (sender.Modifiers & VirtualKeyModifiers.Shift) != 0,
            IsSearchOpen);
        if (command == HexViewCommand.None)
        {
            return;
        }

        args.Handled = true;
        Execute(command);
    }

    /// <summary>Carries out a routed command.</summary>
    private void Execute(HexViewCommand command)
    {
        switch (command)
        {
            case HexViewCommand.OpenSearch:
                OpenSearch();
                break;
            case HexViewCommand.CloseSearch:
                CloseSearch();
                break;
            case HexViewCommand.Search:
            case HexViewCommand.FindNext:
                StartSearch(false);
                break;
            case HexViewCommand.FindPrevious:
                StartSearch(true);
                break;
            case HexViewCommand.GoToOffset:
                GoToTypedOffset();
                break;
            case HexViewCommand.Copy:
                _ = _rows.CopySelection();
                break;
            default:
                Moved(IsAvailable && Scroll(command));
                break;
        }
    }

    /// <summary>A scrolling key's step.</summary>
    private bool Scroll(HexViewCommand command) => command switch
    {
        HexViewCommand.LineUp => _navigator.LineUp(),
        HexViewCommand.LineDown => _navigator.LineDown(),
        HexViewCommand.PageUp => _navigator.PageUp(),
        HexViewCommand.PageDown => _navigator.PageDown(),
        HexViewCommand.ScrollToStart => _navigator.ScrollToStart(),
        HexViewCommand.ScrollToEnd => _navigator.ScrollToEnd(),
        _ => false
    };

    /// <summary>
    ///     Where a key lands: the query box, the offset box, another text box, another control or selectable text (the
    ///     position and status lines keep their own Ctrl+C), or the view, which includes the hex and ASCII columns.
    /// </summary>
    private HexKeyTarget TargetOf(object? element)
    {
        if (_search.IsQueryBox(element))
        {
            return HexKeyTarget.SearchBox;
        }

        if (_toolbar.IsOffsetBox(element))
        {
            return HexKeyTarget.OffsetBox;
        }

        return element switch
        {
            TextBox => HexKeyTarget.TextPage,
            HexRowsPresenter or HexMinimap => HexKeyTarget.View,
            TextBlock when !_rows.IsColumn(element) => HexKeyTarget.Control,
            Control control when !ReferenceEquals(control, this) => HexKeyTarget.Control,
            _ => HexKeyTarget.View
        };
    }

    /// <summary>
    ///     One wheel notch over the rows: one row, ten with Ctrl (BMT), handled even when a column handled it. A
    ///     horizontal wheel or a touchpad's sideways swipe moves the columns sideways while the pane is narrower than
    ///     they are, and otherwise goes on to the host, as before.
    /// </summary>
    private void OnRowsWheel(object sender, PointerRoutedEventArgs args)
    {
        if (!IsAvailable || _navigator.Mode != HexViewMode.Hex)
        {
            return;
        }

        var properties = args.GetCurrentPoint(_rows).Properties;
        if (properties.IsHorizontalMouseWheel)
        {
            if (_rows.ScrollSideways(properties.MouseWheelDelta))
            {
                args.Handled = true;
            }

            return;
        }

        args.Handled = true;
        Moved(_navigator.Wheel(properties.MouseWheelDelta, (args.KeyModifiers & VirtualKeyModifiers.Control) != 0));
    }

    /// <summary>The theme changed: the code-drawn parts take the new palette and the page is drawn again.</summary>
    /// <summary>
    ///     The view's width changed: the minimap takes HexNarrowFit's width for it, so the whole view fits a 288 DIP
    ///     pane, until the user drags the splitter (the column's width is then not the one the view set last), after
    ///     which their width is kept.
    /// </summary>
    private void FitMinimapColumn(double viewWidth)
    {
        if (_minimapDragged)
        {
            return;
        }

        if (!HexNarrowFit.SameWidth(_minimapColumn.Width.Value, _minimapWidthSet))
        {
            _minimapDragged = true;
            return;
        }

        var width = HexNarrowFit.MinimapWidthFor(viewWidth);
        if (!HexNarrowFit.SameWidth(width, _minimapWidthSet))
        {
            _minimapWidthSet = width;
            _minimapColumn.Width = new GridLength(width);
        }
    }

    private void OnThemeChanged()
    {
        if (_disposed)
        {
            return;
        }

        _legend.ApplyTheme();
        _minimap.ApplyTheme();
        RequestRender();
    }

    /// <summary>Starts the setup's regions factory once, the first time the source is shown.</summary>
    private void StartRegions(HexSourceSession session)
    {
        var retirement = session.Retirement;
        if (session.StartRegions() is { } build)
        {
            _ = AcceptRegionsAsync(session, build, retirement);
        }
    }

    /// <summary>Takes the factory's set if its source is still shown and no host set arrived first.</summary>
    private async Task AcceptRegionsAsync(HexSourceSession session, Task<HexRegionSet> build,
        CancellationToken retirement)
    {
        try
        {
            var regions = await build;
            if (!_disposed && ReferenceEquals(session, _session) && regions is not null &&
                session.AcceptBuiltRegions(regions))
            {
                ShowRegions(session);
            }
        }
        catch (OperationCanceledException) when (retirement.IsCancellationRequested)
        {
            /* The source retired; its regions are no longer wanted. */
        }
        catch (Exception error)
        {
            if (!_disposed && ReferenceEquals(session, _session))
            {
                ReportFailure(error);
            }
        }
    }

    /// <summary>Shows a source's regions in the legend, the minimap and the columns.</summary>
    private void ShowRegions(HexSourceSession session)
    {
        _legend.SetLegend(session.Regions.Legend);
        _minimap.SetSource(session.Layout.Length, session.Regions);
        RequestRender();
    }

    /// <summary>Opens or closes the search bar from the legend's toggle.</summary>
    private void ToggleSearch()
    {
        if (IsSearchOpen)
        {
            CloseSearch();
        }
        else
        {
            OpenSearch();
        }
    }

    /// <summary>
    ///     Shows the position on the scroll bar, the minimap and the offset box (with the layout's offset base, as the
    ///     offset column shows it), and refreshes the commands.
    /// </summary>
    private void PublishState()
    {
        _scroll.SetRange(_navigator.MaxTopRow, _navigator.VisibleRows);
        _scroll.SetValue(_navigator.TopRow);
        _minimap.SetViewport(_navigator.TopRow, _navigator.VisibleRows);
        _toolbar.ShowOffset(_navigator.Offset, _session?.Layout.OffsetBase ?? 0);
        RefreshCommands();
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Enables the commands that can act now.</summary>
    private void RefreshCommands()
    {
        var available = IsAvailable;
        _toolbar.SetCommandState(available, _renderer.IsReading || _searchRunner.IsSearching,
            available && _navigator.CanGoPrevious, available && _navigator.CanGoNext);
        _search.SetAvailable(available);
    }

    /// <summary>Shows the parts of the current mode: rows and scroll bar in Hex mode, the page in Text mode.</summary>
    private void ShowModeParts()
    {
        var hex = _navigator.Mode == HexViewMode.Hex;
        _rows.Visibility = hex ? Visibility.Visible : Visibility.Collapsed;
        _scroll.Visibility = hex ? Visibility.Visible : Visibility.Collapsed;
        _text.Visibility = hex ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Cancels the read and the search in flight.</summary>
    /// <param name="quiet">True when hiding or replacing: the read's cancel leaves the status as it was.</param>
    private void CancelWork(bool quiet)
    {
        _renderer.Cancel(quiet);
        _searchRunner.Cancel();
    }

    /// <summary>Clears the view after its source retired on its own.</summary>
    /// <remarks>
    ///     A failed disposal is not reported again here: <see cref="HexSourceRetirement" /> reported each failed source
    ///     once before its aggregate reached this task, and the next replacement or disposal retries it. Any other
    ///     failure of the clear has not been reported yet, so it is.
    /// </remarks>
    private async Task ClearRetiredSourceAsync()
    {
        try
        {
            await ClearAsync();
        }
        catch (AggregateException)
        {
            /* Every inner failure was reported once by HexSourceRetirement; the aggregate is only observed. */
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
    }

    /// <summary>Disposes a source the view refused, then fails with the reason.</summary>
    private async Task RejectAsync(IByteSource? source, Exception reason)
    {
        await HexSourceRetirement.DrainAsync(_disposal ?? _transition);
        if (source is not null)
        {
            await source.DisposeAsync();
        }

        ExceptionDispatchInfo.Capture(reason).Throw();
    }

    /// <summary>Drains the last replacement and search, then disposes every retired source.</summary>
    private async Task RetireAsync(Task transition, Task search)
    {
        await HexSourceRetirement.DrainAsync(transition);
        await HexSourceRetirement.DrainAsync(search);
        await _retired.DisposeAllAsync();
    }

    /// <summary>Reports a failure without letting a host's handler break the view's cleanup.</summary>
    private void ReportFailure(Exception error)
    {
        try
        {
            Failed?.Invoke(this, error);
        }
        catch (Exception callbackError)
        {
            error.Data["HexView.FailedCallback"] = callbackError;
        }
    }

    /// <summary>Whether a key is held now.</summary>
    private static bool IsDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    /// <summary>One keyboard accelerator for each window-wide key of the key table.</summary>
    private static KeyboardAccelerator[] CreateAccelerators()
    {
        var keys = HexKeyboardRouter.WindowKeys;
        var accelerators = new KeyboardAccelerator[keys.Count];
        for (var index = 0; index < keys.Count; index++)
        {
            var (virtualKey, control, shift) = keys[index];
            var modifiers = VirtualKeyModifiers.None;
            if (control)
            {
                modifiers |= VirtualKeyModifiers.Control;
            }

            if (shift)
            {
                modifiers |= VirtualKeyModifiers.Shift;
            }

            accelerators[index] = new KeyboardAccelerator { Key = (VirtualKey)virtualKey, Modifiers = modifiers };
        }

        return accelerators;
    }

    /// <summary>Adds a part to a grid cell.</summary>
    private static void Place(Grid grid, FrameworkElement element, int row, int column, int columnSpan = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        grid.Children.Add(element);
    }
}
