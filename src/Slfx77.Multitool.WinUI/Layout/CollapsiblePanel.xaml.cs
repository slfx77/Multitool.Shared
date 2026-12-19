using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Owns the shared card, native content slots and accessible collapse strip for a retained side panel.</summary>
/// <remarks>
///     The window retains this control across navigation and disposes it at retirement. Layout state is never
///     persisted.
/// </remarks>
public sealed partial class CollapsiblePanel : UserControl, IDisposable
{
    /// <summary>The optional workflow header replacing the default localized title.</summary>
    public static readonly DependencyProperty HeaderContentProperty = DependencyProperty.Register(
        nameof(HeaderContent), typeof(object), typeof(CollapsiblePanel), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>The retained workflow body; collapse changes visibility without clearing this content.</summary>
    public static readonly DependencyProperty PanelContentProperty = DependencyProperty.Register(
        nameof(PanelContent), typeof(object), typeof(CollapsiblePanel), new PropertyMetadata(null));

    private PanelCollapseController? _controller;
    private bool _disposed;

    /// <summary>Styles both surfaces while preserving the collapsed strip's narrow padding.</summary>
    public Style SurfaceStyle
    {
        get => ExpandedCard.Style;
        set
        {
            ExpandedCard.Style = value;
            CollapsedStrip.Style = value;
        }
    }

    internal void SetAssetInsets(bool tree)
    {
        // The bar of every workspace pane; a tab strip brings its own start inset.
        ExpandedCard.Padding = new Thickness(0);
        PaneHeader.Style = (Style)Application.Current.Resources["WorkspaceBarStyle"];
        TitleText.Margin = new Thickness(12, 0, 12, 0);
        HeaderPresenter.VerticalContentAlignment = VerticalAlignment.Stretch;
        CollapseButton.Style = (Style)Application.Current.Resources["WorkspaceFoldButtonStyle"];
        CollapseButton.MinWidth = 0;
        CollapseButton.Width = 38;
        CollapseButton.Height = double.NaN;
        CollapseButton.VerticalAlignment = VerticalAlignment.Stretch;
        PaneBody.Margin = new Thickness(0, tree ? 6 : 0, 0, 0);
    }

    /// <summary>Draws the pane as a workspace pane: its bar with the plain fold buttons, no card, the content under a gap.</summary>
    /// <remarks>The content brings its own side insets, as a search box at 12 or a list that runs to the edges.</remarks>
    internal void UseWorkspaceFrame()
    {
        SetAssetInsets(false);
        HeaderPresenter.Margin = new Thickness(Workspaces.WorkspaceMetrics.Inset, 0, 0, 0);
        PaneBody.Margin = new Thickness(0, Workspaces.WorkspaceMetrics.Gap, 0, 0);
        CollapsedStrip.Padding = new Thickness(0);
        ExpandButton.Style = (Style)Application.Current.Resources["WorkspaceFoldButtonStyle"];
        ExpandButton.MinWidth = 0;
        ExpandButton.Height = Workspaces.WorkspaceMetrics.BarHeight;
    }

    /// <summary>Puts the pane's own commands behind a button at the end of its title.</summary>
    internal Button SetMenu(FlyoutBase menu)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = "\uE712", FontSize = 14 },
            Flyout = menu,
            Width = 38,
            Style = (Style)Application.Current.Resources["WorkspaceFoldButtonStyle"],
            VerticalAlignment = VerticalAlignment.Stretch
        };
        Grid.SetColumn(button, 1);
        PaneHeader.Children.Add(button);
        return button;
    }

    internal void UseExternalCollapseButton(Button toggle)
    {
        _controller!.ExternalToggle = toggle;
        CollapseButton.Visibility = Visibility.Collapsed;
    }

    /// <summary>Creates the native slots and AWE-derived card without acquiring a layout or source owner.</summary>
    public CollapsiblePanel()
    {
        InitializeComponent();
    }

    /// <summary>The application's optional header controls; a null value displays the panel's localized title.</summary>
    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    /// <summary>The application's existing browser or inspector controls, retained while collapsed.</summary>
    public object? PanelContent
    {
        get => GetValue(PanelContentProperty);
        set => SetValue(PanelContentProperty, value);
    }

    /// <summary>Whether the panel currently displays its collapsed strip in this session.</summary>
    public bool IsCollapsed => _controller?.IsCollapsed ?? false;

    /// <summary>Detaches layout and focus handlers without disposing the application's retained content or localization owner.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_controller is not null)
        {
            _controller.CollapsedChanged -= OnCollapsedChanged;
            _controller.Dispose();
        }

        CollapsedChanged = null;
    }

    /// <summary>Groups the retained workflow and its native disclosure commands for assistive technology.</summary>
    /// <returns>A peer exposing the panel identity while retaining the native child peers.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new CollapsiblePanelAutomationPeer(this);
    }

    /// <summary>Raised after the existing column and controls have changed their collapse state.</summary>
    public event EventHandler? CollapsedChanged;

    /// <summary>Connects one parent column and the owning window's display bindings before native interaction.</summary>
    /// <param name="column">The existing side column; its expanded width and minimum remain owned by this layout.</param>
    /// <param name="splitter">The optional adjacent splitter hidden while collapsed; its gap column remains spacing.</param>
    /// <param name="localization">Borrowed localization owner, disposed by the window after its panels.</param>
    /// <param name="titleKey">The application's resource key identifying this panel.</param>
    /// <param name="automationId">Stable prefix for this panel and its Collapse/Expand actions.</param>
    /// <param name="collapseToRight">Whether collapse points toward the right edge instead of the left.</param>
    /// <param name="stripWidth">Width of the collapsed strip in effective pixels, at least 36 for native focus visuals.</param>
    /// <exception cref="ArgumentNullException">The column or display owner is null.</exception>
    /// <exception cref="ArgumentException">A title key or automation identity is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The strip cannot accommodate its native button.</exception>
    /// <exception cref="InvalidOperationException">The panel already has a layout owner.</exception>
    /// <exception cref="ObjectDisposedException">The panel has been permanently retired.</exception>
    public void Initialize(ColumnDefinition column, UIElement? splitter, LocalizationController localization,
        string titleKey, string automationId, bool collapseToRight = false, double stripWidth = 36)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(titleKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        if (!double.IsFinite(stripWidth) || stripWidth < 36)
        {
            throw new ArgumentOutOfRangeException(nameof(stripWidth));
        }

        if (_controller is not null)
        {
            throw new InvalidOperationException("The panel already has a layout owner.");
        }

        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(this, automationId);
        AutomationProperties.SetAutomationId(CollapseButton, automationId + ".Collapse");
        AutomationProperties.SetAutomationId(ExpandButton, automationId + ".Expand");
        localization.Bind(TitleText, TextBlock.TextProperty, titleKey);
        localization.Bind(this, AutomationProperties.NameProperty, titleKey);
        BindCommand(CollapseButton, "Layout.Panel.Collapse", titleKey, localization);
        BindCommand(ExpandButton, "Layout.Panel.Expand", titleKey, localization);
        CollapseIcon.Glyph = collapseToRight ? "\uE76C" : "\uE76B";
        ExpandIcon.Glyph = collapseToRight ? "\uE76B" : "\uE76C";
        _controller = new PanelCollapseController(column, splitter, ExpandedCard, CollapsedStrip,
            CollapseButton, ExpandButton, stripWidth);
        _controller.CollapsedChanged += OnCollapsedChanged;
    }

    /// <summary>Collapses or restores this panel without replacing its controls or persisting the layout.</summary>
    /// <param name="collapsed">Whether only the accessible strip should remain visible.</param>
    /// <exception cref="InvalidOperationException">The panel has no parent layout yet.</exception>
    /// <exception cref="ObjectDisposedException">The panel has been permanently retired.</exception>
    public void SetCollapsed(bool collapsed)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        (_controller ?? throw new InvalidOperationException("Initialize the panel layout before changing its state."))
            .SetCollapsed(collapsed);
    }

    /// <summary>Shows the title only when the application has not supplied a custom native header.</summary>
    /// <param name="target">The retained panel receiving header content.</param>
    /// <param name="args">The old and new slot values; neither value is disposed here.</param>
    private static void OnHeaderChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var panel = (CollapsiblePanel)target;
        if (panel.TitleText is not null)
        {
            panel.TitleText.Visibility = args.NewValue is null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Forwards actual state transitions after the controller has finished layout and focus changes.</summary>
    /// <param name="sender">The panel's existing layout controller.</param>
    /// <param name="args">The completed state notification.</param>
    private void OnCollapsedChanged(object? sender, EventArgs args)
    {
        CollapsedChanged?.Invoke(this, args);
    }

    /// <summary>Binds a stock button's accessible name and unopened tooltip using shared verbs and the domain title.</summary>
    /// <param name="button">The retained collapse or expand command.</param>
    /// <param name="commandKey">The shared command format resource.</param>
    /// <param name="titleKey">The domain panel-name resource.</param>
    /// <param name="localization">The borrowed display controller.</param>
    private static void BindCommand(Button button, string commandKey, string titleKey,
        LocalizationController localization)
    {
        // Resolve the domain title and shared command again for each display-language update.
        Func<IStringCatalog, string> render = catalog => SharedStrings
            .Create(catalog.Culture, localization.Language.IsPseudoLocalized)
            .Format(commandKey, catalog.GetString(titleKey));
        localization.Bind(button, AutomationProperties.NameProperty, render);
        var tooltip = new ToolTip();
        localization.Bind(tooltip, ContentControl.ContentProperty, render);
        ToolTipService.SetToolTip(button, tooltip);
    }
}
