using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Wraps retained native section items onto additional rows when their host becomes narrow.</summary>
/// <remarks>
///     Owns one literal native SelectorBar using its stock template and PART_ItemsView in the pinned
///     WinUI 2.3.6 package. Only the existing ItemsView layout and available-width constraint change;
///     item objects, fonts, selection and selection events remain native. The owned Content must not
///     be replaced. A host must accommodate the widest individual
///     item and allow the selector's desired height. The shared native layout measures complete item
///     widths and each row's maximum height, including text scaling; no fixed font or row size is set.
/// </remarks>
[ContentProperty(Name = nameof(Items))]
[GeneratedWinRTExposedType]
public sealed partial class ResponsiveSelectorBar : UserControl
{
    private readonly SelectorBar _selector = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private ItemsView? _itemsView;
    private DependencyObject? _templateRoot;

    /// <summary>Mounts one stock native selector without applying its style to a managed subclass.</summary>
    public ResponsiveSelectorBar()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _selector;
    }

    /// <summary>Gets the owned native selector's original item collection for retained XAML or code-created items.</summary>
    public IList<SelectorBarItem> Items => _selector.Items;

    /// <summary>Gets or updates native selection without creating another selection owner.</summary>
    public SelectorBarItem? SelectedItem
    {
        get => _selector.SelectedItem;
        set => _selector.SelectedItem = value;
    }

    /// <summary>Forwards subscriptions directly to the native selector, preserving its sender and event ordering.</summary>
    public event TypedEventHandler<SelectorBar, SelectorBarSelectionChangedEventArgs> SelectionChanged
    {
        add => _selector.SelectionChanged += value;
        remove => _selector.SelectionChanged -= value;
    }

    /// <summary>Bounds the native Auto-column template before measuring naturally sized, wrapping item rows.</summary>
    /// <param name="availableSize">The parent layout allocation in effective pixels.</param>
    /// <returns>The native selector's desired size, including the height of additional rows.</returns>
    /// <remarks>An unconstrained width keeps the native one-row behavior; finite widths constrain the items host.</remarks>
    /// <exception cref="InvalidOperationException">The native selector's applied template lacks PART_ItemsView.</exception>
    protected override Size MeasureOverride(Size availableSize)
    {
        EnsureItemsLayout();
        var width = double.IsFinite(availableSize.Width) ? Math.Max(0, availableSize.Width) : double.PositiveInfinity;
        if (_itemsView!.MaxWidth != width)
        {
            _itemsView.MaxWidth = width;
        }

        return base.MeasureOverride(availableSize);
    }

    /// <summary>Configures the current native template host and releases stale cached parts after template replacement.</summary>
    /// <exception cref="InvalidOperationException">The native selector's applied template lacks PART_ItemsView.</exception>
    private void EnsureItemsLayout()
    {
        _selector.ApplyTemplate();
        var root = VisualTreeHelper.GetChildrenCount(_selector) > 0 ? VisualTreeHelper.GetChild(_selector, 0) : null;
        if (root is not null && ReferenceEquals(root, _templateRoot) && _itemsView is not null)
        {
            return;
        }

        _templateRoot = null;
        _itemsView = null;
        var host = root is null ? null : FindItemsView(root);
        if (host is null)
        {
            throw new InvalidOperationException(
                "ResponsiveSelectorBar requires the native SelectorBar template's PART_ItemsView (WinUI 2.3.6 contract).");
        }

        host.Layout = new NativeSectionWrapLayout();
        _templateRoot = root;
        _itemsView = host;
    }

    /// <summary>Finds the pinned items host within the currently applied native selector template.</summary>
    /// <param name="parent">The current native template subtree; no elements are created or reparented.</param>
    /// <returns>The existing named ItemsView, or null when the template is incompatible.</returns>
    private static ItemsView? FindItemsView(DependencyObject parent)
    {
        if (parent is ItemsView { Name: "PART_ItemsView" } host)
        {
            return host;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            if (FindItemsView(VisualTreeHelper.GetChild(parent, index)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
