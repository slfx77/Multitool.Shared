// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Tells whether an element is on screen: in the window's tree, with itself and every ancestor visible.</summary>
/// <remarks>
///     A page stays in the tree while another tab or destination hides one of its ancestors, so being loaded is not
///     enough. The watch follows the element's ancestors' visibility from the moment it is loaded until it is
///     unloaded. Use on the window's UI thread; dispose to stop watching.
/// </remarks>
internal sealed class PresentationWatch : IDisposable
{
    private readonly FrameworkElement _element;
    private readonly List<(UIElement Element, long Token)> _watched = [];

    /// <summary>Starts watching the element, which may not be loaded yet.</summary>
    /// <param name="element">The page.</param>
    internal PresentationWatch(FrameworkElement element)
    {
        _element = element;
        element.Loaded += OnTreeChanged;
        element.Unloaded += OnTreeChanged;
        Follow();
    }

    /// <summary>Whether the element is on screen now.</summary>
    internal bool IsPresented { get; private set; }

    /// <summary>Raised after <see cref="IsPresented" /> changed.</summary>
    internal event EventHandler? Changed;

    /// <summary>Stops watching and reports the element as off screen without raising <see cref="Changed" />.</summary>
    public void Dispose()
    {
        _element.Loaded -= OnTreeChanged;
        _element.Unloaded -= OnTreeChanged;
        Release();
        IsPresented = false;
    }

    // Loaded and Unloaded can arrive out of order after a quick move, so both read the element's state.
    private void OnTreeChanged(object sender, RoutedEventArgs args)
    {
        Follow();
    }

    private void Follow()
    {
        Release();
        if (_element.IsLoaded)
        {
            for (DependencyObject? node = _element; node is not null; node = VisualTreeHelper.GetParent(node))
            {
                if (node is UIElement ancestor)
                {
                    _watched.Add((ancestor,
                        ancestor.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, OnVisibilityChanged)));
                }
            }
        }

        Update();
    }

    private void Release()
    {
        foreach (var (element, token) in _watched)
        {
            element.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
        }

        _watched.Clear();
    }

    private void OnVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        Update();
    }

    private void Update()
    {
        bool presented = _watched.Count > 0 && _watched.TrueForAll(item => item.Element.Visibility == Visibility.Visible);
        if (presented != IsPresented)
        {
            IsPresented = presented;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
