// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Shows a list's opened row again when the list changes its size, until the user scrolls or chooses in it.</summary>
internal sealed class KeepRowInView
{
    private bool _keeps;

    /// <summary>Watches a list.</summary>
    /// <param name="list">The list, which scrolls its own rows.</param>
    /// <param name="show">Brings the open row into view.</param>
    internal KeepRowInView(FrameworkElement list, Action show)
    {
        list.SizeChanged += (_, _) =>
        {
            if (_keeps)
            {
                show();
            }
        };
        list.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => _keeps = false), true);
        list.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => _keeps = false), true);
        list.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, _) => _keeps = false), true);
    }

    /// <summary>Starts with the row just opened.</summary>
    internal void Start() => _keeps = true;
}
