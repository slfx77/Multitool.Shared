// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The Overlays button at the end of a scene preview's command row: one menu item per overlay strip.</summary>
/// <remarks>
///     The button lies in the command row above the viewport, in the app's theme, and not over the render unless the
///     host moved the preview's commands onto the picture (<see cref="NativeScenePreview.MoveCommandsOntoPicture" />):
///     it then lies over the viewport's top right corner, after the wireframe toggle and below the Statistics strip.
///     The preview hides it with the camera and render controls in map mode. Each item reports a change of its
///     checked state, however it was made (a click, the keyboard or the automation Toggle pattern), with the other
///     strip unchanged; <see cref="SetChecked" /> follows the preview's state without reporting. Use on the owning UI
///     thread.
/// </remarks>
internal sealed class NativeSceneOverlayOptions
{
    private readonly Action<SceneOverlayVisibility> _requested;
    private bool _syncing;

    /// <summary>Creates the button and its menu with both strips checked.</summary>
    /// <param name="requested">Receives the state an item change asks for.</param>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    internal NativeSceneOverlayOptions(Action<SceneOverlayVisibility> requested)
    {
        ArgumentNullException.ThrowIfNull(requested);
        _requested = requested;
        var menu = new MenuFlyout();
        menu.Items.Add(StatisticsItem);
        menu.Items.Add(ControlsHelpItem);
        Button.Flyout = menu;
        StatisticsItem.RegisterPropertyChangedCallback(ToggleMenuFlyoutItem.IsCheckedProperty, OnItemChecked);
        ControlsHelpItem.RegisterPropertyChangedCallback(ToggleMenuFlyoutItem.IsCheckedProperty, OnItemChecked);
        Localize(null);
    }

    /// <summary>Gets the Overlays button.</summary>
    internal DropDownButton Button { get; } = new() { MinWidth = 0 };

    /// <summary>Gets the item that shows or hides the Statistics strip.</summary>
    internal ToggleMenuFlyoutItem StatisticsItem { get; } = new() { IsChecked = true };

    /// <summary>Gets the item that shows or hides the controls help strip.</summary>
    internal ToggleMenuFlyoutItem ControlsHelpItem { get; } = new() { IsChecked = true };

    /// <summary>Checks the items as the strips are shown, without reporting a request.</summary>
    /// <param name="visibility">The preview's state.</param>
    internal void SetChecked(SceneOverlayVisibility visibility)
    {
        _syncing = true;
        try
        {
            StatisticsItem.IsChecked = visibility.ShowStatistics;
            ControlsHelpItem.IsChecked = visibility.ShowControlsHelp;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Shows the captions, names and help text in the window's display language.</summary>
    /// <param name="localization">The window's language owner, or null for the shared English text.</param>
    internal void Localize(LocalizationController? localization)
    {
        NativeSceneOverlayStage.Display(localization, Button, ContentControl.ContentProperty, "SceneOverlay.Options");
        NativeSceneOverlayStage.Display(localization, Button, AutomationProperties.NameProperty,
            "SceneOverlay.Options");
        NativeSceneOverlayStage.Display(localization, Button, AutomationProperties.HelpTextProperty,
            "SceneOverlay.OptionsHelp");
        NativeSceneOverlayStage.Display(localization, Button, ToolTipService.ToolTipProperty,
            "SceneOverlay.OptionsHelp");
        NativeSceneOverlayStage.Display(localization, StatisticsItem, MenuFlyoutItem.TextProperty,
            "SceneOverlay.ShowStatistics");
        NativeSceneOverlayStage.Display(localization, ControlsHelpItem, MenuFlyoutItem.TextProperty,
            "SceneOverlay.ShowControlsHelp");
    }

    /// <summary>
    ///     Sets the button's caption, name, help text and tooltip and both items' text raw at their current values
    ///     through a language owner, so the retiring owner rewrites none of them again.
    /// </summary>
    /// <param name="owner">The owner the texts were bound through.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    internal void Release(LocalizationController owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.SetRaw(Button, ContentControl.ContentProperty, Button.Content);
        owner.SetRaw(Button, AutomationProperties.NameProperty, AutomationProperties.GetName(Button));
        owner.SetRaw(Button, AutomationProperties.HelpTextProperty, AutomationProperties.GetHelpText(Button));
        owner.SetRaw(Button, ToolTipService.ToolTipProperty, ToolTipService.GetToolTip(Button));
        owner.SetRaw(StatisticsItem, MenuFlyoutItem.TextProperty, StatisticsItem.Text);
        owner.SetRaw(ControlsHelpItem, MenuFlyoutItem.TextProperty, ControlsHelpItem.Text);
    }

    /// <summary>Reports the state an item change asks for, unless the preview is syncing the items.</summary>
    /// <param name="sender">The item.</param>
    /// <param name="property">The checked-state property.</param>
    private void OnItemChecked(DependencyObject sender, DependencyProperty property)
    {
        if (_syncing)
        {
            return;
        }

        _requested(new SceneOverlayVisibility(StatisticsItem.IsChecked, ControlsHelpItem.IsChecked));
    }
}
