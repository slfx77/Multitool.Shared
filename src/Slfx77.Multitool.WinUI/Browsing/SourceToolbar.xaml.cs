using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Hosts native source commands and a retained, copyable source path for an application workspace.</summary>
/// <remarks>
///     The application owns source operations and command state. This control owns only display bindings and native
///     command layout.
/// </remarks>
public sealed partial class SourceToolbar : UserControl
{
    /// <summary>
    ///     Shows the detected game and optional platform below the path. Clear the game while no source is identified.
    ///     The app supplies the actual detection result and retains its separate status and source commands.
    /// </summary>
    public void SetDetection(string? game, string? platform = null)
    {
        var show = !string.IsNullOrWhiteSpace(game);
        DetectedGame.Text = show ? game! : string.Empty;
        DetectedPlatform.Text = show ? platform ?? string.Empty : string.Empty;
        PlatformBadge.Visibility = string.IsNullOrWhiteSpace(DetectedPlatform.Text)
            ? Visibility.Collapsed : Visibility.Visible;
        DetectedLabel.Visibility = Detection.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Preserves an application's automation identities on the existing detection row.</summary>
    /// <param name="gameAutomationId">The game element identity. A blank value uses the standard Explore identity.</param>
    /// <param name="platformAutomationId">The platform element identity. A blank value uses the standard Explore identity.</param>
    public void SetDetectionAutomationIds(string? gameAutomationId = null, string? platformAutomationId = null)
    {
        AutomationProperties.SetAutomationId(DetectedGame,
            string.IsNullOrWhiteSpace(gameAutomationId) ? "Explore.DetectedGame" : gameAutomationId);
        AutomationProperties.SetAutomationId(DetectedPlatform,
            string.IsNullOrWhiteSpace(platformAutomationId) ? "Explore.DetectedPlatform" : platformAutomationId);
    }

    /// <summary>The application's optional record-source selector, source status or other contextual controls.</summary>
    public static readonly DependencyProperty ContextContentProperty = DependencyProperty.Register(
        nameof(ContextContent), typeof(object), typeof(SourceToolbar), new PropertyMetadata(null));

    private LocalizationController? _localization;
    private string _sourcePath = "";
    private StandardSourceCommands? _standardCommands;

    /// <summary>Creates the stock command bar; configure its display owner before adding commands.</summary>
    public SourceToolbar()
    {
        InitializeComponent();
        SetDetectionAutomationIds();
    }

    /// <summary>The retained application-specific context displayed below the source commands.</summary>
    public object? ContextContent
    {
        get => GetValue(ContextContentProperty);
        set => SetValue(ContextContentProperty, value);
    }

    /// <summary>The exact, untranslated path published by the source owner; an empty value displays the localized placeholder.</summary>
    /// <remarks>Setting this property does not open a source or reset any workspace state.</remarks>
    public string SourcePath
    {
        get => _sourcePath;
        set
        {
            _sourcePath = value ?? "";
            SourcePathText.Text = _sourcePath;
            ToolTipService.SetToolTip(SourcePathText, string.IsNullOrEmpty(_sourcePath) ? null : _sourcePath);
        }
    }

    /// <summary>The native primary command collection, including commands temporarily displayed in the overflow menu.</summary>
    public IList<ICommandBarElement> PrimaryCommands => SourceCommands.PrimaryCommands;

    /// <summary>Associates the window's display owner while retaining path text, controls and source operations.</summary>
    /// <param name="localization">The window-owned controller; the caller disposes it after draining window operations.</param>
    /// <param name="emptySourceKey">The application's resource key for an unopened source.</param>
    /// <param name="pathAutomationId">The existing path control's stable automation identity.</param>
    /// <param name="sourceNameKey">
    ///     An optional distinct accessible name; otherwise the unopened-source key identifies the
    ///     field.
    /// </param>
    /// <exception cref="ArgumentNullException">The display owner is null.</exception>
    /// <exception cref="ArgumentException">The resource key or automation identity is blank.</exception>
    /// <exception cref="InvalidOperationException">A different window already owns this toolbar.</exception>
    public void SetLocalization(LocalizationController localization, string emptySourceKey,
        string pathAutomationId = "Explore.SourcePath", string? sourceNameKey = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(emptySourceKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(pathAutomationId);
        if (_localization is not null && !ReferenceEquals(_localization, localization))
        {
            throw new InvalidOperationException("A source toolbar belongs to one window's localization controller.");
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(SourcePathText, pathAutomationId);
        localization.Bind(SourceLabel, TextBlock.TextProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)
                .GetString("Explore.SourceLabel"));
        localization.Bind(DetectedLabel, TextBlock.TextProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)
                .GetString("Explore.DetectedLabel"));
        localization.Bind(SourcePathText, TextBox.PlaceholderTextProperty, emptySourceKey);
        localization.Bind(SourcePathText, AutomationProperties.NameProperty, sourceNameKey ?? emptySourceKey);
    }

    /// <summary>
    ///     Adds BMT's standard source commands: Open, whose flyout holds Open file and Open folder; Reload, disabled
    ///     until a source is open; and Cancel, hidden while idle.
    /// </summary>
    /// <param name="openFile">The application's open-file handler, run by the Open file item.</param>
    /// <param name="openFolder">The application's open-folder handler, run by the Open folder item.</param>
    /// <param name="reload">The application's handler that reopens the current source.</param>
    /// <param name="cancel">The application's handler that cancels the running source operation.</param>
    /// <returns>The retained commands; <see cref="StandardSourceCommands.SetState" /> applies the source state to them.</returns>
    /// <remarks>
    ///     Call this before adding the application's own commands: a primary command added afterwards goes between
    ///     Reload and Cancel, as BMT's Load Order does. Captions use the <c>Source.*</c> keys of the window's catalog,
    ///     which falls back to the Shared catalog, so an application keeps its own wording by defining the same key.
    ///     Automation identities are <c>Explore.Open</c>, <c>Explore.OpenFile</c>, <c>Explore.OpenFolder</c>,
    ///     <c>Explore.Refresh</c> and <c>Explore.Cancel</c>; Open file and Open folder are items of Open's flyout.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     The window's localization owner has not been configured, or the standard commands were already added.
    /// </exception>
    /// <exception cref="ArgumentNullException">A handler is null.</exception>
    public StandardSourceCommands AddStandardCommands(RoutedEventHandler openFile, RoutedEventHandler openFolder,
        RoutedEventHandler reload, RoutedEventHandler cancel)
    {
        var localization = _localization ??
                           throw new InvalidOperationException(
                               "Configure the source toolbar's localization owner first.");
        ArgumentNullException.ThrowIfNull(openFile);
        ArgumentNullException.ThrowIfNull(openFolder);
        ArgumentNullException.ThrowIfNull(reload);
        ArgumentNullException.ThrowIfNull(cancel);
        if (_standardCommands is not null)
        {
            throw new InvalidOperationException("The standard source commands are already on this toolbar.");
        }

        // Both loops follow SourceCommandOrder, so the order its tests pin is the order that ships.
        var commands = new Dictionary<string, AppBarButton>(StringComparer.Ordinal);
        foreach (var id in SourceCommandOrder.StandardIds)
        {
            commands.Add(id, id switch
            {
                SourceCommandOrder.OpenId => AddCommand(SourceCommandOrder.OpenKey, id,
                    new SymbolIcon(Symbol.OpenFile)),
                SourceCommandOrder.ReloadId => AddCommand(SourceCommandOrder.ReloadKey, id,
                    new SymbolIcon(Symbol.Refresh), reload),
                SourceCommandOrder.CancelId => AddCommand(SourceCommandOrder.CancelKey, id,
                    new SymbolIcon(Symbol.Cancel), cancel),
                _ => throw new InvalidOperationException("Unknown standard source command.")
            });
        }

        var items = new Dictionary<string, MenuFlyoutItem>(StringComparer.Ordinal);
        var menu = new MenuFlyout();
        foreach (var id in SourceCommandOrder.OpenMenuIds)
        {
            var item = id switch
            {
                SourceCommandOrder.OpenFileId => CreateOpenItem(localization, SourceCommandOrder.OpenFileKey, id,
                    openFile),
                SourceCommandOrder.OpenFolderId => CreateOpenItem(localization, SourceCommandOrder.OpenFolderKey, id,
                    openFolder),
                _ => throw new InvalidOperationException("Unknown Open menu item.")
            };
            items.Add(id, item);
            menu.Items.Add(item);
        }

        commands[SourceCommandOrder.OpenId].Flyout = menu;
        commands[SourceCommandOrder.ReloadId].IsEnabled = false;
        commands[SourceCommandOrder.CancelId].Visibility = Visibility.Collapsed;
        _standardCommands = new StandardSourceCommands(commands[SourceCommandOrder.OpenId],
            items[SourceCommandOrder.OpenFileId], items[SourceCommandOrder.OpenFolderId],
            commands[SourceCommandOrder.ReloadId], commands[SourceCommandOrder.CancelId]);
        return _standardCommands;
    }

    /// <summary>Adds one localized native command without taking ownership of its source operation.</summary>
    /// <param name="key">The application's existing caption resource key.</param>
    /// <param name="automationId">The application's existing command identity.</param>
    /// <param name="icon">The native icon owned by the returned button.</param>
    /// <param name="handler">The existing click handler, or null when the caller attaches a native flyout.</param>
    /// <param name="secondary">Whether this contextual command always belongs in the overflow menu.</param>
    /// <returns>The retained native button; the caller controls enabled state, visibility, flyout and cancellation behavior.</returns>
    /// <remarks>
    ///     After <see cref="AddStandardCommands" />, a primary command goes before the standard Cancel, which stays last;
    ///     otherwise commands keep the order they were added in.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The window's localization owner has not been configured.</exception>
    /// <exception cref="ArgumentException">The caption key or automation identity is blank.</exception>
    /// <exception cref="ArgumentNullException">The icon is null.</exception>
    public AppBarButton AddCommand(string key, string automationId, IconElement icon,
        RoutedEventHandler? handler = null, bool secondary = false)
    {
        var localization = _localization ??
                           throw new InvalidOperationException(
                               "Configure the source toolbar's localization owner first.");
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(icon);
        var command = new AppBarButton { Icon = icon, Width = 40 };
        command.Loaded += OnCommandLoaded;
        AutomationProperties.SetAutomationId(command, automationId);
        localization.Bind(command, AppBarButton.LabelProperty, key);
        localization.Bind(command, AutomationProperties.NameProperty, key);
        localization.Bind(command, ToolTipService.ToolTipProperty, key);
        if (handler is not null)
        {
            command.Click += handler;
        }

        var commands = secondary ? SourceCommands.SecondaryCommands : SourceCommands.PrimaryCommands;
        var index = secondary
            ? commands.Count
            : SourceCommandOrder.PlaceExtra<ICommandBarElement>(commands, _standardCommands?.Cancel);
        if (index == commands.Count)
        {
            commands.Add(command);
        }
        else
        {
            commands.Insert(index, command);
        }

        return command;
    }

    /// <summary>Creates one item of the Open flyout, captioned from the window's catalog.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="key">The caption key.</param>
    /// <param name="automationId">The item's automation identity.</param>
    /// <param name="handler">The application's handler for the item.</param>
    /// <returns>The retained flyout item.</returns>
    private static MenuFlyoutItem CreateOpenItem(LocalizationController localization, string key,
        string automationId, RoutedEventHandler handler)
    {
        var item = new MenuFlyoutItem();
        AutomationProperties.SetAutomationId(item, automationId);
        localization.Bind(item, MenuFlyoutItem.TextProperty, key);
        item.Click += handler;
        return item;
    }

    /// <summary>Sizes the retained command when the native bar or overflow presenter mounts it.</summary>
    /// <param name="sender">The source command mounted in its current native presenter.</param>
    /// <param name="args">The native loaded notification following placement.</param>
    private static void OnCommandLoaded(object sender, RoutedEventArgs args)
    {
        var command = (AppBarButton)sender;
        // IsInOverflow is computed from native placement, not a notifying stored value.
        command.Width = command.IsInOverflow ? double.NaN : 40;
    }
}
