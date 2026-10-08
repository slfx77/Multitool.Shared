using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises live header localization through mounted native table behavior and real sort commands.</summary>
internal sealed class TableLocalizationProbe : IDisposable
{
    private readonly string _name;
    private readonly LocalizationController _localization;
    private readonly Grid _host = new() { Height = 120 };
    private readonly Grid _header = new();
    private readonly ListView _items = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly Button _key = new();
    private readonly Button _value = new();
    private readonly DependencyProperty _contentProperty = ContentControl.ContentProperty;
    private readonly object[] _rows =
    [
        new GalleryContextProbeTile { DisplayName = "B", Kind = "2" },
        new GalleryContextProbeTile { DisplayName = "A", Kind = "1" }
    ];
    private bool _disposed;

    /// <summary>Builds a table whose two captions have direct bindings, optionally also owning its host context.</summary>
    /// <param name="localization">The existing probe window's display controller.</param>
    /// <param name="hostContext">Whether the table host explicitly carries that same controller.</param>
    private TableLocalizationProbe(LocalizationController localization, bool hostContext)
    {
        _localization = localization;
        _name = hostContext ? "host-context" : "header-context-only";
        _host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_value, 1);
        Grid.SetRow(_items, 1);
        _header.Children.Add(_key);
        _header.Children.Add(_value);
        _host.Children.Add(_header);
        _host.Children.Add(_items);
        if (hostContext) DisplayLocalization.SetContext(_host, localization);
        localization.Bind(_key, _contentProperty, "First");
        localization.Bind(_value, _contentProperty, "Second");
        AutomationProperties.SetAutomationId(_key, "TableLocalization." + _name + ".Key");
        AutomationProperties.SetAutomationId(_value, "TableLocalization." + _name + ".Value");
        AutomationProperties.SetAutomationId(_items, "TableLocalization." + _name + ".Rows");
        FileTableBehavior.SetSortProperty(_key, "DisplayName");
        FileTableBehavior.SetSortProperty(_value, "Kind");
        FileTableBehavior.SetHeader(_host, _header);
        FileTableBehavior.SetItemsView(_host, _items);
        FileTableBehavior.SetIsEnabled(_host, true);
        FileTableBehavior.SetSource(_host, _rows);
    }

    /// <summary>Compares explicit host ownership with directly bound header ownership without recreating either table.</summary>
    /// <param name="mount">The live window panel; it must not supply a localization context to these sibling fixtures.</param>
    /// <param name="localization">The existing controller with First/Second English and French fixture resources.</param>
    /// <param name="observations">Retains diagnostic values even if a later assertion fails.</param>
    /// <param name="require">The window's counted assertion callback.</param>
    /// <returns>Completion after both mounted tables are checked and their native behavior is detached.</returns>
    internal static async Task RunAsync(Panel mount, LocalizationController localization,
        List<object> observations, Action<bool, string> require)
    {
        var retainedBinding = await CheckNativeRetainedAsync(mount, localization, observations);
        using var owned = new TableLocalizationProbe(localization, true);
        using var headersOnly = new TableLocalizationProbe(localization, false);
        mount.Children.Add(owned._host);
        mount.Children.Add(headersOnly._host);
        try
        {
            await WaitForAsync(() => owned._key.IsLoaded && headersOnly._key.IsLoaded);
            owned.Observe("mounted", observations);
            headersOnly.Observe("mounted", observations);
            require(ReferenceEquals(DisplayLocalization.GetContext(owned._host), localization) &&
                    DisplayLocalization.GetContext(headersOnly._host) is null,
                "The two native tables must differ only in host localization ownership.");
            owned.PrepareSort();
            headersOnly.PrepareSort();
            await WaitForAsync(() => owned.IsSorted() && headersOnly.IsSorted());
            owned.Observe("sorted-english", observations);
            headersOnly.Observe("sorted-english", observations);
            var ownedSource = owned._items.ItemsSource;
            var headersSource = headersOnly._items.ItemsSource;
            var ownedWidths = owned.Widths();
            var headersWidths = headersOnly.Widths();

            localization.Language.SetLanguage("fr-FR");
            await AdvanceAsync(mount);
            owned.Observe("sorted-french", observations);
            headersOnly.Observe("sorted-french", observations);
            owned.Check(ownedSource, ownedWidths, "Un", "Deux", require);
            headersOnly.Check(headersSource, headersWidths, "Un", "Deux", require);

            localization.Language.SetLanguage("en-US");
            await AdvanceAsync(mount);
            owned.Observe("restored-english", observations);
            headersOnly.Observe("restored-english", observations);
            owned.Check(ownedSource, ownedWidths, "Alpha", "Beta", require);
            headersOnly.Check(headersSource, headersWidths, "Alpha", "Beta", require);
            require(retainedBinding, "Native-retained unnamed headers must preserve their binding after managed collection; inspect native-retained observations.");
        }
        finally
        {
            mount.Children.Remove(owned._host);
            mount.Children.Remove(headersOnly._host);
            localization.Language.SetLanguage("en-US");
        }
    }

    /// <summary>Detaches the mounted behavior while leaving controller disposal to the probe window.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        FileTableBehavior.SetIsEnabled(_host, false);
    }

    /// <summary>Sets a session width and selected source row, then invokes the native sortable header.</summary>
    private void PrepareSort()
    {
        _header.ColumnDefinitions[0].Width = new GridLength(192);
        _items.SelectedItem = _rows[0];
        Invoke(_key);
    }

    /// <summary>Invokes the actual mounted button's automation provider without changing physical focus or input.</summary>
    /// <param name="button">The mounted sortable header.</param>
    private static void Invoke(Button button)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)
            ?? throw new InvalidOperationException("The mounted header has no native automation peer.");
        if (peer.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            throw new InvalidOperationException("The mounted header has no native Invoke provider.");
        invoke.Invoke();
    }

    /// <summary>Checks an unnamed native-retained caption before table registration can root its managed wrapper.</summary>
    /// <param name="mount">The mounted fixture parent.</param>
    /// <param name="localization">The existing language owner.</param>
    /// <param name="observations">Diagnostic values retained even when binding lookup fails.</param>
    /// <returns>Whether both property lookups and native caption refresh survive collection.</returns>
    private static async Task<bool> CheckNativeRetainedAsync(Panel mount, LocalizationController localization,
        List<object> observations)
    {
        var fixture = CreateNativeRetained(localization);
        mount.Children.Add(fixture.Host);
        try
        {
            await WaitForAsync(() => fixture.Host.IsLoaded);
#pragma warning disable S1215 // This opt-in regression deliberately exercises native retention across managed collection.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
#pragma warning restore S1215
            await AdvanceAsync(mount);
            var survived = fixture.Original.TryGetTarget(out var original);
            var key = (Button)fixture.Header.Children[0];
            var fresh = ContentControl.ContentProperty;
            var retained = localization.Resolve(key, fixture.Property, "<missing>");
            var reacquired = localization.Resolve(key, fresh, "<missing>");
            observations.Add(new
            {
                table = "native-retained", stage = "collected-before-enable", wrapperCollected = !survived,
                sameWrapper = survived && ReferenceEquals(original, key),
                hostOwner = ReferenceEquals(DisplayLocalization.GetContext(fixture.Host), localization),
                headerOwner = ReferenceEquals(DisplayLocalization.GetContext(key), localization),
                samePropertyWrapper = ReferenceEquals(fixture.Property, fresh),
                retainedProperty = retained, freshProperty = reacquired, content = key.Content?.ToString()
            });
            localization.Language.SetLanguage("fr-FR");
            await AdvanceAsync(mount);
            var translated = key.Content?.ToString();
            observations.Add(new
            {
                table = "native-retained", stage = "enabled-french", wrapperCollected = !survived,
                retainedProperty = localization.Resolve(key, fixture.Property, "<missing>"),
                freshProperty = localization.Resolve(key, ContentControl.ContentProperty, "<missing>"),
                content = translated
            });
            return retained == "Alpha" && reacquired == "Alpha" && translated == "Un";
        }
        finally
        {
            mount.Children.Remove(fixture.Host);
            localization.Language.SetLanguage("en-US");
        }
    }

    /// <summary>Leaves the unnamed caption owned only by native parenting and its weak binding before returning.</summary>
    /// <param name="localization">The explicit host and caption owner.</param>
    /// <returns>Native parents, a weak original wrapper and the dependency property used for registration.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Grid Host, Grid Header, WeakReference<Button> Original, DependencyProperty Property)
        CreateNativeRetained(LocalizationController localization)
    {
        var host = new Grid { Height = 120 };
        var header = new Grid();
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var key = new Button();
        var property = ContentControl.ContentProperty;
        localization.Bind(key, property, "First");
        AutomationProperties.SetAutomationId(key, "TableLocalization.NativeRetained.Key");
        FileTableBehavior.SetSortProperty(key, "Length");
        header.Children.Add(key);
        host.Children.Add(header);
        DisplayLocalization.SetContext(host, localization);
        return (host, header, new WeakReference<Button>(key), property);
    }

    /// <summary>Checks the original reference row identities through the actual sorted view.</summary>
    /// <returns>Whether native sorting placed the A row before B without replacing either source row.</returns>
    private bool IsSorted() => _items.ItemsSource is IList { Count: 2 } source &&
        ReferenceEquals(source[0], _rows[1]) && ReferenceEquals(source[1], _rows[0]);

    /// <summary>Snapshots authored widths rather than transient measured widths during layout.</summary>
    /// <returns>Both retained GridLength values, including the fluid column's unit.</returns>
    private GridLength[] Widths() => _header.ColumnDefinitions.Select(column => column.Width).ToArray();

    /// <summary>Records context and property-identity lookup independently of final caption assertions.</summary>
    /// <param name="stage">The bounded scenario stage.</param>
    /// <param name="observations">The report-owned observation collection.</param>
    private void Observe(string stage, List<object> observations)
    {
        var freshProperty = ContentControl.ContentProperty;
        observations.Add(new
        {
            table = _name, stage,
            hostOwner = ReferenceEquals(DisplayLocalization.GetContext(_host), _localization),
            headerOwner = ReferenceEquals(DisplayLocalization.GetContext(_key), _localization),
            samePropertyWrapper = ReferenceEquals(_contentProperty, freshProperty),
            retainedProperty = _localization.Resolve(_key, _contentProperty, "<missing>"),
            freshProperty = _localization.Resolve(_key, freshProperty, "<missing>"),
            firstContent = _key.Content?.ToString(), secondContent = _value.Content?.ToString(),
            sorted = IsSorted(), selectedOriginal = ReferenceEquals(_items.SelectedItem, _rows[0]),
            widths = Widths().Select(width => new { width.Value, unit = width.GridUnitType.ToString() }).ToArray()
        });
    }

    /// <summary>Requires localized decorated captions while the existing view, selection and widths remain intact.</summary>
    /// <param name="source">The original native sorted projection.</param>
    /// <param name="widths">Widths captured after sorting and before changing language.</param>
    /// <param name="first">Expected localized sorted caption without its indicator.</param>
    /// <param name="second">Expected localized unsorted caption.</param>
    /// <param name="require">The window's counted assertion callback.</param>
    private void Check(object source, GridLength[] widths, string first, string second, Action<bool, string> require)
    {
        require(_key.Content as string == first + " ▲" && _value.Content as string == second,
            _name + ": language changes must refresh both captions while retaining the sort indicator.");
        require(ReferenceEquals(_items.ItemsSource, source) && IsSorted() &&
                ReferenceEquals(_items.SelectedItem, _rows[0]),
            _name + ": language changes must retain the same sorted view, original rows and selected source row.");
        require(Widths().SequenceEqual(widths), _name + ": language changes must retain user column widths and units.");
    }

    /// <summary>Waits for bounded native load or automation dispatch without taking physical input.</summary>
    /// <param name="condition">The native state expected to settle on the owning UI thread.</param>
    /// <returns>Completion when the condition is true; failure after five seconds.</returns>
    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline) throw new TimeoutException("The native table probe did not settle.");
            await Task.Delay(20);
        }
    }

    /// <summary>Allows queued native language callbacks and layout to finish before observing the same controls.</summary>
    /// <param name="mount">The existing native fixture parent.</param>
    /// <returns>Completion after a dispatcher callback and explicit layout update.</returns>
    private static async Task AdvanceAsync(FrameworkElement mount)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!mount.DispatcherQueue.TryEnqueue(() => completion.TrySetResult()))
            throw new InvalidOperationException("The native table dispatcher is shutting down.");
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        mount.UpdateLayout();
    }
}
