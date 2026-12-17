// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     An <see cref="AssetTreePane" />'s two commands under the tree, as BMT's asset tree offers them. Open archive is
///     enabled while the selected row's node can be opened. Up one level, the button and Alt+Up in the accelerator scope,
///     goes from the level the gallery lists (else the selected row's) to its parent; at the root of a container opened
///     from a folder, back to that folder; at the root of what was opened, nowhere.
/// </summary>
/// <remarks>
///     Up one level shows while a tree is shown or a way back exists, enabled when it can act. Its tooltip and help text
///     name where it goes; disabled, its help text says why (a disabled button shows no tooltip, so that reaches UI
///     Automation and screen readers only). Both commands are decided again at the moment they act. Use on the UI thread.
/// </remarks>
internal sealed class AssetTreeCommands
{
    private const string OpenArchiveKey = "Browser.Tree.OpenArchive";
    private const string UpKey = "Browser.Up";
    private const string UpToKey = "Browser.UpTo";
    private const string UpAtTopKey = "Browser.UpAtTop";

    private readonly Button _open;
    private readonly TextBlock _openLabel;
    private readonly AssetTreePane _pane;
    private readonly UIElement _paneScope;
    private readonly Button _up;
    private readonly TextBlock _upLabel;
    private KeyboardAccelerator? _accelerator;
    private UIElement? _acceleratorOwner;
    private LocalizationController? _localization;
    private UIElement? _scope;

    /// <summary>Takes the pane's buttons, captions them and installs Alt+Up inside the pane.</summary>
    /// <param name="pane">The pane: its binding, selection and way back, and the events the commands raise.</param>
    /// <param name="open">The Open archive button.</param>
    /// <param name="openLabel">Its trimmed label.</param>
    /// <param name="up">The Up one level button.</param>
    /// <param name="upLabel">Its trimmed label.</param>
    /// <param name="paneScope">The pane's root, Alt+Up's scope until another is set.</param>
    internal AssetTreeCommands(AssetTreePane pane, Button open, TextBlock openLabel, Button up, TextBlock upLabel,
        UIElement paneScope)
    {
        _pane = pane;
        _open = open;
        _openLabel = openLabel;
        _up = up;
        _upLabel = upLabel;
        _paneScope = paneScope;
        BindCaptions();
        InstallAccelerator();
    }

    /// <summary>Where Alt+Up acts; null is the pane itself.</summary>
    internal UIElement? Scope
    {
        get => _scope;
        set
        {
            _scope = value;
            InstallAccelerator();
        }
    }

    /// <summary>Applies a shared caption now, live through the window's controller once one is attached.</summary>
    /// <param name="localization">The window's controller, or null before initialization.</param>
    /// <param name="target">The element.</param>
    /// <param name="property">Its display property.</param>
    /// <param name="render">The caption over the shared catalog of the display culture.</param>
    internal static void BindShared(LocalizationController? localization, DependencyObject target,
        DependencyProperty property, Func<IStringCatalog, string> render)
    {
        if (localization is null)
        {
            target.SetValue(property, render(SharedStrings.Create()));
            return;
        }

        localization.Bind(target, property,
            catalog => render(SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)));
    }

    /// <summary>Shows a raw value, retiring the property's live caption if it has one.</summary>
    /// <param name="localization">The window's controller, or null before initialization.</param>
    /// <param name="target">The element.</param>
    /// <param name="property">Its display property.</param>
    /// <param name="value">The value, or null to clear it.</param>
    internal static void SetDisplay(LocalizationController? localization, DependencyObject target,
        DependencyProperty property, object? value)
    {
        if (localization is null)
        {
            target.SetValue(property, value);
            return;
        }

        localization.SetRaw(target, property, value);
    }

    /// <summary>Captions both buttons live with the window's language.</summary>
    /// <param name="localization">The window's localization owner.</param>
    internal void Initialize(LocalizationController localization)
    {
        _localization = localization;
        BindCaptions();
    }

    /// <summary>
    ///     Enables Open archive for an openable selected row, then shows, enables and describes Up one level for what it
    ///     offers now.
    /// </summary>
    internal void Update()
    {
        _open.IsEnabled = _pane.HasOpenHandler && _pane.CurrentBinding is { } binding &&
                          _pane.SelectedNode is { } node && binding.CanOpen(node);
        _open.Visibility = _pane.HasOpenHandler ? Visibility.Visible : Visibility.Collapsed;
        var choice = CurrentChoice();
        _up.Visibility = choice is null || !_pane.HasUpHandler ? Visibility.Collapsed : Visibility.Visible;
        _up.IsEnabled = choice is { Enabled: true };
        if (choice is { DestinationName: { } place })
        {
            BindShared(_localization, _up, ToolTipService.ToolTipProperty, catalog => catalog.Format(UpToKey, place));
            BindShared(_localization, _up, AutomationProperties.HelpTextProperty,
                catalog => catalog.Format(UpToKey, place));
            return;
        }

        SetDisplay(_localization, _up, ToolTipService.ToolTipProperty, null);
        if (choice is null)
        {
            SetDisplay(_localization, _up, AutomationProperties.HelpTextProperty, null);
            return;
        }

        BindShared(_localization, _up, AutomationProperties.HelpTextProperty, catalog => catalog.GetString(UpAtTopKey));
    }

    /// <summary>Open archive, decided again now: asks the application to open the selected row's container.</summary>
    internal void Open()
    {
        if (_pane.CurrentBinding is { } binding && _pane.SelectedNode is { } node && binding.CanOpen(node))
        {
            _pane.RaiseOpen(node);
        }
    }

    /// <summary>Up one level, decided again now: asks for the level above, or to leave the container.</summary>
    /// <returns>Whether the application acted.</returns>
    internal bool GoUp()
    {
        if (CurrentChoice() is not { Enabled: true } choice)
        {
            return false;
        }

        return _pane.RaiseUp(choice.Destination);
    }

    /// <summary>
    ///     What Up offers now, by the tested rule (<see cref="BrowserTreeUp.Choose{TNode}" />): the bound tree's offer
    ///     from the level shown, or none while no source is bound, and the way back out of the opened container.
    /// </summary>
    /// <returns>The choice, or null to hide the button.</returns>
    private BrowserTreeUpChoice<object>? CurrentChoice()
    {
        return BrowserTreeUp.Choose(_pane.CurrentBinding?.UpOffer(_pane.SelectedNode), _pane.ContainerExitName);
    }

    /// <summary>Applies both buttons' accessible names and labels, then Up one level's tooltip and help text.</summary>
    private void BindCaptions()
    {
        BindShared(_localization, _open, AutomationProperties.NameProperty, catalog => catalog.GetString(OpenArchiveKey));
        BindShared(_localization, _openLabel, TextBlock.TextProperty, catalog => catalog.GetString(OpenArchiveKey));
        BindShared(_localization, _up, AutomationProperties.NameProperty, catalog => catalog.GetString(UpKey));
        BindShared(_localization, _upLabel, TextBlock.TextProperty, catalog => catalog.GetString(UpKey));
        Update();
    }

    /// <summary>
    ///     Moves Alt+Up to the current scope: it belongs to the scope's own accelerators, as BMT's belongs to its columns,
    ///     not to the button, which a hidden pane would otherwise still click.
    /// </summary>
    private void InstallAccelerator()
    {
        if (_accelerator is { } previous && _acceleratorOwner is { } owner)
        {
            previous.Invoked -= OnAcceleratorInvoked;
            owner.KeyboardAccelerators.Remove(previous);
        }

        var scope = _scope ?? _paneScope;
        var accelerator = new KeyboardAccelerator
        {
            Key = VirtualKey.Up,
            Modifiers = VirtualKeyModifiers.Menu,
            ScopeOwner = scope
        };
        accelerator.Invoked += OnAcceleratorInvoked;
        scope.KeyboardAccelerators.Add(accelerator);
        _accelerator = accelerator;
        _acceleratorOwner = scope;
    }

    /// <summary>Alt+Up while focus is inside the scope: Up one level, handled only when the application acted.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation.</param>
    private void OnAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = GoUp();
    }
}
