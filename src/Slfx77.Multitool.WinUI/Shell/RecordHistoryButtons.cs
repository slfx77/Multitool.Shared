// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Windows.Foundation;
using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Navigation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>
///     BMT's title-bar Back and Forward buttons over a record document's history: collapsed until the owner holds record
///     navigation, enabled from its history, with Alt+Left and Alt+Right.
/// </summary>
/// <remarks>
///     The look is BMT's (32 by 28, transparent, glyphs E72B and E72A at 16). The owner is read whenever it reports a
///     change; a click or an accelerator reaches it only while it holds record navigation, as BMT routes its buttons
///     only to the presented record pane. Given a scope element, the accelerators answer only while focus is inside
///     it, as BMT handles the keys in its record tab. Use on the window's UI thread.
/// </remarks>
internal sealed class RecordHistoryButtons
{
    private readonly Button _back;
    private readonly Button _forward;
    private readonly Action _layoutChanged;
    private readonly IRecordHistoryOwner _owner;

    /// <summary>Creates the disabled buttons in the owner's current state and starts following the owner.</summary>
    /// <param name="owner">The record document whose history the buttons operate.</param>
    /// <param name="acceleratorScope">
    ///     The element focus must be inside for Alt+Left and Alt+Right, or null for the whole window.
    /// </param>
    /// <param name="layoutChanged">Realigns the title bar after a later change shows or hides the buttons.</param>
    /// <remarks>
    ///     The constructor does not call <paramref name="layoutChanged" />: the shell realigns once the buttons are in
    ///     its title row.
    /// </remarks>
    internal RecordHistoryButtons(IRecordHistoryOwner owner, UIElement? acceleratorScope, Action layoutChanged)
    {
        _owner = owner;
        _layoutChanged = layoutChanged;
        _back = CreateButton("\uE72B", "Application.Back", VirtualKey.Left, default, acceleratorScope,
            OnBackInvoked);
        _forward = CreateButton("\uE72A", "Application.Forward", VirtualKey.Right, new Thickness(2, 0, 0, 0),
            acceleratorScope, OnForwardInvoked);
        _back.Click += OnBackClick;
        _forward.Click += OnForwardClick;
        Panel = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(Panel, "Application.RecordHistory");
        Panel.Children.Add(_back);
        Panel.Children.Add(_forward);
        ApplyCaptions(SharedStrings.Create());
        _owner.HistoryChanged += OnHistoryChanged;
        _ = Apply();
    }

    /// <summary>The two buttons, placed before the application's title actions.</summary>
    internal StackPanel Panel { get; }

    /// <summary>Whether the buttons are on screen, because the owner holds record navigation.</summary>
    internal bool IsShown => Panel.Visibility == Visibility.Visible;

    /// <summary>Binds the names, tooltips and help texts to the window's language.</summary>
    /// <param name="localization">The window's localization owner.</param>
    internal void BindLocalization(LocalizationController localization)
    {
        Bind(localization, _back, "Shell.Back", "Shell.BackToolTip", "Shell.BackHelp");
        Bind(localization, _forward, "Shell.Forward", "Shell.ForwardToolTip", "Shell.ForwardHelp");
    }

    /// <summary>
    ///     Shows the buttons only while the owner holds record navigation and enables them from its history, as BMT's
    ///     window does when the presented pane changes and when the record document reports its history.
    /// </summary>
    /// <returns>Whether the buttons were shown or hidden, so the title bar needs realigning.</returns>
    private bool Apply()
    {
        var owns = _owner.OwnsRecordNavigation;
        var visibility = owns ? Visibility.Visible : Visibility.Collapsed;
        var changed = Panel.Visibility != visibility;
        Panel.Visibility = visibility;
        _back.IsEnabled = owns && _owner.CanGoBack;
        _forward.IsEnabled = owns && _owner.CanGoForward;
        return changed;
    }

    /// <summary>Follows a history or ownership change and realigns the title bar when the buttons show or hide.</summary>
    /// <param name="sender">The owner.</param>
    /// <param name="args">The notification.</param>
    private void OnHistoryChanged(object? sender, EventArgs args)
    {
        if (Apply())
        {
            _layoutChanged();
        }
    }

    /// <summary>Routes Back to the owner only while it holds record navigation.</summary>
    /// <param name="sender">The Back button.</param>
    /// <param name="args">The click.</param>
    private void OnBackClick(object sender, RoutedEventArgs args)
    {
        if (_owner.OwnsRecordNavigation)
        {
            _owner.GoBack();
        }
    }

    /// <summary>Routes Forward to the owner only while it holds record navigation.</summary>
    /// <param name="sender">The Forward button.</param>
    /// <param name="args">The click.</param>
    private void OnForwardClick(object sender, RoutedEventArgs args)
    {
        if (_owner.OwnsRecordNavigation)
        {
            _owner.GoForward();
        }
    }

    /// <summary>Alt+Left: Back while the owner holds record navigation.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation, handled when it reaches the owner.</param>
    private void OnBackInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_owner.OwnsRecordNavigation)
        {
            _owner.GoBack();
            args.Handled = true;
        }
    }

    /// <summary>Alt+Right: Forward while the owner holds record navigation.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation, handled when it reaches the owner.</param>
    private void OnForwardInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_owner.OwnsRecordNavigation)
        {
            _owner.GoForward();
            args.Handled = true;
        }
    }

    /// <summary>Sets the static captions used until the window binds its language.</summary>
    /// <param name="strings">The Shared catalog.</param>
    private void ApplyCaptions(IStringCatalog strings)
    {
        Caption(_back, strings.GetString("Shell.Back"), strings.GetString("Shell.BackToolTip"),
            strings.GetString("Shell.BackHelp"));
        Caption(_forward, strings.GetString("Shell.Forward"), strings.GetString("Shell.ForwardToolTip"),
            strings.GetString("Shell.ForwardHelp"));
    }

    /// <summary>Builds one button as BMT declares it, with its Alt accelerator.</summary>
    /// <param name="glyph">The Segoe Fluent glyph.</param>
    /// <param name="automationId">The button's automation identity.</param>
    /// <param name="key">The arrow key pressed with Alt.</param>
    /// <param name="margin">The button's margin.</param>
    /// <param name="scope">The element focus must be inside for the accelerator, or null for the window.</param>
    /// <param name="invoked">The accelerator's handler.</param>
    /// <returns>The disabled button.</returns>
    private static Button CreateButton(string glyph, string automationId, VirtualKey key, Thickness margin,
        UIElement? scope, TypedEventHandler<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs> invoked)
    {
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var button = new Button
        {
            Width = 32,
            Height = 28,
            Padding = new Thickness(0),
            Margin = margin,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
            Background = transparent,
            BorderBrush = transparent,
            Content = new FontIcon { Glyph = glyph, FontSize = 16 },
            KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden
        };
        AutomationProperties.SetAutomationId(button, automationId);
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = VirtualKeyModifiers.Menu, ScopeOwner = scope };
        accelerator.Invoked += invoked;
        button.KeyboardAccelerators.Add(accelerator);
        return button;
    }

    /// <summary>Sets one button's name, tooltip and help text.</summary>
    /// <param name="button">The button.</param>
    /// <param name="name">The accessible name.</param>
    /// <param name="toolTip">The tooltip, naming the shortcut.</param>
    /// <param name="help">The help text, naming the shortcut.</param>
    private static void Caption(Button button, string name, string toolTip, string help)
    {
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetHelpText(button, help);
        ToolTipService.SetToolTip(button, toolTip);
    }

    /// <summary>Binds one button's name, tooltip and help text to the Shared catalog in the window's language.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="button">The button.</param>
    /// <param name="nameKey">The accessible name's key.</param>
    /// <param name="toolTipKey">The tooltip's key.</param>
    /// <param name="helpKey">The help text's key.</param>
    private static void Bind(LocalizationController localization, Button button, string nameKey, string toolTipKey,
        string helpKey)
    {
        localization.Bind(button, AutomationProperties.NameProperty, SharedText(localization, nameKey));
        localization.Bind(button, ToolTipService.ToolTipProperty, SharedText(localization, toolTipKey));
        localization.Bind(button, AutomationProperties.HelpTextProperty, SharedText(localization, helpKey));
    }

    /// <summary>Renders a Shared key in the window's culture, as the shell's own captions are.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="key">The Shared key.</param>
    /// <returns>The renderer.</returns>
    private static Func<IStringCatalog, string> SharedText(LocalizationController localization, string key)
    {
        return catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)
            .GetString(key);
    }
}
