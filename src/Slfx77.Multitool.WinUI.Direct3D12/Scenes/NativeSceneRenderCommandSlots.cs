// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Where the commands of <see cref="NativeSceneRenderControls" /> lie: the wireframe toggle and Save image in the
///     control's own row with the status line below it, until a host takes Save image (with the status line) or the
///     toggle to place elsewhere. A control whose row a host emptied collapses, so it takes no room.
/// </summary>
/// <remarks>Use on the owning UI thread; the control keeps every element's captions, state and events.</remarks>
internal sealed class NativeSceneRenderCommandSlots
{
    private readonly FrameworkElement _capture;
    private readonly ResponsiveCommandPanel _commands = new();
    private readonly UIElement _owner;
    private readonly FrameworkElement _status;
    private readonly FrameworkElement _toggle;
    private StackPanel? _detachedCapture;

    /// <summary>Lays the commands out in the control's own row, the status line below it.</summary>
    /// <param name="owner">The control, collapsed once a host took both commands.</param>
    /// <param name="toggle">The wireframe toggle.</param>
    /// <param name="capture">The Save image command.</param>
    /// <param name="status">The capture status line.</param>
    internal NativeSceneRenderCommandSlots(UIElement owner, FrameworkElement toggle, FrameworkElement capture,
        FrameworkElement status)
    {
        _owner = owner;
        _toggle = toggle;
        _capture = capture;
        _status = status;
        _commands.Children.Add(toggle);
        _commands.Children.Add(capture);
        Root.Children.Add(_commands);
        Root.Children.Add(status);
    }

    /// <summary>The control's content: its command row and the status line.</summary>
    internal StackPanel Root { get; } = new() { Spacing = 8 };

    /// <summary>Whether the control's row still holds a command; false once a host has taken both.</summary>
    internal bool HoldsCommands => _commands.Children.Count > 0;

    /// <summary>Moves Save image and the status line into a panel of their own; repeated calls return the same panel.</summary>
    /// <returns>The panel.</returns>
    internal FrameworkElement DetachCapture()
    {
        if (_detachedCapture is not null)
        {
            return _detachedCapture;
        }

        _commands.Children.Remove(_capture);
        Root.Children.Remove(_status);
        _capture.HorizontalAlignment = HorizontalAlignment.Stretch;
        _detachedCapture = new StackPanel { Spacing = 8 };
        _detachedCapture.Children.Add(_capture);
        _detachedCapture.Children.Add(_status);
        CollapseWhenEmpty();
        return _detachedCapture;
    }

    /// <summary>Takes the wireframe toggle out of the row; repeated calls return the same element.</summary>
    /// <returns>The toggle.</returns>
    internal FrameworkElement DetachToggle()
    {
        _commands.Children.Remove(_toggle);
        CollapseWhenEmpty();
        return _toggle;
    }

    /// <summary>Hides the control once a host has taken both commands, so that it takes no room in its row.</summary>
    private void CollapseWhenEmpty()
    {
        if (!HoldsCommands)
        {
            _owner.Visibility = Visibility.Collapsed;
        }
    }
}
