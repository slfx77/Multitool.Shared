// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Presentation.DataTabs;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     The Data tab strip's set rules for <see cref="DataTabHost" />: which tab sets it accepts, and how its items are put
///     in display order without unloading the selected tab's content.
/// </summary>
internal static class DataTabStrip
{
    /// <summary>Creates the strip every row of tabs on an Explore page uses, without tabs.</summary>
    /// <returns>The strip; tabs take <c>ExploreDataTabStyle</c>.</returns>
    public static TabView Create()
    {
        var tabs = new TabView
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            IsAddTabButtonVisible = false,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            TabWidthMode = TabViewWidthMode.SizeToContent,
            CanDragTabs = false,
            CanReorderTabs = false
        };
        tabs.Resources["TabViewHeaderPadding"] = new Thickness(0);
        tabs.Style = (Style)Application.Current.Resources["ExploreDataStripStyle"];
        tabs.Loaded += AlignStrip;
        return tabs;
    }

    // The platform keeps 8 free before the first tab for its edge lines, which this strip doesn't show.
    private static void AlignStrip(object sender, RoutedEventArgs args)
    {
        var pending = new Queue<DependencyObject>([(DependencyObject)sender]);
        while (pending.TryDequeue(out var element))
        {
            if (element is TabViewListView strip)
            {
                strip.Margin = new Thickness(-8, 0, 0, 0);
                return;
            }

            for (var child = 0; child < VisualTreeHelper.GetChildrenCount(element); child++)
            {
                pending.Enqueue(VisualTreeHelper.GetChild(element, child));
            }
        }
    }

    /// <summary>Checks every spec before the strip changes, so a refused set leaves the strip as it was.</summary>
    /// <param name="tabs">The tabs in display order.</param>
    /// <returns>The specs as an array.</returns>
    /// <exception cref="ArgumentNullException">A spec is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A key is not valid or repeated, a caption key or placeholder key is blank, or a content factory is null.
    /// </exception>
    public static DataTabSpec[] Validate(IEnumerable<DataTabSpec> tabs)
    {
        var specs = tabs.ToArray();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var spec in specs)
        {
            ArgumentNullException.ThrowIfNull(spec, nameof(tabs));
            if (!DataTabKeys.IsValidKey(spec.Key))
            {
                throw new ArgumentException("A Data tab key is one or more ASCII letters or digits.", nameof(tabs));
            }

            if (!keys.Add(spec.Key))
            {
                throw new ArgumentException("Two Data tabs share the key '" + spec.Key + "'.", nameof(tabs));
            }

            if (string.IsNullOrWhiteSpace(spec.LabelKey) || spec.Content is null ||
                (spec.PlaceholderKey is not null && string.IsNullOrWhiteSpace(spec.PlaceholderKey)))
            {
                throw new ArgumentException(
                    "The Data tab '" + spec.Key + "' needs a caption key and a content factory, and a placeholder " +
                    "key that is not blank when it has one.", nameof(tabs));
            }
        }

        return specs;
    }

    /// <summary>
    ///     Puts the items in display order. BMT's rule: while the selected item stays, the others are removed and
    ///     inserted around it, so its content is not unloaded; otherwise the strip is rebuilt.
    /// </summary>
    /// <param name="tabs">The strip.</param>
    /// <param name="items">The items to show, in display order.</param>
    public static void Arrange(TabView tabs, IReadOnlyList<TabViewItem> items)
    {
        if (tabs.TabItems.Count == items.Count &&
            items.Select((item, index) => ReferenceEquals(tabs.TabItems[index], item)).All(static same => same))
        {
            return;
        }

        if (tabs.SelectedItem is TabViewItem selected && items.Any(item => ReferenceEquals(item, selected)) &&
            tabs.TabItems.Contains(selected))
        {
            for (var index = tabs.TabItems.Count - 1; index >= 0; index--)
            {
                if (!ReferenceEquals(tabs.TabItems[index], selected))
                {
                    tabs.TabItems.RemoveAt(index);
                }
            }

            for (var index = 0; index < items.Count; index++)
            {
                if (!ReferenceEquals(items[index], selected))
                {
                    tabs.TabItems.Insert(index, items[index]);
                }
            }

            return;
        }

        tabs.TabItems.Clear();
        foreach (var item in items)
        {
            tabs.TabItems.Add(item);
        }
    }
}
