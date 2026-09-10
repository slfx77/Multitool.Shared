using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>Provides the common AWT-derived window layout around capability-registered application content.</summary>
/// <remarks>The host window owns its sources, localization controller, destination registration and native title-bar integration.</remarks>
public sealed partial class ApplicationShell : UserControl
{
    /// <summary>The application-specific title; branding is separate from translated navigation.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ApplicationShell), new PropertyMetadata("Multitool"));

    /// <summary>The persistent application workspace; normal navigation changes its retained presenters.</summary>
    public static readonly DependencyProperty WorkspaceProperty = DependencyProperty.Register(
        nameof(Workspace), typeof(object), typeof(ApplicationShell), new PropertyMetadata(null));

    /// <summary>Optional domain navigation or help controls hosted beside the application title.</summary>
    public static readonly DependencyProperty TitleActionsProperty = DependencyProperty.Register(
        nameof(TitleActions), typeof(object), typeof(ApplicationShell), new PropertyMetadata(null));

    /// <summary>Creates the shared native navigation, title bar, workspace presenter and collapsed empty status row.</summary>
    public ApplicationShell()
    {
        InitializeComponent();
        var strings = SharedStrings.Create();
        ExploreGroup.Content = strings.GetString("Explore.Title");
        PreferencesItem.Content = strings.GetString("Settings.Title");
        StatusMessage.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnStatusChanged);
        ProgressPanel.RegisterPropertyChangedCallback(VisibilityProperty, OnStatusChanged);
    }

    /// <summary>The branding displayed in the shared title-bar region.</summary>
    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The retained root containing the application's registered views and settings destination.</summary>
    public object? Workspace
    {
        get => GetValue(WorkspaceProperty);
        set => SetValue(WorkspaceProperty, value);
    }

    /// <summary>The application's optional title-bar actions, retained across destination changes.</summary>
    public object? TitleActions
    {
        get => GetValue(TitleActionsProperty);
        set => SetValue(TitleActionsProperty, value);
    }

    /// <summary>The implemented application tools appended after the shared Explore group.</summary>
    public IList<object> ToolItems => MainNavigation.MenuItems;

    /// <summary>The implemented application footer destinations appended beside global settings.</summary>
    public IList<object> FooterItems => MainNavigation.FooterMenuItems;

    /// <summary>The common navigation control; the host registers implemented destination items and selection handling.</summary>
    public NavigationView Navigation => MainNavigation;

    /// <summary>The shared Explore group accepting persistent Data, Maps and Assets items.</summary>
    public NavigationViewItem ExploreNavigationItem => ExploreGroup;

    /// <summary>The common global preferences destination.</summary>
    public NavigationViewItem SettingsNavigationItem => PreferencesItem;

    /// <summary>The native window calls SetTitleBar with this retained draggable region.</summary>
    public FrameworkElement TitleBar => WindowTitleBar;

    /// <summary>The existing status target for raw diagnostics or keyed localization bindings.</summary>
    public TextBlock StatusElement => StatusMessage;

    /// <summary>The common operation progress group, visible while a host publishes progress.</summary>
    public StackPanel ProgressElement => ProgressPanel;

    /// <summary>The current operation's translated description.</summary>
    public TextBlock ProgressLabelElement => ProgressLabel;

    /// <summary>The shared determinate or indeterminate progress display.</summary>
    public ProgressBar ProgressBarElement => OperationProgress;

    /// <summary>Associates the window's display controller without replacing any navigation or workspace objects.</summary>
    /// <param name="localization">The window-owned controller, disposed by the host after draining its work.</param>
    public void BindLocalization(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(this, localization);
        localization.Bind(ExploreGroup, ContentControl.ContentProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Explore.Title"));
        localization.Bind(PreferencesItem, ContentControl.ContentProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Settings.Title"));
    }

    /// <summary>Only allocates the status row's height when it contains a visible message.</summary>
    /// <param name="sender">The existing shared status text control.</param>
    /// <param name="property">The changed text dependency property.</param>
    private void OnStatusChanged(DependencyObject sender, DependencyProperty property)
    {
        StatusMessage.Visibility = string.IsNullOrEmpty(StatusMessage.Text) ? Visibility.Collapsed : Visibility.Visible;
        StatusRow.Visibility = StatusMessage.Visibility == Visibility.Visible || ProgressPanel.Visibility == Visibility.Visible
            ? Visibility.Visible : Visibility.Collapsed;
    }
}
