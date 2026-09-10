using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>Provides the common AWT-derived window layout around capability-registered application content.</summary>
/// <remarks>The host window owns its sources, localization controller, destination registration and native title-bar integration.</remarks>
public sealed partial class ApplicationShell : UserControl
{
    private ContentPresenter? _titleActionsPresenter;

    /// <summary>The application-specific title; branding is separate from translated navigation.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ApplicationShell), new PropertyMetadata("Multitool"));

    /// <summary>The persistent application workspace; normal navigation changes its retained presenters.</summary>
    public static readonly DependencyProperty WorkspaceProperty = DependencyProperty.Register(
        nameof(Workspace), typeof(object), typeof(ApplicationShell), new PropertyMetadata(null));

    /// <summary>Optional domain navigation or help controls hosted beside the application title.</summary>
    public static readonly DependencyProperty TitleActionsProperty = DependencyProperty.Register(
        nameof(TitleActions), typeof(object), typeof(ApplicationShell), new PropertyMetadata(null, OnTitleActionsChanged));

    /// <summary>Creates the shared native navigation, title bar, workspace presenter and collapsed empty status row.</summary>
    public ApplicationShell()
    {
        InitializeComponent();
        MainNavigation.SelectionChanged += OnNavigationSelectionChanged;
        ApplyTitleActions();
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

    /// <summary>The native TitleBar control passed to SetTitleBar; it owns caption insets and interactive drag regions.</summary>
    public FrameworkElement TitleBar => WindowTitleBar;

    /// <summary>The existing status target for raw diagnostics or keyed localization bindings.</summary>
    public TextBlock StatusElement => StatusMessage;

    /// <summary>The common operation progress group, visible while a host publishes progress.</summary>
    public StackPanel ProgressElement => ProgressPanel;

    /// <summary>The current operation's translated description.</summary>
    public TextBlock ProgressLabelElement => ProgressLabel;

    /// <summary>The shared determinate or indeterminate progress display.</summary>
    public ProgressBar ProgressBarElement => OperationProgress;

    /// <summary>Requests that retained controls dismiss transient UI before a host switches navigation destinations.</summary>
    /// <remarks>
    /// Raised synchronously on the UI thread before consuming windows' navigation handlers.
    /// Subscribers dismiss only their own popups and detach when their control's lifetime ends;
    /// the notification does not stop playback, release sources or replace workspace controls.
    /// </remarks>
    public event EventHandler? DismissTransientUiRequested;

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

    /// <summary>Notifies retained controls before application handlers switch the visible destination.</summary>
    /// <param name="sender">This shell's native navigation control.</param>
    /// <param name="args">The native selection change; applications continue to own its destination routing.</param>
    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        => DismissTransientUiRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Adapts the existing object-valued title actions without creating a second window or remounting the workspace.</summary>
    /// <param name="sender">The shell whose application-supplied title actions changed.</param>
    /// <param name="args">The former and current content values owned by the host.</param>
    private static void OnTitleActionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        => ((ApplicationShell)sender).ApplyTitleActions();

    /// <summary>Retains one presenter for arbitrary host content and leaves an empty native title bar compact.</summary>
    private void ApplyTitleActions()
    {
        if (WindowTitleBar is null) return;
        if (TitleActions is null)
        {
            WindowTitleBar.Content = null;
            if (_titleActionsPresenter is not null) _titleActionsPresenter.Content = null;
            return;
        }

        _titleActionsPresenter ??= new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };
        _titleActionsPresenter.Content = TitleActions;
        WindowTitleBar.Content = _titleActionsPresenter;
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
