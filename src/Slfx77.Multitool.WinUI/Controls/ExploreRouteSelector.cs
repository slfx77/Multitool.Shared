// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>
///     The in-view route selector of an <see cref="ExploreShell" />: one strip of tabs per parent, drawn like the Data tabs, holding that
///     parent's in-view routes, shown under the source header while its parent is presented and offers more than one.
/// </summary>
/// <remarks>
///     The shell owns routes, availability and selection; this collaborator applies the in-view registration rules,
///     mirrors the shell's state and reports the user's pick. Each item keeps its route's caption key and automation
///     identity; each bar is named after its parent. Use on the shell's UI thread.
/// </remarks>
internal sealed class ExploreRouteSelector
{
    private readonly Dictionary<string, TabView> _bars = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TabViewItem> _items = new(StringComparer.Ordinal);
    private readonly Grid _row = new() { Visibility = Visibility.Collapsed };
    private readonly Action<string> _select;
    private bool _publishing;

    /// <summary>Creates the empty, collapsed selector row.</summary>
    /// <param name="select">Selects a route the user picked; the shell validates it.</param>
    internal ExploreRouteSelector(Action<string> select)
    {
        _select = select;
    }

    /// <summary>The row placed under the source header.</summary>
    internal FrameworkElement Element => _row;

    /// <summary>
    ///     Applies the in-view rules before the shell registers a route: an in-view route needs a caption key and an
    ///     automation identity, and a parent's captioned routes are either all child items or all in-view choices.
    /// </summary>
    /// <param name="registration">The route; the shell checks its identity, parent, pane and default.</param>
    /// <param name="parentHasChildItems">Whether the route's parent already has child navigation items.</param>
    /// <exception cref="ArgumentException">The route breaks either rule.</exception>
    internal void Validate(ExploreRouteRegistration registration, bool parentHasChildItems)
    {
        if (registration.InView && (registration.LabelKey is null || registration.AutomationId is null))
        {
            throw new ArgumentException("An in-view Explore route needs a caption key and an automation identity.",
                nameof(registration));
        }

        if (registration.LabelKey is not null &&
            (registration.InView ? parentHasChildItems : _bars.ContainsKey(registration.View)))
        {
            throw new ArgumentException(
                "An Explore parent's captioned routes are either child items or in-view choices.",
                nameof(registration));
        }
    }

    /// <summary>Whether an in-view item already uses an automation identity.</summary>
    /// <param name="automationId">The identity to test.</param>
    /// <returns>True when an item has it.</returns>
    internal bool HasAutomationId(string automationId)
    {
        return _items.Values.Any(item => AutomationProperties.GetAutomationId(item) == automationId);
    }

    /// <summary>Adds a validated in-view route's captioned item to its parent's selector.</summary>
    /// <param name="route">The route, with its caption key and automation identity checked by the shell.</param>
    /// <param name="localization">The window's localization owner, borrowed for the caption.</param>
    internal void Add(ExploreRouteRegistration route, LocalizationController localization)
    {
        if (!_bars.TryGetValue(route.View, out var bar))
        {
            bar = DataTabStrip.Create();
            bar.Visibility = Visibility.Collapsed;
            AutomationProperties.SetAutomationId(bar, "Explore." + route.View + ".Routes");
            localization.Bind(bar, AutomationProperties.NameProperty, ParentCaptionKey(route.View));
            bar.SelectionChanged += OnSelectionChanged;
            _row.Children.Add(bar);
            _bars.Add(route.View, bar);
        }

        var item = new TabViewItem
        {
            IsClosable = false,
            Tag = route.Id,
            Style = (Style)Application.Current.Resources["ExploreDataTabStyle"]
        };
        localization.Bind(item, TabViewItem.HeaderProperty, route.LabelKey!);
        localization.Bind(item, AutomationProperties.NameProperty, route.LabelKey!);
        AutomationProperties.SetAutomationId(item, route.AutomationId);
        bar.TabItems.Add(item);
        _items.Add(route.Id, item);
    }

    /// <summary>Mirrors the shell's state: item availability, each parent's current route, and which bar shows.</summary>
    /// <param name="selectedView">The selected parent.</param>
    /// <param name="presented">Whether the shell presents the selected parent now (host active and parent available).</param>
    /// <param name="isAvailable">Whether a route is available under the current source policy.</param>
    /// <param name="currentRoute">A parent's current route, or null while a source override or nothing applies.</param>
    internal void Update(string selectedView, bool presented, Func<string, bool> isAvailable,
        Func<string, string?> currentRoute)
    {
        if (_bars.Count == 0)
        {
            return;
        }

        _publishing = true;
        try
        {
            var anyShown = false;
            foreach (var (view, bar) in _bars)
            {
                var route = currentRoute(view);
                var available = 0;
                TabViewItem? current = null;
                foreach (var item in bar.TabItems.Cast<TabViewItem>())
                {
                    var id = (string)item.Tag;
                    var visible = isAvailable(id);
                    if (visible)
                    {
                        available++;
                    }

                    var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                    if (item.Visibility != visibility)
                    {
                        item.Visibility = visibility;
                    }

                    if (visible && string.Equals(id, route, StringComparison.Ordinal))
                    {
                        current = item;
                    }
                }

                if (!ReferenceEquals(bar.SelectedItem, current))
                {
                    bar.SelectedItem = current;
                }

                var shown = presented && route is not null && available > 1 &&
                            string.Equals(view, selectedView, StringComparison.Ordinal);
                bar.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
                anyShown |= shown;
            }

            _row.Visibility = anyShown ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _publishing = false;
        }
    }

    /// <summary>
    ///     Reports the user's pick; selections the shell itself publishes and any change on a hidden bar are ignored.
    /// </summary>
    /// <param name="sender">The parent's selector.</param>
    /// <param name="args">The native change.</param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_publishing || sender is not TabView { Visibility: Visibility.Visible, SelectedItem: TabViewItem { Tag: string route } })
        {
            return;
        }

        _select(route);
    }

    /// <summary>The caption key of a parent's navigation item, which names its selector for screen readers.</summary>
    /// <param name="view">The parent identity the shell validated.</param>
    /// <returns>The Shared caption key the shell shows on the parent.</returns>
    /// <exception cref="ArgumentException">The parent is not one of the shell's three views.</exception>
    private static string ParentCaptionKey(string view)
    {
        return view switch
        {
            "data" => "Explore.Data",
            "maps" => "Explore.Maps",
            "assets" => "Explore.Assets",
            _ => throw new ArgumentException("Unknown Explore view.", nameof(view))
        };
    }
}
