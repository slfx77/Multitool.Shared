using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>A persistent three-view workspace that never unloads hidden native preview controls.</summary>
/// <remarks>The partial declaration permits C#/WinRT to generate this control's WinRT interface metadata.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ExploreShell : UserControl
{
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ContentPresenter> _presenters = new(StringComparer.Ordinal);
    private readonly Grid _root = new() { RowSpacing = 8 };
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
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(_source);
        var navigation = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        Grid.SetRow(navigation, 1);
        _root.Children.Add(navigation);
        foreach (var (id, key) in new[]
                     { ("data", "Explore.Data"), ("maps", "Explore.Maps"), ("assets", "Explore.Assets") })
        {
            var button = new Button { Content = strings.GetString(key), Tag = id };
            AutomationProperties.SetAutomationId(button, "Explore." + id);
            button.Click += OnViewClick;
            navigation.Children.Add(button);
            _buttons.Add(id, button);
            var presenter = new ContentPresenter
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch
            };
            _presenters.Add(id, presenter);
            _views.Children.Add(presenter);
        }

        Grid.SetRow(_views, 2);
        _root.Children.Add(_views);
        Grid.SetRow(_workspace, 2);
        _root.Children.Add(_workspace);
        Content = _root;
        UpdateVisibility();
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
            _workspace.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            _views.Visibility = value is null ? Visibility.Visible : Visibility.Collapsed;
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
        _buttons[view].Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        if (!available && _selectedView == view)
        {
            var fallback = _buttons.FirstOrDefault(pair => pair.Value.Visibility == Visibility.Visible);
            if (fallback.Key is not null) SelectedView = fallback.Key;
        }
    }

    /// <summary>Selects the view identified by the activated navigation button.</summary>
    private void OnViewClick(object sender, RoutedEventArgs args)
    {
        SelectedView = (string)((Button)sender).Tag;
    }

    /// <summary>Toggles visibility while retaining every content instance in the visual tree.</summary>
    private void UpdateVisibility()
    {
        foreach (var (id, presenter) in _presenters)
        {
            presenter.Visibility = id == _selectedView ? Visibility.Visible : Visibility.Collapsed;
            _buttons[id].IsEnabled = id != _selectedView;
        }
    }
}
