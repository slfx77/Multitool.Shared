// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     BMT's Explore &gt; Data sub-tab strip for every application: one tab per <see cref="DataTabSpec" />, each showing a
///     placeholder until it is filled, and each filled on its first selection once per source. The source is open for
///     fills between <see cref="MarkSourceReady" /> and <see cref="ResetSourceAsync" />: call
///     <see cref="MarkSourceReady" /> once a source is loaded, and again after every reset; until then every tab with a
///     fill shows its placeholder and nothing fills.
/// </summary>
/// <remarks>
///     <para>
///         The application decides which tabs show and in what order with <c>DataTabPolicy</c> (display order, host
///         filter, conditional tabs) and passes them to <see cref="SetTabs" />. The selection is kept while its tab is
///         still shown, otherwise the first tab is selected. The selected tab's item stays in the strip while the others
///         are rearranged around it, as BMT does, so native content such as a swap chain is never unloaded by a rebuild.
///     </para>
///     <para>
///         Source lifetime: <see cref="ResetSourceAsync" />, before the source is replaced or closed and when the view
///         closes, cancels every running fill, unfills every tab and shows the placeholders at once; await the task it
///         returns before disposing or replacing what the fills read, as BMT drains its session tasks before teardown.
///         <see cref="MarkSourceReady" />, once the new source is loaded, fills the selected tab, and every other tab on
///         its first selection, as BMT fills nothing while its analysis pipeline runs. A fill that throws is reported
///         through <see cref="FillFailed" /> and, like a cancelled one, leaves its tab fillable: it fills again when the
///         tab is next selected. A tab whose spec has no fill shows its content at once, with or without a source.
///         <see cref="SelectAndFillAsync" /> selects a tab and lets a link into it wait until its content is filled.
///     </para>
///     <para>
///         While a fill runs, its tab shows the fill's status and progress (<see cref="DataTabFillContext" />), or its
///         content when the spec says the content shows its own; a fill that marks its tab empty leaves the placeholder
///         up with its message for that source.
///     </para>
///     <para>
///         The strip's automation identity is <c>Data.Tabs</c>; each tab's is <c>Data.Tab.&lt;Key&gt;</c> and its
///         placeholder text's <c>Data.Tab.&lt;Key&gt;.Placeholder</c>. Captions follow the window's display language
///         through <see cref="Initialize" />, or through the window's localization context once the host is loaded.
///         The placeholder styles come from the application's resources, which merge the Shared theme
///         (<c>AwtTheme.xaml</c>), as for every Shared container; the host merges no theme of its own, so the
///         application's overrides of WinUI resources reach the tabs' content. Use the host on its UI thread. The partial
///         declaration lets C#/WinRT generate this control's WinRT interface metadata; the class has no other part.
///     </para>
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class DataTabHost : UserControl
{
    private const string FailedKey = "Data.Placeholder.Failed";
    private const string FillingKey = "Data.Placeholder.Loading";
    private const string OpenSourceKey = "Data.Placeholder.OpenSource";

    private readonly DataTabFills _fills = new();
    private readonly Dictionary<string, DataTabPage> _pages = new(StringComparer.Ordinal);

    private readonly TabView _tabs = new()
    {
        VerticalAlignment = VerticalAlignment.Stretch,
        IsAddTabButtonVisible = false,
        Padding = new Thickness(0),
        CornerRadius = new CornerRadius(0),
        TabWidthMode = TabViewWidthMode.SizeToContent,
        CanDragTabs = false,
        CanReorderTabs = false
    };

    private bool _configuring;
    private LocalizationController? _localization;
    private string? _selectedKey;
    private string[] _shown = [];

    /// <summary>Creates an empty strip with no source, before any tab or window language is set.</summary>
    public DataTabHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        AutomationProperties.SetAutomationId(_tabs, "Data.Tabs");
        DataText.BindShared(null, _tabs, AutomationProperties.NameProperty, "Data.Tabs");
        _tabs.SelectionChanged += OnTabsSelectionChanged;
        _tabs.Resources["TabViewHeaderPadding"] = new Thickness(0);
        _tabs.Style = (Style)Application.Current.Resources["ExploreDataStripStyle"];
        _tabs.Loaded += AlignStrip;
        Content = _tabs;
    }

    // The platform keeps 8 free before the first tab for its edge lines, which this strip doesn't show.
    private static void AlignStrip(object sender, RoutedEventArgs args)
    {
        var pending = new Queue<DependencyObject>([(DependencyObject)sender]);
        while (pending.TryDequeue(out var element))
        {
            if (element is TabViewListView strip)
            {
                strip.Margin = new Thickness(-8, 0, 0, 0);
                return;
            }

            for (var child = 0; child < VisualTreeHelper.GetChildrenCount(element); child++)
            {
                pending.Enqueue(VisualTreeHelper.GetChild(element, child));
            }
        }
    }

    /// <summary>Content at the strip's right end, such as BMT's load order command; null leaves it empty.</summary>
    public object? TabStripFooter
    {
        get => _tabs.TabStripFooter;
        set => _tabs.TabStripFooter = value;
    }

    /// <summary>The selected tab's key, or null while no tab shows.</summary>
    public string? SelectedKey => _selectedKey;

    /// <summary>The shown tabs' keys in display order.</summary>
    public IReadOnlyList<string> TabKeys => Array.AsReadOnly(_shown);

    /// <summary>Whether a source is ready, so a selected tab fills; false until <see cref="MarkSourceReady" />.</summary>
    public bool IsSourceReady => _fills.IsSourceReady;

    /// <summary>Raised on the UI thread after the selected tab changes, by the person or by the application.</summary>
    /// <remarks>The argument is the new <see cref="SelectedKey" />. Rearranging the strip alone raises nothing.</remarks>
    public event EventHandler<string?>? SelectionChanged;

    /// <summary>Raised on the UI thread when a tab's fill throws for the current source; the tab stays fillable.</summary>
    public event EventHandler<DataTabFillFailedEventArgs>? FillFailed;

    /// <summary>Binds the captions and placeholders to the window's display language from now on.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    /// <exception cref="InvalidOperationException">The host is already initialized, or called off its UI thread.</exception>
    public void Initialize(LocalizationController localization)
    {
        VerifyThread();
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The Data tab host is already initialized.");
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        DataText.BindShared(localization, _tabs, AutomationProperties.NameProperty, "Data.Tabs");
        foreach (var page in _pages.Values)
        {
            page.BindCaption(localization);
            Refresh(page);
        }
    }

    /// <summary>
    ///     Shows these tabs in this order. A tab seen before keeps its content and fill state; a tab that leaves the
    ///     strip has its running fill cancelled, keeps a finished fill for the same source, and returns as it was.
    /// </summary>
    /// <param name="tabs">The tabs in display order, such as the result of the policy helpers.</param>
    /// <exception cref="ArgumentNullException">The tabs or a spec in them are null.</exception>
    /// <exception cref="ArgumentException">
    ///     A key is not valid or repeated, a caption key or placeholder key is blank, or a content factory is null; the
    ///     strip is then unchanged.
    /// </exception>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public void SetTabs(IEnumerable<DataTabSpec> tabs)
    {
        VerifyThread();
        ArgumentNullException.ThrowIfNull(tabs);
        var specs = DataTabStrip.Validate(tabs);
        var keys = specs.Select(static spec => spec.Key).ToArray();
        _configuring = true;
        try
        {
            foreach (var spec in specs)
            {
                if (_pages.TryGetValue(spec.Key, out var page))
                {
                    page.Apply(spec, _localization);
                    continue;
                }

                _pages.Add(spec.Key, new DataTabPage(spec, _localization));
            }

            foreach (var hidden in _shown.Except(keys, StringComparer.Ordinal))
            {
                if (_fills.Cancel(hidden))
                {
                    _pages[hidden].Forget();
                }
            }

            DataTabStrip.Arrange(_tabs, keys.Select(key => _pages[key].Item).ToArray());
            _shown = keys;
            if (DataTabPolicy.SelectionAfter(_selectedKey, keys) is { } target &&
                !ReferenceEquals(_tabs.SelectedItem, _pages[target].Item))
            {
                _tabs.SelectedItem = _pages[target].Item;
            }
        }
        finally
        {
            _configuring = false;
        }

        foreach (var key in keys)
        {
            Refresh(_pages[key]);
        }

        SettleSelection();
    }

    /// <summary>Selects a shown tab, which fills it if it is not filled for the current source.</summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>True when the tab is shown and now selected; false, changing nothing, for a tab not shown.</returns>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public bool TrySelect(string key)
    {
        VerifyThread();
        if (key is null || Array.IndexOf(_shown, key) < 0)
        {
            return false;
        }

        var item = _pages[key].Item;
        if (!ReferenceEquals(_tabs.SelectedItem, item))
        {
            _tabs.SelectedItem = item;
        }

        // Reassigning an item can leave SelectionChanged unraised; settling again is harmless.
        SettleSelection();
        return true;
    }

    /// <summary>
    ///     Selects a shown tab and returns its fill for the current source, so a link into the tab can wait until the
    ///     content it looks in is filled, as BMT's record links wait for the Records tree.
    /// </summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>
    ///     The fill's end: <see cref="DataTabFillOutcome.Filled" /> at once for a filled tab or a tab without a fill,
    ///     <see cref="DataTabFillOutcome.NotStarted" /> at once while no source is ready or for a tab not shown, and
    ///     otherwise the running fill's result, which may be failed or cancelled. It never faults, except with an
    ///     <see cref="OutOfMemoryException" /> of the fill.
    /// </returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    /// <remarks>The tab fills even when a <see cref="SelectionChanged" /> handler moved the selection on.</remarks>
    public Task<DataTabFillResult> SelectAndFillAsync(string key)
    {
        VerifyThread();
        if (!DataTabKeys.IsValidKey(key))
        {
            throw new ArgumentException("A Data tab key is one or more ASCII letters or digits.", nameof(key));
        }

        return TrySelect(key)
            ? StartFill(_pages[key])
            : Task.FromResult(new DataTabFillResult(key, DataTabFillOutcome.NotStarted));
    }

    /// <summary>Whether a tab is filled for the current source or needs no fill.</summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>
    ///     True when the tab is filled, including a tab whose fill marked it empty for this source, or needs no fill;
    ///     false for a tab never given to <see cref="SetTabs" />.
    /// </returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public bool IsFilled(string key)
    {
        VerifyThread();
        var state = _fills.StateOf(key);
        return _pages.TryGetValue(key, out var page) &&
               (page.Spec.Populate is null || state == DataTabFillState.Filled);
    }

    /// <summary>
    ///     Leaves the current source: at once, cancels every running fill, unfills every tab and shows the placeholders
    ///     until <see cref="MarkSourceReady" />; the returned task then waits until every fill has ended. Call it before
    ///     the source the fills read is replaced or closed, and when the view closes, and await the task before that
    ///     source is disposed.
    /// </summary>
    /// <returns>
    ///     A task that completes once every fill has ended, including fills that ignore their token. It faults only with
    ///     the <see cref="AggregateException" /> of a failed callback registered on a fill's token, after that wait.
    /// </returns>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public Task ResetSourceAsync()
    {
        VerifyThread();
        var drained = _fills.ResetSourceAsync();
        foreach (var page in _pages.Values)
        {
            page.Forget();
        }

        foreach (var key in _shown)
        {
            Refresh(_pages[key]);
        }

        return drained;
    }

    /// <summary>
    ///     Opens the loaded source: the selected tab fills now, every other tab on its first selection. Call it once the
    ///     source is loaded and after every <see cref="ResetSourceAsync" />; no tab fills before it.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public void MarkSourceReady()
    {
        VerifyThread();
        _fills.MarkSourceReady();
        if (_selectedKey is { } key)
        {
            _ = StartFill(_pages[key]);
        }
    }

    /// <summary>
    ///     Unfills one tab for the current source, as after its data changed: a running fill is cancelled, and the tab
    ///     fills again now if it is selected, else on its next selection.
    /// </summary>
    /// <param name="key">The tab's key.</param>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    public void ResetTab(string key)
    {
        VerifyThread();
        _fills.ResetTab(key);
        if (!_pages.TryGetValue(key, out var page))
        {
            return;
        }

        page.Forget();
        Refresh(page);
        if (string.Equals(key, _selectedKey, StringComparison.Ordinal))
        {
            _ = StartFill(page);
        }
    }

    /// <summary>Shows a tab's content or the placeholder that matches its fill state and its fill's reports.</summary>
    /// <param name="page">The tab.</param>
    private void Refresh(DataTabPage page)
    {
        if (page.Spec.Populate is null)
        {
            page.ShowContent();
            return;
        }

        switch (_fills.StateOf(page.Spec.Key))
        {
            case DataTabFillState.Filled:
                // Between the fill's end and its observer, the message is still on the fill's context.
                if ((page.CurrentFill?.EmptyMessage ?? page.EmptyMessage) is { } empty)
                {
                    page.ShowPlaceholder(DataTabPlaceholderText.Of(empty), false, null, _localization);
                    return;
                }

                page.ShowContent();
                return;
            case DataTabFillState.Filling:
                if (page.Spec.ShowContentWhileFilling)
                {
                    page.ShowContent();
                    return;
                }

                page.ShowPlaceholder(
                    page.FillStatus is { } status
                        ? DataTabPlaceholderText.Of(status)
                        : DataTabPlaceholderText.Shared(FillingKey), true, page.FillProgress, _localization);
                return;
            case DataTabFillState.Failed:
                page.ShowPlaceholder(DataTabPlaceholderText.Shared(FailedKey), false, null, _localization);
                return;
            default:
                page.ShowPlaceholder(
                    page.UnfilledText is { } unfilled
                        ? DataTabPlaceholderText.Of(unfilled)
                        : DataTabPlaceholderText.Shared(OpenSourceKey), false, null, _localization);
                return;
        }
    }

    /// <summary>Publishes a changed selection once and fills the selected tab if it needs it.</summary>
    private void SettleSelection()
    {
        var key = (_tabs.SelectedItem as TabViewItem)?.Tag as string;
        if (key is not null && Array.IndexOf(_shown, key) < 0)
        {
            key = null;
        }

        if (!string.Equals(key, _selectedKey, StringComparison.Ordinal))
        {
            _selectedKey = key;
            SelectionChanged?.Invoke(this, key);
        }

        // A handler may have selected another tab; fill whatever is selected now.
        if (_selectedKey is { } selected)
        {
            _ = StartFill(_pages[selected]);
        }
    }

    /// <summary>
    ///     Fills a tab once for the current source, or joins its running fill, and shows the outcome. Nothing new runs
    ///     for a tab without a fill, for a filled or filling tab, or while no source is ready.
    /// </summary>
    /// <param name="page">The tab, usually the selected one.</param>
    /// <returns>The fill's end, as <see cref="DataTabFills.FillAsync" /> reports it.</returns>
    private Task<DataTabFillResult> StartFill(DataTabPage page)
    {
        var key = page.Spec.Key;
        if (page.Spec.Populate is not { } populate)
        {
            Refresh(page);
            return Task.FromResult(new DataTabFillResult(key, DataTabFillOutcome.Filled));
        }

        var begins = _fills.CanBegin(key);
        DataTabFillContext? context = null;
        var run = _fills.FillAsync(key, token =>
        {
            page.Realize();
            context = new DataTabFillContext(key, token, page, DispatcherQueue, () => Refresh(page));
            page.BeginFill(context);
            Refresh(page);
            return populate(context);
        });
        Refresh(page);
        if (begins)
        {
            ObserveFill(page, run, () => context);
        }

        return run;
    }

    /// <summary>Shows a fill's outcome once it ends and reports a failure.</summary>
    /// <param name="page">The tab.</param>
    /// <param name="run">The fill.</param>
    /// <param name="contextOf">The fill's context once it started, or null for a fill cancelled before it started.</param>
    /// <remarks>
    ///     The fill's own failure is caught by <see cref="DataTabFills" /> and reported through <see cref="FillFailed" />;
    ///     a failure of a <see cref="FillFailed" /> handler, or an <see cref="OutOfMemoryException" /> of the fill,
    ///     surfaces on the UI thread, as any event handler's does.
    /// </remarks>
    private async void ObserveFill(DataTabPage page, Task<DataTabFillResult> run, Func<DataTabFillContext?> contextOf)
    {
        var result = await run;
        if (contextOf() is { } context)
        {
            page.EndFill(context, result.Outcome == DataTabFillOutcome.Filled ? context.EmptyMessage : null);
        }

        Refresh(page);
        if (result is { Outcome: DataTabFillOutcome.Failed, Failure: { } failure })
        {
            FillFailed?.Invoke(this, new DataTabFillFailedEventArgs(result.Key, failure));
        }
    }

    /// <summary>Settles a selection the person or the strip made, unless the strip is being rearranged.</summary>
    /// <param name="sender">The strip.</param>
    /// <param name="args">The change; the selected item is read from the strip.</param>
    private void OnTabsSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_configuring)
        {
            SettleSelection();
        }
    }

    /// <summary>Refuses a call from another thread before any strip or fill state changes.</summary>
    /// <exception cref="InvalidOperationException">Called off the host's UI thread.</exception>
    private void VerifyThread()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Data tab host calls require the owning UI thread.");
        }
    }
}
