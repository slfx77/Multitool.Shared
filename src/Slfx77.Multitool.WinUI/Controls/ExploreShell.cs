using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>A persistent workspace whose views appear in the application's Explore navigation group.</summary>
/// <remarks>The partial declaration permits C#/WinRT to generate this control's WinRT interface metadata.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ExploreShell : UserControl
{
    private readonly Dictionary<string, NavigationViewItem> _navigation = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<NavigationViewItem> _navigationItems;
    private readonly Dictionary<string, ContentPresenter> _presenters = new(StringComparer.Ordinal);
    private readonly Grid _root = new();
    private readonly ContentPresenter _source = new();
    private readonly Grid _views = new();

    private readonly ContentPresenter _workspace = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };

    private string _selectedView = "data";

    /// <summary>Creates a workspace using the shared localized labels.</summary>
    public ExploreShell() : this(SharedStrings.Create())
    {
    }

    /// <summary>Creates a workspace with an application-supplied catalog.</summary>
    /// <param name="strings">The shared navigation labels.</param>
    public ExploreShell(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(_source);
        foreach (var (id, key, glyph) in new[]
                     { ("data", "Explore.Data", "\uE8A5"), ("maps", "Explore.Maps", "\uE707"), ("assets", "Explore.Assets", "\uE8B7") })
        {
            var item = new NavigationViewItem
            {
                Content = strings.GetString(key), Tag = id, Icon = new FontIcon { Glyph = glyph }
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

        _navigationItems = Array.AsReadOnly(_navigation.Values.ToArray());
        Grid.SetRow(_views, 1);
        _root.Children.Add(_views);
        Grid.SetRow(_workspace, 1);
        _root.Children.Add(_workspace);
        Content = _root;
        UpdateVisibility();
    }

    /// <summary>Persistent view items to mount once under Explore in the application's left navigation.</summary>
    /// <remarks>The host owns global selection and routes these items through <see cref="TrySelectView"/>.</remarks>
    public IReadOnlyList<NavigationViewItem> NavigationItems => _navigationItems;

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

    /// <summary>The navigation item matching the current view, for synchronizing an active Explore host.</summary>
    /// <remarks>Hosts must not change global navigation for background updates while another workspace is active.</remarks>
    public NavigationViewItem SelectedNavigationItem => _navigation[_selectedView];

    /// <summary>Selects an available item belonging to this workspace without handling another tool's navigation.</summary>
    /// <param name="item">The application's newly selected navigation item.</param>
    /// <returns>True when the item belongs to an available Explore view; otherwise false.</returns>
    public bool TrySelectView(object? item)
    {
        if (item is not NavigationViewItem { Tag: string view, Visibility: Visibility.Visible } navigationItem ||
            !_navigation.TryGetValue(view, out var registered) || !ReferenceEquals(navigationItem, registered)) return false;
        SelectedView = view;
        return true;
    }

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
            if (!_presenters.ContainsKey(value)) throw new ArgumentException("Unknown Explore view.", nameof(value));
            if (_selectedView == value) return;
            _selectedView = value;
            UpdateVisibility();
            SelectedViewChanged?.Invoke(this, value);
        }
    }

    /// <summary>Raised after the selected workspace view changes.</summary>
    public event EventHandler<string>? SelectedViewChanged;

    /// <summary>Shows or hides navigation for a capability implemented by the application.</summary>
    /// <param name="view">The invariant view identifier.</param>
    /// <param name="available">Whether the application implements the view.</param>
    public void SetViewAvailable(string view, bool available)
    {
        _navigation[view].Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        if (!available && _selectedView == view)
        {
            var fallback = _navigation.FirstOrDefault(pair => pair.Value.Visibility == Visibility.Visible);
            if (fallback.Key is not null) SelectedView = fallback.Key;
        }
        UpdateVisibility();
    }

    /// <summary>Toggles visibility while retaining every content instance in the visual tree.</summary>
    private void UpdateVisibility()
    {
        var available = _navigation[_selectedView].Visibility == Visibility.Visible;
        _workspace.Visibility = _workspace.Content is not null && available ? Visibility.Visible : Visibility.Collapsed;
        _views.Visibility = _workspace.Content is null ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (id, presenter) in _presenters)
        {
            presenter.Visibility = id == _selectedView && available ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
