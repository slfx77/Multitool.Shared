using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Attaches shared sorting, synchronized column sizing and cell copying to an existing native table.</summary>
/// <remarks>
///     The host contains a column-header Grid and a ListViewBase, including a nested gallery GridView. The partial
///     declaration supports generated WinRT exposure.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed class FileTableBehavior : DependencyObject
{
    private static readonly ConditionalWeakTable<Grid, TableState> Tables = new();

    /// <summary>Enables shared behavior on the table's existing host.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(FileTableBehavior), new PropertyMetadata(false, IsEnabledChanged));

    /// <summary>Identifies a schema-specific native row whose column widths follow the header.</summary>
    public static readonly DependencyProperty IsRowProperty = DependencyProperty.RegisterAttached(
        "IsRow", typeof(bool), typeof(FileTableBehavior), new PropertyMetadata(false));

    /// <summary>Stores the invariant public-property path activated by a header button.</summary>
    public static readonly DependencyProperty SortPropertyProperty = DependencyProperty.RegisterAttached(
        "SortProperty", typeof(string), typeof(FileTableBehavior), new PropertyMetadata(""));

    /// <summary>Provides the application's optional English catalog for legacy caption-derived display-property matching.</summary>
    public static readonly DependencyProperty EnglishCatalogProperty = DependencyProperty.RegisterAttached(
        "EnglishCatalog", typeof(object), typeof(FileTableBehavior), new PropertyMetadata(null));

    /// <summary>Provides an explicit schema header before mounting, including headers behind collapsed native presenters.</summary>
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.RegisterAttached(
        "Header", typeof(Grid), typeof(FileTableBehavior), new PropertyMetadata(null));

    /// <summary>Provides the retained native item view before mounting; null retains legacy descendant discovery.</summary>
    public static readonly DependencyProperty ItemsViewProperty = DependencyProperty.RegisterAttached(
        "ItemsView", typeof(ListViewBase), typeof(FileTableBehavior), new PropertyMetadata(null));

    /// <summary>Allows requested column fitting to inspect unrealized source rows; defaults to true.</summary>
    public static readonly DependencyProperty MeasuresUnrealizedRowsProperty = DependencyProperty.RegisterAttached(
        "MeasuresUnrealizedRows", typeof(bool), typeof(FileTableBehavior), new PropertyMetadata(true));

    /// <summary>Provides a native hierarchy whose node projection remains owned by TreeView and its application.</summary>
    public static readonly DependencyProperty TreeViewProperty = DependencyProperty.RegisterAttached(
        "TreeView", typeof(TreeView), typeof(FileTableBehavior), new PropertyMetadata(null));

    /// <summary>Creates an attached-behavior declaration without owning a native table.</summary>
    public FileTableBehavior()
    {
    }

    /// <summary>Reads whether shared interactions are enabled.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>The current attached state.</returns>
    public static bool GetIsEnabled(DependencyObject element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    /// <summary>Activates or retires shared interactions without replacing application rows.</summary>
    /// <param name="element">The table host.</param>
    /// <param name="value">Whether interactions are enabled.</param>
    public static void SetIsEnabled(DependencyObject element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    /// <summary>Reads whether a native Grid supplies table row cells.</summary>
    /// <param name="element">The row Grid.</param>
    /// <returns>Its table-row marker.</returns>
    public static bool GetIsRow(DependencyObject element)
    {
        return (bool)element.GetValue(IsRowProperty);
    }

    /// <summary>Marks a row for shared column sizing and cell copying.</summary>
    /// <param name="element">The schema-specific row Grid.</param>
    /// <param name="value">Whether the Grid is a row.</param>
    public static void SetIsRow(DependencyObject element, bool value)
    {
        element.SetValue(IsRowProperty, value);
    }

    /// <summary>Reads a header's invariant public-property path.</summary>
    /// <param name="element">The header button.</param>
    /// <returns>The authored sorting path.</returns>
    public static string GetSortProperty(DependencyObject element)
    {
        return (string)element.GetValue(SortPropertyProperty);
    }

    /// <summary>Associates a header with its existing row-property path.</summary>
    /// <param name="element">The header button.</param>
    /// <param name="value">The invariant sorting path.</param>
    public static void SetSortProperty(DependencyObject element, string value)
    {
        element.SetValue(SortPropertyProperty, value);
    }

    /// <summary>Reads the optional application catalog used only for legacy invariant caption inference.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>The supplied catalog, or null for the mounted owner's default captions.</returns>
    public static IStringCatalog? GetEnglishCatalog(DependencyObject element)
    {
        return element.GetValue(EnglishCatalogProperty) as IStringCatalog;
    }

    /// <summary>Supplies an application catalog before enabling its table; display language still follows the mounted owner.</summary>
    /// <param name="element">The table host.</param>
    /// <param name="value">The English application catalog, or null.</param>
    public static void SetEnglishCatalog(DependencyObject element, IStringCatalog? value)
    {
        element.SetValue(EnglishCatalogProperty, value);
    }

    /// <summary>Reads the explicitly composed schema header.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>The supplied header, or null for descendant discovery.</returns>
    public static Grid? GetHeader(DependencyObject element)
    {
        return element.GetValue(HeaderProperty) as Grid;
    }

    /// <summary>
    ///     Supplies a retained header before the enabled host is mounted; changing it does not restart an already mounted
    ///     owner.
    /// </summary>
    /// <param name="element">The table host.</param>
    /// <param name="value">The schema header, or null for legacy discovery.</param>
    public static void SetHeader(DependencyObject element, Grid? value)
    {
        element.SetValue(HeaderProperty, value);
    }

    /// <summary>Reads the explicitly composed native item view.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>The supplied native view, or null for descendant discovery.</returns>
    public static ListViewBase? GetItemsView(DependencyObject element)
    {
        return element.GetValue(ItemsViewProperty) as ListViewBase;
    }

    /// <summary>Supplies a retained item view before mounting; changing it does not restart an already mounted owner.</summary>
    /// <param name="element">The table host.</param>
    /// <param name="value">The ListView or GridView, or null for legacy discovery.</param>
    public static void SetItemsView(DependencyObject element, ListViewBase? value)
    {
        element.SetValue(ItemsViewProperty, value);
    }

    /// <summary>Reads whether requested column fitting can inspect unrealized source rows.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>True by default; a containing gallery can independently disable source measurement.</returns>
    public static bool GetMeasuresUnrealizedRows(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(MeasuresUnrealizedRowsProperty);
    }

    /// <summary>Limits subsequent column fits to header and realized cells when false, preserving row identity and layout.</summary>
    /// <param name="element">The table host.</param>
    /// <param name="value">Whether unrealized source rows may contribute to a requested fit.</param>
    public static void SetMeasuresUnrealizedRows(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(MeasuresUnrealizedRowsProperty, value);
    }

    /// <summary>Reads the explicitly borrowed native hierarchy, if any.</summary>
    /// <param name="element">The table host.</param>
    /// <returns>The original tree; its root nodes and internal projection are never replaced by this behavior.</returns>
    public static TreeView? GetTreeView(DependencyObject element)
    {
        return element.GetValue(TreeViewProperty) as TreeView;
    }

    /// <summary>Supplies a tree before enabling the host; native indentation is included in column sizing.</summary>
    /// <param name="element">The table host, containing this tree and its schema header.</param>
    /// <param name="value">The original tree, or null to use ordinary list composition.</param>
    /// <remarks>
    ///     SetSource and SetRowFilter are unavailable for a tree. Its owner filters and sorts siblings through
    ///     SetSortRequestedHandler, retaining the tree's own node, expansion and selection identities.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The host is already enabled.</exception>
    public static void SetTreeView(DependencyObject element, TreeView? value)
    {
        if (GetIsEnabled(element))
        {
            throw new InvalidOperationException("Compose the tree before enabling its table.");
        }

        element.SetValue(TreeViewProperty, value);
    }

    /// <summary>Delegates native tree sorting to its owner while retaining shared headers, sizing and copying.</summary>
    /// <param name="host">An enabled table with an explicitly supplied TreeView.</param>
    /// <param name="handler">
    ///     Synchronous presentation-thread callback receiving property and ascending direction;
    ///     return true only after applying the requested sibling order, or null to disable header sorting.
    /// </param>
    /// <param name="currentProperty">The already applied invariant key, or null for no active sort.</param>
    /// <param name="ascending">The already applied direction.</param>
    /// <remarks>Registration does not sort. Rejected requests retain the prior indicator. Disable releases the callback.</remarks>
    /// <exception cref="InvalidOperationException">The host is disabled or has no explicit native tree.</exception>
    public static void SetSortRequestedHandler(Grid host, Func<string, bool, bool>? handler,
        string? currentProperty = null, bool ascending = true)
    {
        if (!Tables.TryGetValue(host, out var state) || GetTreeView(host) is null)
        {
            throw new InvalidOperationException(
                "Enable an explicitly composed tree table before assigning its sort callback.");
        }

        state.SetSortRequestedHandler(handler, currentProperty, ascending);
    }

    /// <summary>Changes only displayed rows; grouping and existing source/export order remain application-owned.</summary>
    /// <param name="host">The enabled table host.</param>
    /// <param name="filter">The parent-row predicate, or null to remove filtering. Children follow accepted parents.</param>
    public static void SetRowFilter(Grid host, Predicate<object?>? filter)
    {
        if (Tables.TryGetValue(host, out var state))
        {
            state.SetRowFilter(filter);
        }
    }

    /// <summary>Replaces the borrowed complete source while retaining the table's sort, filter and column widths.</summary>
    /// <param name="host">An enabled table host whose native view is supplied before mounting.</param>
    /// <param name="source">The original source rows; sorting never mutates their order.</param>
    /// <remarks>
    ///     Before mounting, the source is retained and adopted when the host starts. Once mounted,
    ///     replacement is synchronous. Only an identical surviving row reference can retain native selection.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The host or source is null.</exception>
    /// <exception cref="InvalidOperationException">The table behavior is not enabled.</exception>
    public static void SetSource(Grid host, IList source)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(source);
        if (!Tables.TryGetValue(host, out var state))
        {
            throw new InvalidOperationException("Enable the table behavior before assigning its source.");
        }

        state.SetSource(source);
    }

    /// <summary>Distinguishes native selection notifications caused by a source swap or projection publication.</summary>
    /// <param name="host">The enabled table host.</param>
    /// <returns>True only during shared table updates.</returns>
    public static bool GetIsUpdating(Grid host)
    {
        return Tables.TryGetValue(host, out var state) && state.IsUpdating;
    }

    /// <summary>Assigns the owner's notification for restoring logical selection after shared projection changes.</summary>
    /// <param name="host">An enabled table host.</param>
    /// <param name="handler">
    ///     The presentation-thread callback, or null to release it. It may restore selection but must not
    ///     mutate the source.
    /// </param>
    /// <remarks>
    ///     The callback follows successful source, filter, sort and deferred row updates; it is released on disable.
    ///     It does not run for disposal, failed projection updates or an unmounted source awaiting initial adoption.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The table behavior is not enabled.</exception>
    public static void SetProjectionChangedHandler(Grid host, Action? handler)
    {
        if (!Tables.TryGetValue(host, out var state))
        {
            throw new InvalidOperationException("Enable the table behavior before assigning a projection callback.");
        }

        state.ProjectionChangedHandler = handler;
    }

    /// <summary>Creates or retires one behavior owner after the attached enable flag changes.</summary>
    /// <param name="sender">The native table host.</param>
    /// <param name="args">The committed attached-property change.</param>
    private static void IsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not Grid host)
        {
            return;
        }

        if (args.NewValue is true)
        {
            Tables.GetValue(host, static grid => new TableState(grid)).Enable();
            return;
        }

        if (Tables.TryGetValue(host, out var state))
        {
            state.Dispose();
            Tables.Remove(host);
        }
    }
}
