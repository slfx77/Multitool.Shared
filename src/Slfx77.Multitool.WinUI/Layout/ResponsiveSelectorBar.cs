using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Wraps retained native section items onto additional rows when their host becomes narrow.</summary>
/// <remarks>
/// Uses the stock SelectorBar template and its PART_ItemsView in the pinned WinUI 2.3.6 package.
/// Only the existing ItemsView layout and available-width constraint change; item objects, fonts,
/// selection and selection events remain native. A host must accommodate the widest individual
/// item and allow the selector's desired height. The native layout derives its line height from
/// the first item's measured height, including native text scaling; no fixed font or row size is set.
/// </remarks>
[ContentProperty(Name = nameof(Items))]
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ResponsiveSelectorBar : SelectorBar
{
    private ItemsView? _itemsView;
    private double _availableWidth = double.PositiveInfinity;

    /// <summary>Uses the native SelectorBar style while accepting its parent's finite header width.</summary>
    public ResponsiveSelectorBar()
    {
        DefaultStyleKey = typeof(SelectorBar);
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>Configures the stock native items host without replacing its items, template or selection.</summary>
    /// <exception cref="InvalidOperationException">The applied template lacks the required native PART_ItemsView.</exception>
    /// <remarks>Reapplying a compatible template releases the previous host reference and configures the new host.</remarks>
    protected override void OnApplyTemplate()
    {
        _itemsView = null;
        base.OnApplyTemplate();
        _itemsView = GetTemplateChild("PART_ItemsView") as ItemsView ??
            throw new InvalidOperationException(
                "ResponsiveSelectorBar requires the native SelectorBar template's PART_ItemsView (WinUI 2.3.6 contract).");
        _itemsView.Layout = new LinedFlowLayout
        {
            ItemsJustification = LinedFlowLayoutItemsJustification.Start,
            ItemsStretch = LinedFlowLayoutItemsStretch.None
        };
        ConstrainItemsWidth();
    }

    /// <summary>Bounds the native Auto-column template before measuring naturally sized, wrapping item rows.</summary>
    /// <param name="availableSize">The parent layout allocation in effective pixels.</param>
    /// <returns>The native selector's desired size, including the height of additional rows.</returns>
    /// <remarks>An unconstrained width keeps the native one-row behavior; finite widths constrain the items host.</remarks>
    protected override Size MeasureOverride(Size availableSize)
    {
        _availableWidth = availableSize.Width;
        ConstrainItemsWidth();
        return base.MeasureOverride(availableSize);
    }

    /// <summary>Updates only the retained items host's width bound when the measured allocation changes.</summary>
    private void ConstrainItemsWidth()
    {
        if (_itemsView is null) return;
        var width = double.IsFinite(_availableWidth) ? Math.Max(0, _availableWidth) : double.PositiveInfinity;
        if (_itemsView.MaxWidth != width) _itemsView.MaxWidth = width;
    }
}
