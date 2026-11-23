using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Exposes one real keyboard target for native rendering without a synthetic input route.</summary>
internal sealed class NativeViewportAutomationPeer : FrameworkElementAutomationPeer
{
    private readonly NativeViewport _viewport;

    /// <summary>Associates the peer with the existing native input control.</summary>
    /// <param name="owner">The actual viewport retained by its source and containing view.</param>
    public NativeViewportAutomationPeer(NativeViewport owner) : base(owner)
    {
        _viewport = owner;
    }

    /// <summary>Reports an invariant native control class for automation discovery.</summary>
    /// <returns>The shared input viewport class name.</returns>
    protected override string GetClassNameCore()
    {
        return nameof(NativeViewport);
    }

    /// <summary>Identifies the focusable rendered-content area beneath its containing scene group.</summary>
    /// <returns>The standard pane role.</returns>
    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Pane;
    }

    /// <summary>Uses the adapter's localized viewport or containing-view name without a second string catalog.</summary>
    /// <returns>The nearest explicit accessible name, or the platform-provided name.</returns>
    protected override string GetNameCore()
    {
        for (DependencyObject? element = _viewport; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            var name = AutomationProperties.GetName(element);
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }
        }

        return base.GetNameCore();
    }

    /// <summary>Reports focusability only for an enabled, mounted and active native input control.</summary>
    /// <returns>Whether the actual viewport currently admits keyboard focus.</returns>
    protected override bool IsKeyboardFocusableCore()
    {
        return _viewport.IsTabStop && _viewport.IsEnabled &&
               _viewport.IsMounted && _viewport.IsPresentationActive && _viewport.Visibility == Visibility.Visible &&
               _viewport.XamlRoot is not null && _viewport.Session is { IsRetired: false };
    }

    /// <summary>Reads the real XAML focus target instead of retaining independent automation focus state.</summary>
    /// <returns>Whether this viewport owns the focused element in its current XAML root.</returns>
    protected override bool HasKeyboardFocusCore()
    {
        return _viewport.XamlRoot is { } root &&
               ReferenceEquals(FocusManager.GetFocusedElement(root), _viewport);
    }

    /// <summary>Moves XAML focus to the real input control without activating a window or fabricating key events.</summary>
    /// <exception cref="InvalidOperationException">The current native viewport cannot receive focus.</exception>
    protected override void SetFocusCore()
    {
        if (!IsKeyboardFocusableCore() || !_viewport.Focus(FocusState.Programmatic))
        {
            throw new InvalidOperationException("The native viewport cannot receive keyboard focus.");
        }
    }
}
