using System.Collections;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns grouped projection subscriptions and exact-reference source membership.</summary>
internal sealed class ThumbnailGalleryGroups
{
    private readonly ThumbnailGallery _gallery;
    private readonly GroupStyle _groupStyle = new() { HidesIfEmpty = false };
    private readonly HashSet<INotifyCollectionChanged> _observedLeaves = new(ReferenceEqualityComparer.Instance);
    private Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>> _groupMembers = new(ReferenceEqualityComparer.Instance);
    private CollectionViewSource? _groupView;
    private IEnumerable<ThumbnailGroup>? _groups;
    private INotifyCollectionChanged? _observedGroups;
    private bool? _flatCurrentItemSynchronization;

    internal ThumbnailGalleryGroups(ThumbnailGallery gallery) => _gallery = gallery;

    internal void Initialize() => _groupStyle.HeaderTemplate = (DataTemplate)_gallery.Resources["GroupHeaderTemplate"];

    internal bool IsGrouped => _groupView is not null;

    internal bool IsCurrentSource =>
        _groupView is not null && ReferenceEquals(_gallery.ItemsView.ItemsSource, _groupView.View);

    internal bool ContainsGroup(ThumbnailGroup group) => _groupMembers.ContainsKey(group);

    /// <summary>Presents existing group and leaf objects through the native grouped view.</summary>
    /// <param name="groups">
    ///     A repeatable UI-thread collection; observable outer and leaf collections retain their exact
    ///     notification identities.
    /// </param>
    /// <remarks>
    ///     The caller owns filtering, expansion and assets. Empty groups keep their headers. Mode changes retain
    ///     this source. Setting the same source is a no-op; replace observable contents to change its projection.
    ///     Native binding or source-enumeration failures propagate; this method does not promise rollback of native callbacks.
    /// </remarks>
    internal void SetGroupedSource(IEnumerable<ThumbnailGroup> groups)
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        ArgumentNullException.ThrowIfNull(groups);
        if (ReferenceEquals(groups, _groups))
        {
            return;
        }

        var members = CollectGroupMembers(groups, null);
        var view = new CollectionViewSource
        {
            IsSourceGrouped = true,
            ItemsPath = new PropertyPath(nameof(ThumbnailGroup.Items))
        };
        view.Source = groups;
        ClearGroupedSource();
        _flatCurrentItemSynchronization = _gallery.ItemsView.IsSynchronizedWithCurrentItem;
        _groups = groups;
        _groupView = view;
        _groupMembers = members;
        _observedGroups = groups as INotifyCollectionChanged;
        if (_observedGroups is not null)
        {
            _observedGroups.CollectionChanged += OnGroupsChanged;
        }

        ObserveGroupLeaves();
        _gallery.ItemsView.IsSynchronizedWithCurrentItem = false;
        _gallery.ItemsView.GroupStyle.Add(_groupStyle);
        _gallery.ItemsView.ItemsSource = view.View;
    }

    /// <summary>Detaches grouped presentation so the caller can reuse the same gallery with a flat source.</summary>
    /// <remarks>Assets and source collections remain caller-owned. An active grouped native source is cleared.</remarks>
    internal void ClearGroupedSource()
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        if (_groupView is null)
        {
            return;
        }

        Detach();
    }

    /// <summary>Forwards only current, enabled group-header activation and leaves native preview selection alone.</summary>
    /// <param name="sender">The native header button whose data context identifies the group.</param>
    /// <param name="args">Keyboard or pointer activation, separate from leaf selection.</param>
    internal void OnGroupHeaderClick(object sender, RoutedEventArgs args)
    {
        if (_gallery.IsDisposed || sender is not FrameworkElement { DataContext: ThumbnailGroup group } ||
            !group.CanExpand || !_groupMembers.ContainsKey(group))
        {
            return;
        }

        _gallery.RaiseGroupExpansionRequested(group);
    }

    /// <summary>Checks committed source membership even if native recycling has not caught up with a replacement.</summary>
    /// <param name="tile">The exact tile identity carried by the activating control.</param>
    /// <returns>
    ///     Whether the current source still contains that exact tile; lazy lists can answer by index lookup. A shared
    ///     table's source holds its rows rather than tiles: the caller has matched the tile to its container's row, and
    ///     the table checks the row's membership itself, so its tiles always pass here.
    /// </returns>
    internal bool ContainsTile(ThumbnailTile tile)
    {
        if (_groupView is not null)
        {
            return _groupMembers.Values.Any(members => members.Contains(tile));
        }

        if (_gallery.TileResolver is not null)
        {
            return true;
        }

        return TableSourceItems.ContainsReference(_gallery.ItemsView.ItemsSource as IEnumerable ?? _gallery.ItemsView.Items, tile);
    }

    /// <summary>Snapshots reference membership for bitmap retirement without replacing group or tile objects.</summary>
    /// <param name="groups">The current repeatable outer projection.</param>
    /// <param name="previous">Membership already maintained by leaf notifications, or null for a new source.</param>
    /// <returns>One reference-identity set per distinct group object.</returns>
    private static Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>> CollectGroupMembers(
        IEnumerable<ThumbnailGroup> groups, Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>>? previous)
    {
        var result = new Dictionary<ThumbnailGroup, HashSet<ThumbnailTile>>(ReferenceEqualityComparer.Instance);
        foreach (var group in groups)
        {
            ArgumentNullException.ThrowIfNull(group);
            if (result.ContainsKey(group))
            {
                continue;
            }

            result.Add(group, previous is not null && previous.TryGetValue(group, out var members)
                ? members
                : new HashSet<ThumbnailTile>(group.Items, ReferenceEqualityComparer.Instance));
        }

        return result;
    }

    /// <summary>Observes each exact leaf collection once, including covariant typed read-only collections.</summary>
    private void ObserveGroupLeaves()
    {
        foreach (var source in _observedLeaves)
        {
            source.CollectionChanged -= OnGroupLeavesChanged;
        }

        _observedLeaves.Clear();
        foreach (var group in _groupMembers.Keys)
        {
            if (group.Items is INotifyCollectionChanged source && _observedLeaves.Add(source))
            {
                source.CollectionChanged += OnGroupLeavesChanged;
            }
        }
    }

    /// <summary>Reconciles group subscriptions and retires only visuals absent from the current projection.</summary>
    /// <param name="sender">The exact observed outer projection.</param>
    /// <param name="args">The committed group collection change.</param>
    private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_gallery.IsDisposed || _groups is null || !ReferenceEquals(sender, _observedGroups))
        {
            return;
        }

        if (args.Action != NotifyCollectionChangedAction.Replace || !_gallery.Viewport.IsPublishing)
        {
            _gallery.Viewport.InvalidatePublicationScrollRestore();
        }

        _groupMembers = CollectGroupMembers(_groups, _groupMembers);
        ObserveGroupLeaves();
        _gallery.ViewOrder.InvalidatePlacements();
        _gallery.Realization.RetireAbsent(ContainsTile);
        _gallery.QueuePreviewFocusRestore();
    }

    /// <summary>Updates only changed leaf memberships, preserving unrelated groups' realized artwork.</summary>
    /// <param name="sender">The exact observed leaf collection, including its original generic runtime type.</param>
    /// <param name="args">The committed leaf collection change.</param>
    private void OnGroupLeavesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_gallery.IsDisposed || sender is not INotifyCollectionChanged source || !_observedLeaves.Contains(source))
        {
            return;
        }

        if (args.Action != NotifyCollectionChangedAction.Replace || !_gallery.Viewport.IsPublishing)
        {
            _gallery.Viewport.InvalidatePublicationScrollRestore();
        }

        var groups = _groupMembers.Keys.ToArray();
        foreach (var group in groups.Where(group => ReferenceEquals(group.Items, sender)))
        {
            _groupMembers[group] = new HashSet<ThumbnailTile>(group.Items, ReferenceEqualityComparer.Instance);
        }

        _gallery.ViewOrder.InvalidatePlacements();
        _gallery.Realization.RetireAbsent(ContainsTile);
        _gallery.QueuePreviewFocusRestore();
    }

    /// <summary>Detaches only the grouping owned by this control and restores the preceding flat selection policy.</summary>
    internal void Detach()
    {
        if (_groupView is null)
        {
            return;
        }

        if (_observedGroups is not null)
        {
            _observedGroups.CollectionChanged -= OnGroupsChanged;
        }

        foreach (var source in _observedLeaves)
        {
            source.CollectionChanged -= OnGroupLeavesChanged;
        }

        _observedLeaves.Clear();
        _observedGroups = null;
        _groups = null;
        _groupMembers.Clear();
        var previous = _groupView;
        _groupView = null;
        // Detach the old current-item view before restoring a caller's default synchronization policy.
        if (ReferenceEquals(_gallery.ItemsView.ItemsSource, previous.View))
        {
            _gallery.ItemsView.ItemsSource = null;
        }

        _gallery.ItemsView.GroupStyle.Remove(_groupStyle);
        _gallery.ItemsView.IsSynchronizedWithCurrentItem = _flatCurrentItemSynchronization;
        previous.Source = null;
    }
}
