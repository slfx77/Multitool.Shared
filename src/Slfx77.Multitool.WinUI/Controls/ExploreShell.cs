using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>A persistent workspace whose views appear in the application's Explore navigation group.</summary>
/// <remarks>The partial declaration permits C#/WinRT to generate this control's WinRT interface metadata.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class ExploreShell : UserControl
{
    private const int MaximumPresentationNotifications = 32;
    private readonly Dictionary<string, string> _defaultRoutes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NavigationViewItem> _navigation = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ExplorePaneState> _panes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ContentPresenter> _presenters = new(StringComparer.Ordinal);
    private readonly Grid _root = new();
    private readonly Dictionary<string, NavigationViewItem> _routeItems = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ExploreRouteRegistration> _routes = new(StringComparer.Ordinal);
    private readonly ExploreRouteSelector _routeSelector;
    private readonly Dictionary<string, string> _selectedRoutes = new(StringComparer.Ordinal);
    private readonly ContentPresenter _source = new();
    private readonly Grid _views = new();

    private readonly ContentPresenter _workspace = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };

    private ExplorePresentation? _effectivePresentation;
    private ExplorePresentation? _notifiedPresentation;
    private bool _notifyingPresentation;
    private int _policyDepth;
    private string? _policyPreviousView;
    private long _policyRevision;
    private bool _reconcilePending;
    private bool _reconciling;
    private bool _registering;

    private string _selectedView = "data";
    private ExploreSourceDrop? _sourceDrop;
    private HashSet<string> _unavailableRoutes = new(StringComparer.Ordinal);
    private HashSet<string> _unavailableViews = new(StringComparer.Ordinal);
    private Dictionary<string, ExplorePresentation> _viewOverrides = new(StringComparer.Ordinal);

    /// <summary>Creates a workspace using the shared localized labels.</summary>
    public ExploreShell() : this(SharedStrings.Create())
    {
    }

    /// <summary>Creates a workspace with an application-supplied catalog.</summary>
    /// <param name="strings">The shared navigation labels.</param>
    public ExploreShell(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        _routeSelector = new ExploreRouteSelector(OnInViewRouteSelected);
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(_source);
        Grid.SetRow(_routeSelector.Element, 1);
        _root.Children.Add(_routeSelector.Element);
        foreach (var (id, key, glyph) in new[]
                 {
                     ("data", "Explore.Data", "\uE9A4"), ("maps", "Explore.Maps", "\uE800"),
                     ("assets", "Explore.Assets", "\uE8B7")
                 })
        {
            var item = new NavigationViewItem
            {
                Content = strings.GetString(key),
                Tag = id,
                Icon = new FontIcon { Glyph = glyph }
            };
            AutomationProperties.SetAutomationId(item, "Explore." + id);
            _navigation.Add(id, item);
            var presenter = new ContentPresenter
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch
            };
            _presenters.Add(id, presenter);
            _views.Children.Add(presenter);
        }

        NavigationItems = Array.AsReadOnly(_navigation.Values.ToArray());
        Grid.SetRow(_views, 2);
        _root.Children.Add(_views);
        Grid.SetRow(_workspace, 2);
        _root.Children.Add(_workspace);
        Content = _root;
        UpdateVisibility();
    }

    /// <summary>Persistent view items to mount once under Explore in the application's left navigation.</summary>
    /// <remarks>The host owns global selection and routes these items through <see cref="TrySelectView" />.</remarks>
    public IReadOnlyList<NavigationViewItem> NavigationItems { get; }

    /// <summary>The navigation item matching the current view, for synchronizing an active Explore host.</summary>
    /// <remarks>Hosts must not change global navigation for background updates while another workspace is active.</remarks>
    public NavigationViewItem SelectedNavigationItem => _navigation[_selectedView];

    /// <summary>The source-selection controls owned by the application.</summary>
    public object? SourceHeader
    {
        get => _source.Content;
        set => _source.Content = value;
    }

    /// <summary>Optional persistent content for applications whose data and maps share native controls.</summary>
    public object? WorkspaceContent
    {
        get => _workspace.Content;
        set
        {
            VerifyMutation();
            _workspace.Content = value;
            UpdateVisibility();
        }
    }

    /// <summary>The rich record-inspection content.</summary>
    public object? DataContent
    {
        get => _presenters["data"].Content;
        set => _presenters["data"].Content = value;
    }

    /// <summary>The application's map content.</summary>
    public object? MapsContent
    {
        get => _presenters["maps"].Content;
        set => _presenters["maps"].Content = value;
    }

    /// <summary>The asset browser content.</summary>
    public object? AssetsContent
    {
        get => _presenters["assets"].Content;
        set => _presenters["assets"].Content = value;
    }

    /// <summary>The selected invariant view identifier: data, maps, or assets.</summary>
    public string SelectedView
    {
        get => _selectedView;
        set
        {
            VerifyMutation();
            if (!_presenters.ContainsKey(value))
            {
                throw new ArgumentException("Unknown Explore view.", nameof(value));
            }

            if (_selectedView == value)
            {
                ReconcilePresentation();
                return;
            }

            var previousView = _selectedView;
            _selectedView = value;
            ReconcilePresentation();
            NotifyNavigationChanged(previousView, true);
        }
    }

    /// <summary>
    ///     Gets the selected visible child item, or the existing parent when no child represents the current
    ///     presentation.
    /// </summary>
    public NavigationViewItem SelectedRouteNavigationItem
    {
        get
        {
            var route = ResolveRoute(_selectedView);
            return !_viewOverrides.ContainsKey(_selectedView) && route is not null &&
                   _routeItems.TryGetValue(route.Id, out var item)
                   && item.Visibility == Visibility.Visible
                ? item
                : SelectedNavigationItem;
        }
    }

    /// <summary>
    ///     Gets the requested pane and variant, including source-specific overrides, independently of successful
    ///     presentation or host activity.
    /// </summary>
    public ExplorePresentation? SelectedPresentation => ResolvePresentation();

    /// <summary>Gets the last settled, successfully active and visible registered pane with its successfully applied variant.</summary>
    /// <remarks>
    ///     Null while reconciling, applying policy, inactive, or unable to establish an unambiguous successful presentation.
    ///     This UI-thread observation borrows existing pane state; it does not select a route, acquire a source or own a pane
    ///     lifetime.
    ///     Applications must continue mounting registered panes in WorkspaceContent and reporting host activity through
    ///     SetHostActive.
    /// </remarks>
    public ExplorePresentation? EffectivePresentation =>
        _reconciling || _policyDepth != 0 ? null : _effectivePresentation;

    /// <summary>Gets whether the application currently presents Explore instead of another global workflow.</summary>
    public bool IsHostActive { get; private set; } = true;

    /// <summary>Refreshes visible navigation text in place without replacing views or changing selection.</summary>
    /// <param name="strings">The new display catalog; invariant view tags and automation identifiers are retained.</param>
    /// <remarks>The host calls this on the control's dispatcher thread after applying its display language.</remarks>
    public void RefreshLocalization(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var data = strings.GetString("Explore.Data");
        var maps = strings.GetString("Explore.Maps");
        var assets = strings.GetString("Explore.Assets");
        _navigation["data"].Content = data;
        _navigation["maps"].Content = maps;
        _navigation["assets"].Content = assets;
    }

    /// <summary>Selects an available item belonging to this workspace without handling another tool's navigation.</summary>
    /// <param name="item">The application's newly selected navigation item.</param>
    /// <returns>True when the item belongs to an available Explore view; otherwise false.</returns>
    public bool TrySelectView(object? item)
    {
        if (item is not NavigationViewItem { Tag: string view, Visibility: Visibility.Visible } navigationItem ||
            !_navigation.TryGetValue(view, out var registered) || !ReferenceEquals(navigationItem, registered) ||
            !IsViewAvailable(view))
        {
            return false;
        }

        SelectedView = view;
        return true;
    }

    /// <summary>
    ///     Makes the workspace a drop target, as BMT's Explore is: a file or folder dropped on it raises
    ///     <see cref="SourceDropped" /> with the first item's path, which the application opens as Open does.
    /// </summary>
    /// <param name="localization">The window's live localization owner, for the drag caption (<c>Source.Open</c>).</param>
    /// <param name="canOpen">
    ///     Whether a new source may be opened now; BMT accepts a drop only while its Open command is enabled
    ///     (<see cref="StandardSourceCommands.CanOpen" />).
    /// </param>
    /// <param name="status">The source context row that shows a drop whose items could not be read or have no path.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">Drop-to-open is already enabled, or the call is off the UI thread.</exception>
    public void EnableSourceDrop(LocalizationController localization, Func<bool> canOpen, SourceContextRow status)
    {
        VerifyMutation();
        _sourceDrop = _sourceDrop is null
            ? new ExploreSourceDrop(this, localization, canOpen, status, path => SourceDropped?.Invoke(this, path))
            : throw new InvalidOperationException("Drop-to-open is already enabled for this Explore shell.");
    }

    /// <summary>Raised on the UI thread with the first dropped item's path once drop-to-open is enabled.</summary>
    /// <remarks>Handlers start the opening and must not throw: the drop completes asynchronously.</remarks>
    public event EventHandler<string>? SourceDropped;

    /// <summary>Raised after the selected workspace view changes.</summary>
    public event EventHandler<string>? SelectedViewChanged;

    /// <summary>
    ///     Raised after registered navigation changes; the application synchronizes global selection only while Explore
    ///     is active.
    /// </summary>
    public event EventHandler? NavigationSelectionChanged;

    /// <summary>Raised after the successfully applied pane and variant settle, including loss of presentation.</summary>
    /// <remarks>
    ///     Read <see cref="EffectivePresentation" /> in the callback; no requested or stale event snapshot is supplied.
    ///     Synchronous observers may navigate. Remaining observers then receive the newer settled state instead of the
    ///     superseded one.
    ///     Observer failures do not roll back presentation or prevent other observers; they propagate together after
    ///     notification.
    ///     At most 32 changed-state notifications run per dispatch to reject observers that continually change presentation.
    ///     No-op requests and localization alone do not notify. Observers retain ownership of their asynchronous work.
    /// </remarks>
    public event EventHandler? EffectivePresentationChanged;

    /// <summary>
    ///     Evaluates a pane factory once and borrows its retained result without mounting it or transferring disposal
    ///     ownership.
    /// </summary>
    /// <param name="registration">Unique pane identity, factory and optional synchronous presentation commands.</param>
    /// <exception cref="ArgumentException">
    ///     The identity is blank or duplicate, or the factory returns an already registered
    ///     element.
    /// </exception>
    /// <exception cref="InvalidOperationException">The factory returns null or attempts a reentrant shell mutation.</exception>
    /// <remarks>
    ///     A throwing factory leaves this registration absent. Factory side effects belong to its application owner.
    ///     The application must retain the returned element in WorkspaceContent before presentation begins.
    /// </remarks>
    public void RegisterPane(ExplorePaneRegistration registration)
    {
        VerifyMutation();
        if (_reconciling || _policyDepth != 0)
        {
            throw new InvalidOperationException(
                "Explore registration must finish before presentation callbacks or policy publication.");
        }

        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(registration.Id);
        ArgumentNullException.ThrowIfNull(registration.Factory);
        if (_panes.ContainsKey(registration.Id))
        {
            throw new ArgumentException("The Explore pane is already registered.", nameof(registration));
        }

        FrameworkElement content;
        _registering = true;
        try
        {
            content = registration.Factory() ??
                      throw new InvalidOperationException("The Explore pane factory returned null.");
        }
        finally
        {
            _registering = false;
        }

        if (_panes.Values.Any(pane => ReferenceEquals(pane.Content, content)))
        {
            throw new ArgumentException("The native pane is already registered under another identity.",
                nameof(registration));
        }

        _panes.Add(registration.Id, new ExplorePaneState(registration, content));
    }

    /// <summary>
    ///     Registers a persistent route and optionally creates one localized native child item beneath its existing
    ///     parent.
    /// </summary>
    /// <param name="registration">The invariant route, registered pane, optional variant and application caption key.</param>
    /// <param name="localization">The borrowed window controller, required for child captions; never disposed by the shell.</param>
    /// <exception cref="ArgumentException">
    ///     A route, parent, pane, caption, automation identity or explicit default is invalid
    ///     or duplicate.
    /// </exception>
    /// <remarks>
    ///     This method does not activate panes. Call SelectRoute, SetHostActive or ApplyAvailability after composing
    ///     registrations.
    /// </remarks>
    public void RegisterRoute(ExploreRouteRegistration registration, LocalizationController? localization = null)
    {
        VerifyMutation();
        if (_reconciling || _policyDepth != 0)
        {
            throw new InvalidOperationException(
                "Explore registration must finish before presentation callbacks or policy publication.");
        }

        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(registration.Id);
        ValidateView(registration.View);
        ValidatePresentation(registration.Presentation);
        if (_routes.ContainsKey(registration.Id))
        {
            throw new ArgumentException("The Explore route is already registered.", nameof(registration));
        }

        if (registration.IsDefault && _defaultRoutes.ContainsKey(registration.View))
        {
            throw new ArgumentException("The Explore parent already has an explicit default route.",
                nameof(registration));
        }

        _routeSelector.Validate(registration, _navigation[registration.View].MenuItems.Count > 0);
        NavigationViewItem? item = null;
        if (registration.LabelKey is { } key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentException.ThrowIfNullOrWhiteSpace(registration.AutomationId);
            ArgumentNullException.ThrowIfNull(localization);
            if (_routeItems.Values.Concat(_navigation.Values).Any(existing =>
                    AutomationProperties.GetAutomationId(existing) == registration.AutomationId) ||
                _routeSelector.HasAutomationId(registration.AutomationId))
            {
                throw new ArgumentException("The Explore automation identity is already registered.",
                    nameof(registration));
            }

            if (registration.InView)
            {
                _routeSelector.Add(registration, localization);
            }
            else
            {
                item = new NavigationViewItem { Tag = registration.Id };
                localization.Bind(item, ContentControl.ContentProperty, key);
                AutomationProperties.SetAutomationId(item, registration.AutomationId);
                _navigation[registration.View].MenuItems.Add(item);
            }
        }
        else if (registration.AutomationId is not null)
        {
            throw new ArgumentException("A parent-only route cannot supply a child automation identity.",
                nameof(registration));
        }

        _routes.Add(registration.Id, registration);
        if (item is not null)
        {
            _routeItems.Add(registration.Id, item);
        }

        if (registration.IsDefault)
        {
            _defaultRoutes.Add(registration.View, registration.Id);
        }

        UpdateRouteSelector();
    }

    /// <summary>Selects an available registered workflow while retaining its parent and all pane instances.</summary>
    /// <param name="routeId">The invariant route registered in this shell.</param>
    /// <exception cref="ArgumentException">The route is unknown or unavailable under the current source policy.</exception>
    /// <remarks>
    ///     Activity callbacks run synchronously on the UI thread. Their failures propagate; failed commands are retried
    ///     by a later reconciliation.
    /// </remarks>
    public void SelectRoute(string routeId)
    {
        VerifyMutation();
        if (!_routes.TryGetValue(routeId, out var route) || !IsRouteAvailable(route) ||
            _viewOverrides.ContainsKey(route.View))
        {
            throw new ArgumentException("The Explore route is unknown or unavailable.", nameof(routeId));
        }

        var oldView = _selectedView;
        var changed = oldView != route.View || !_selectedRoutes.TryGetValue(route.View, out var prior) ||
                      prior != route.Id;
        _selectedRoutes[route.View] = route.Id;
        _selectedView = route.View;
        ReconcilePresentation();
        NotifyNavigationChanged(oldView, changed);
    }

    /// <summary>Accepts only actual available child or parent items belonging to this shell.</summary>
    /// <param name="item">The item received from the application's existing global navigation.</param>
    /// <returns>True after selecting a registered item; false for foreign, hidden or overridden children.</returns>
    public bool TrySelectNavigationItem(object? item)
    {
        VerifyMutation();
        if (item is NavigationViewItem { Tag: string id, Visibility: Visibility.Visible } child &&
            _routeItems.TryGetValue(id, out var registered) && ReferenceEquals(child, registered) &&
            _routes.TryGetValue(id, out var route) && IsRouteAvailable(route) &&
            !_viewOverrides.ContainsKey(route.View))
        {
            SelectRoute(id);
            return true;
        }

        return TrySelectView(item);
    }

    /// <summary>Tests whether global navigation already identifies the current available parent or exact selected child.</summary>
    /// <param name="item">The global selection, which can belong to Settings or another tool.</param>
    /// <returns>True only for a visible item owned by this shell that represents its effective current selection.</returns>
    public bool IsCurrentNavigationItem(object? item)
    {
        return item is NavigationViewItem { Visibility: Visibility.Visible } &&
               (ReferenceEquals(item, SelectedNavigationItem) || ReferenceEquals(item, SelectedRouteNavigationItem));
    }

    /// <summary>Changes effective presentation without selecting a global destination or changing source ownership.</summary>
    /// <param name="active">Whether the application is presenting Explore.</param>
    /// <remarks>
    ///     Repeated commands preserve visibility and successful callback state. Async work started by callbacks remains
    ///     application-owned.
    /// </remarks>
    public void SetHostActive(bool active)
    {
        VerifyMutation();
        IsHostActive = active;
        ReconcilePresentation();
    }

    /// <summary>Validates and copies one complete source-policy snapshot before changing routes, overrides or presentation.</summary>
    /// <param name="availability">Application-resolved hidden parents/routes and optional parent presentation overrides.</param>
    /// <exception cref="ArgumentException">Any referenced view, route or pane is not registered.</exception>
    /// <remarks>
    ///     Validation failure leaves existing policy unchanged. Remembered child choices survive temporary unavailability.
    ///     Native or callback failures propagate after attempting independent pane deactivation; ownership remains with the
    ///     application.
    /// </remarks>
    public void ApplyAvailability(ExploreAvailability availability)
    {
        VerifyMutation();
        ArgumentNullException.ThrowIfNull(availability);
        ArgumentNullException.ThrowIfNull(availability.UnavailableViews);
        ArgumentNullException.ThrowIfNull(availability.UnavailableRoutes);
        ArgumentNullException.ThrowIfNull(availability.ViewOverrides);
        var views = new HashSet<string>(availability.UnavailableViews, StringComparer.Ordinal);
        foreach (var view in views)
        {
            ValidateView(view);
        }

        var routes = new HashSet<string>(availability.UnavailableRoutes, StringComparer.Ordinal);
        foreach (var route in routes)
        {
            if (route is null || !_routes.ContainsKey(route))
            {
                throw new ArgumentException("Unknown Explore route in availability.", nameof(availability));
            }
        }

        var overrides = new Dictionary<string, ExplorePresentation>(StringComparer.Ordinal);
        foreach (var (view, presentation) in availability.ViewOverrides)
        {
            ValidateView(view);
            ValidatePresentation(presentation);
            overrides.Add(view, presentation);
        }

        if (_policyDepth++ == 0)
        {
            _policyPreviousView = _selectedView;
        }

        try
        {
            var revision = ++_policyRevision;
            _unavailableViews = views;
            _unavailableRoutes = routes;
            _viewOverrides = overrides;
            SelectAvailableParent();
            foreach (var (view, item) in _navigation)
            {
                if (revision != _policyRevision)
                {
                    break;
                }

                item.Visibility = IsViewAvailable(view) ? Visibility.Visible : Visibility.Collapsed;
            }

            foreach (var (id, item) in _routeItems)
            {
                if (revision != _policyRevision)
                {
                    break;
                }

                item.Visibility = IsRouteAvailable(_routes[id]) && !_viewOverrides.ContainsKey(_routes[id].View)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }
        finally
        {
            if (--_policyDepth == 0)
            {
                var oldView = _policyPreviousView!;
                _policyPreviousView = null;
                ReconcilePresentation();
                NotifyNavigationChanged(oldView, true);
            }
        }
    }

    /// <summary>Shows or hides one existing parent while preserving registered source overrides and other availability.</summary>
    /// <param name="view">The invariant parent identifier.</param>
    /// <param name="available">Whether the application implements this view.</param>
    public void SetViewAvailable(string view, bool available)
    {
        VerifyMutation();
        ValidateView(view);
        var views = new HashSet<string>(_unavailableViews, StringComparer.Ordinal);
        if (available)
        {
            views.Remove(view);
        }
        else
        {
            views.Add(view);
        }

        ApplyAvailability(new ExploreAvailability(views, _unavailableRoutes, _viewOverrides));
    }

    /// <summary>Defers navigation notifications during native policy publication and reports only its final parent selection.</summary>
    /// <param name="previousView">The parent selected before the completed mutation.</param>
    /// <param name="changed">Whether navigation requires synchronization.</param>
    private void NotifyNavigationChanged(string previousView, bool changed)
    {
        if (_policyDepth != 0)
        {
            return;
        }

        if (previousView != _selectedView)
        {
            SelectedViewChanged?.Invoke(this, _selectedView);
        }

        if (changed)
        {
            NavigationSelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Chooses a visible parent when the current one becomes unavailable, without overwriting remembered children.</summary>
    private void SelectAvailableParent()
    {
        if (IsViewAvailable(_selectedView))
        {
            return;
        }

        var fallback = _navigation.FirstOrDefault(pair => IsViewAvailable(pair.Key));
        if (fallback.Key is not null)
        {
            _selectedView = fallback.Key;
        }
    }

    /// <summary>Resolves the remembered child, explicit default or first available route for one parent.</summary>
    /// <param name="view">The known parent identity.</param>
    /// <returns>An available route, or null when none applies.</returns>
    private ExploreRouteRegistration? ResolveRoute(string view)
    {
        if (_selectedRoutes.TryGetValue(view, out var selected) && IsRouteAvailable(_routes[selected]))
        {
            return _routes[selected];
        }

        if (_defaultRoutes.TryGetValue(view, out var fallback) && IsRouteAvailable(_routes[fallback]))
        {
            return _routes[fallback];
        }

        return _routes.Values.FirstOrDefault(route => route.View == view && IsRouteAvailable(route));
    }

    /// <summary>Resolves the current source override or available ordinary route without loading its source.</summary>
    /// <returns>The effective pane and variant, or null for an unavailable or unregistered parent.</returns>
    private ExplorePresentation? ResolvePresentation()
    {
        if (!IsViewAvailable(_selectedView))
        {
            return null;
        }

        return _viewOverrides.TryGetValue(_selectedView, out var presentation)
            ? presentation
            : ResolveRoute(_selectedView)?.Presentation;
    }

    /// <summary>Checks the copied route policy and actual parent availability.</summary>
    /// <param name="route">An existing registered route.</param>
    /// <returns>Whether the route can represent its parent.</returns>
    private bool IsRouteAvailable(ExploreRouteRegistration route)
    {
        return !_unavailableRoutes.Contains(route.Id) && IsViewAvailable(route.View);
    }

    /// <summary>Reads the complete copied parent policy independently of native item setters still being published.</summary>
    /// <param name="view">The known parent identity.</param>
    /// <returns>Whether the complete policy permits this parent.</returns>
    private bool IsViewAvailable(string view)
    {
        return !_unavailableViews.Contains(view);
    }

    /// <summary>Applies only real final presentation changes, allowing callback reentrancy without applying stale later steps.</summary>
    /// <remarks>
    ///     No callback task, source or disposal lifetime is owned here. Failed commands retain unknown state for a later
    ///     retry.
    ///     Reentrant commands are reconciled after the current callback; application callbacks must eventually stop changing
    ///     selection.
    /// </remarks>
    private void ReconcilePresentation()
    {
        _reconcilePending = true;
        if (_reconciling || _policyDepth != 0)
        {
            return;
        }

        _reconciling = true;
        List<Exception> failures = new();
        try
        {
            while (_reconcilePending)
            {
                _reconcilePending = false;
                var presentation = IsHostActive ? ResolvePresentation() : null;
                var target = presentation is null ? null : _panes[presentation.PaneId];
                var failureStart = failures.Count;
                foreach (var pane in _panes.Values)
                {
                    if (!ReferenceEquals(pane, target))
                    {
                        ApplyActivity(pane, false, failures);
                    }

                    if (_reconcilePending)
                    {
                        break;
                    }
                }

                if (_reconcilePending)
                {
                    continue;
                }

                var ready = failures.Count == failureStart;
                if (ready && target is not null && (!target.HasVariant || target.Variant != presentation!.Variant))
                {
                    if (target.Active != false)
                    {
                        ApplyActivity(target, false, failures);
                    }

                    if (_reconcilePending)
                    {
                        continue;
                    }

                    ready = failures.Count == failureStart;
                    try
                    {
                        if (ready)
                        {
                            target.Registration.SelectVariant?.Invoke(presentation!.Variant);
                            target.Variant = presentation!.Variant;
                            target.HasVariant = true;
                        }
                    }
                    catch (Exception exception)
                    {
                        target.HasVariant = false;
                        ready = false;
                        failures.Add(exception);
                    }
                }

                if (_reconcilePending)
                {
                    continue;
                }

                foreach (var pane in _panes.Values)
                {
                    var visibility = ready && ReferenceEquals(pane, target) ? Visibility.Visible : Visibility.Collapsed;
                    if (pane.Content.Visibility != visibility)
                    {
                        pane.Content.Visibility = visibility;
                    }

                    if (_reconcilePending)
                    {
                        break;
                    }
                }

                if (_reconcilePending)
                {
                    continue;
                }

                UpdateVisibility();
                if (_reconcilePending)
                {
                    continue;
                }

                if (target is not null && ready)
                {
                    ApplyActivity(target, true, failures);
                }
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }
        finally
        {
            _reconciling = false;
        }

        _effectivePresentation = null;
        try
        {
            _effectivePresentation = ReadEffectivePresentation();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        NotifyEffectivePresentationChanged(failures);
        if (failures.Count > 0)
        {
            throw new AggregateException("Explore presentation or notification failed.", failures);
        }
    }

    /// <summary>Observes successful activity, applied variants and native visibility without consulting the requested route.</summary>
    /// <returns>The sole established presentation, or null when hidden, uncertain or inconsistent.</returns>
    private ExplorePresentation? ReadEffectivePresentation()
    {
        if (!IsHostActive || _reconcilePending || _workspace.Content is null ||
            _workspace.Visibility != Visibility.Visible)
        {
            return null;
        }

        ExplorePaneState? active = null;
        foreach (var pane in _panes.Values)
        {
            if (pane.Active is null)
            {
                return null;
            }

            if (pane.Active == false)
            {
                if (pane.Content.Visibility != Visibility.Collapsed)
                {
                    return null;
                }

                continue;
            }

            if (active is not null || !pane.HasVariant || pane.Content.Visibility != Visibility.Visible)
            {
                return null;
            }

            active = pane;
        }

        return active is null ? null : new ExplorePresentation(active.Registration.Id, active.Variant);
    }

    /// <summary>Publishes changed settled observations while isolating failures and coalescing observer-driven navigation.</summary>
    /// <param name="failures">Receives subscriber failures and a bounded-dispatch failure without undoing applied pane state.</param>
    private void NotifyEffectivePresentationChanged(List<Exception> failures)
    {
        if (_notifyingPresentation)
        {
            return;
        }

        _notifyingPresentation = true;
        try
        {
            var notifications = 0;
            while (_notifiedPresentation != _effectivePresentation)
            {
                if (notifications++ == MaximumPresentationNotifications)
                {
                    failures.Add(
                        new InvalidOperationException(
                            "Explore presentation observers did not settle within 32 notifications."));
                    break;
                }

                var notified = _effectivePresentation;
                _notifiedPresentation = notified;
                var observers = EffectivePresentationChanged?.GetInvocationList();
                if (observers is null)
                {
                    continue;
                }

                foreach (EventHandler observer in observers)
                {
                    try
                    {
                        observer(this, EventArgs.Empty);
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }

                    if (notified != _effectivePresentation)
                    {
                        break;
                    }
                }
            }
        }
        finally
        {
            _notifyingPresentation = false;
        }
    }

    /// <summary>Attempts one changed activity command and retains unknown state if the application rejects it.</summary>
    /// <param name="pane">The borrowed pane.</param>
    /// <param name="active">Its requested activity.</param>
    /// <param name="failures">Receives callback failures so independent pane deactivations still run.</param>
    private static void ApplyActivity(ExplorePaneState pane, bool active, List<Exception> failures)
    {
        if (pane.Active == active)
        {
            return;
        }

        try
        {
            pane.Registration.SetPresentationActive?.Invoke(active);
            pane.Active = active;
        }
        catch (Exception exception)
        {
            pane.Active = null;
            failures.Add(exception);
        }
    }

    /// <summary>Rejects an unknown parent before a policy or route mutation.</summary>
    /// <param name="view">The requested existing parent identity.</param>
    private void ValidateView(string view)
    {
        if (view is null || !_navigation.ContainsKey(view))
        {
            throw new ArgumentException("Unknown Explore view.", nameof(view));
        }
    }

    /// <summary>Rejects a missing pane before publishing a route or source override.</summary>
    /// <param name="presentation">The requested pane and opaque variant.</param>
    private void ValidatePresentation(ExplorePresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        if (presentation.PaneId is null || !_panes.ContainsKey(presentation.PaneId))
        {
            throw new ArgumentException("Unknown Explore pane.", nameof(presentation));
        }
    }

    /// <summary>Rejects cross-thread use and factory-time mutation before touching retained native state.</summary>
    private void VerifyMutation()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Explore mutations require the owning UI thread.");
        }

        if (_registering)
        {
            throw new InvalidOperationException("Explore factories cannot mutate their registering shell.");
        }
    }

    /// <summary>Toggles parent containers while retaining every content instance in the visual tree.</summary>
    private void UpdateVisibility()
    {
        var available = IsHostActive && IsViewAvailable(_selectedView);
        _workspace.Visibility = _workspace.Content is not null && available ? Visibility.Visible : Visibility.Collapsed;
        _views.Visibility = _workspace.Content is null && IsHostActive ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (id, presenter) in _presenters)
        {
            presenter.Visibility = id == _selectedView && available ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateRouteSelector();
    }

    /// <summary>Mirrors availability and each parent's current route in the in-view selector.</summary>
    private void UpdateRouteSelector()
    {
        _routeSelector.Update(_selectedView, IsHostActive && IsViewAvailable(_selectedView),
            route => IsRouteAvailable(_routes[route]),
            view => _viewOverrides.ContainsKey(view) ? null : ResolveRoute(view)?.Id);
    }

    /// <summary>Selects the route the user picked in the in-view selector, unless it is already presented.</summary>
    /// <param name="routeId">The picked route.</param>
    private void OnInViewRouteSelected(string routeId)
    {
        if (!_routes.TryGetValue(routeId, out var route) || !IsRouteAvailable(route) ||
            _viewOverrides.ContainsKey(route.View) ||
            (route.View == _selectedView && ResolveRoute(route.View)?.Id == routeId))
        {
            return;
        }

        SelectRoute(routeId);
    }
}
