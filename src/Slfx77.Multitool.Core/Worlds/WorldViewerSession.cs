// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Tracks which catalog, entry and view a world viewer shows, the selection it carries between views and the focus
///     waiting for a view to become ready, so asynchronous loads publish only while they are still current.
/// </summary>
/// <remarks>
///     A view is one <see cref="WorldCapabilities" /> flag: <see cref="WorldCapabilities.Map2D" /> or
///     <see cref="WorldCapabilities.Scene3D" />, or <see cref="WorldCapabilities.None" /> before an entry is open. Every
///     new catalog and every opened entry starts a new request; a load captures the request and, after each await, asks
///     <see cref="IsCurrent" /> with the source's current generation, which reproduces the World tab's single-flight,
///     generation-checked loads. The selection is an element identity (shared by an entry's map markers and scene
///     instances), so it survives a view switch unchanged. Use on one thread, normally the UI thread.
/// </remarks>
public sealed class WorldViewerSession
{
    /// <summary>Gets the catalog shown, or null before one is loaded.</summary>
    public WorldCatalog? Catalog { get; private set; }

    /// <summary>Gets the open entry, or null before one is opened.</summary>
    public WorldEntry? Entry { get; private set; }

    /// <summary>Gets the view shown: one flag, or <see cref="WorldCapabilities.None" /> without an entry.</summary>
    public WorldCapabilities View { get; private set; }

    /// <summary>Gets whether both presentations are shown; <see cref="View" /> remains the active one.</summary>
    public bool IsSplitView { get; private set; }

    /// <summary>Gets whether the scene pane is showing its registered cover.</summary>
    public bool IsCoverShown { get; private set; }

    /// <summary>Gets whether a cover choice still needs to be reported when the view's focus settles.</summary>
    public bool HasPendingCoverChange { get; private set; }

    /// <summary>Gets the current request, which every new catalog and every opened entry advances.</summary>
    public long Request { get; private set; }

    /// <summary>Gets the selected element identity, carried between views; null for none.</summary>
    public ulong? SelectedElementId { get; private set; }

    /// <summary>Gets the focus waiting to be applied to <see cref="View" /> once it is ready, or null.</summary>
    public WorldFocusTransfer? PendingFocus { get; private set; }

    /// <summary>Resolves the view an entry opens in.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="requested">A requested view (one flag), or null for the default.</param>
    /// <returns>
    ///     The requested view when the entry offers it; otherwise the map when offered, else the scene, else
    ///     <see cref="WorldCapabilities.None" />.
    /// </returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested view is not exactly one view flag.</exception>
    public static WorldCapabilities ResolveView(WorldEntry entry, WorldCapabilities? requested)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (requested is { } view)
        {
            RequireView(view, nameof(requested));
            if ((entry.Capabilities & view) != 0)
            {
                return view;
            }
        }

        if (entry.HasMap2D)
        {
            return WorldCapabilities.Map2D;
        }

        return entry.HasScene3D ? WorldCapabilities.Scene3D : WorldCapabilities.None;
    }

    /// <summary>Shows a new catalog, or nothing, and forgets the entry, view, selection and pending focus.</summary>
    /// <param name="catalog">The new catalog, or null.</param>
    /// <returns>The new request.</returns>
    public long Reset(WorldCatalog? catalog)
    {
        Catalog = catalog;
        TrySetCover(false);
        Entry = null;
        View = WorldCapabilities.None;
        IsSplitView = false;
        SelectedElementId = null;
        PendingFocus = null;
        return ++Request;
    }

    /// <summary>Opens an entry of the current catalog in its resolved view, forgetting the previous selection and focus.</summary>
    /// <param name="entry">An entry of <see cref="Catalog" /> (the same instance) that offers a view.</param>
    /// <param name="requestedView">A requested view, or null for the default.</param>
    /// <returns>The new request.</returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    /// <exception cref="ArgumentException">The entry is not part of the current catalog or offers no view.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested view is not exactly one view flag.</exception>
    public long BeginEntry(WorldEntry entry, WorldCapabilities? requestedView)
        => BeginEntry(entry, requestedView, coverOffered: false);

    /// <summary>Opens an entry, keeping a shown cover only when the new entry opens in its offered scene.</summary>
    /// <param name="entry">An entry from the open catalog.</param>
    /// <param name="requestedView">One requested view, or null for the default.</param>
    /// <param name="coverOffered">Whether the new entry offers the registered cover.</param>
    /// <returns>The new entry request.</returns>
    public long BeginEntry(WorldEntry entry, WorldCapabilities? requestedView, bool coverOffered)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Catalog is null || !Catalog.TryGetEntry(entry.Id, out var known) || !ReferenceEquals(known, entry))
        {
            throw new ArgumentException("The entry is not part of the current world catalog.", nameof(entry));
        }

        var view = ResolveView(entry, requestedView);
        if (view == WorldCapabilities.None)
        {
            throw new ArgumentException("The entry offers neither a map nor a scene.", nameof(entry));
        }

        Entry = entry;
        View = view;
        if (view != WorldCapabilities.Scene3D || !coverOffered)
        {
            TrySetCover(false);
        }
        IsSplitView = false;
        SelectedElementId = null;
        PendingFocus = null;
        return ++Request;
    }

    /// <summary>Invalidates outstanding loads while keeping the open entry, view, and selection.</summary>
    /// <returns>The request for the refreshed presentations.</returns>
    /// <exception cref="InvalidOperationException">No entry is open.</exception>
    public long BeginRefresh()
    {
        if (Entry is null)
        {
            throw new InvalidOperationException("A world entry must be open before refreshing it.");
        }

        return ++Request;
    }

    /// <summary>Tests whether a load's request is still current for the source as currently loaded.</summary>
    /// <param name="request">The request the load captured.</param>
    /// <param name="sourceGeneration">The source's current generation.</param>
    /// <returns>
    ///     True when no newer catalog or entry was opened and the open entry, else the catalog, belongs to that
    ///     generation.
    /// </returns>
    public bool IsCurrent(long request, long sourceGeneration)
    {
        if (request != Request)
        {
            return false;
        }

        var generation = Entry?.SourceGeneration ?? Catalog?.SourceGeneration;
        return generation == sourceGeneration;
    }

    /// <summary>Tests whether the open entry offers a view.</summary>
    /// <param name="view">One view flag.</param>
    /// <returns>True when an entry is open and offers the view.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The view is not exactly one view flag.</exception>
    public bool CanShow(WorldCapabilities view)
    {
        RequireView(view, nameof(view));
        return Entry is { } entry && (entry.Capabilities & view) != 0;
    }

    /// <summary>Changes the cover flag while retaining the active pane and any pending focus.</summary>
    /// <param name="shown">Whether the scene pane shows its cover.</param>
    /// <returns>False when a shown cover is requested without an entry offering a scene.</returns>
    public bool TrySetCover(bool shown)
    {
        if (shown && Entry is not { HasScene3D: true })
        {
            return false;
        }

        if (IsCoverShown != shown)
        {
            IsCoverShown = shown;
            HasPendingCoverChange = true;
        }

        return true;
    }

    /// <summary>Consumes one coalesced change once the current view's focus has been applied or dropped.</summary>
    /// <returns>True once per settled change, including a superseded change with no net difference.</returns>
    public bool TryTakeSettledCoverChange()
    {
        if (!HasPendingCoverChange || PendingFocus is not null)
        {
            return false;
        }

        HasPendingCoverChange = false;
        return true;
    }

    /// <summary>Changes only the layout, preserving the active pane, request, selection and pending focus.</summary>
    /// <param name="split">Whether both views should be visible.</param>
    /// <returns>False when split is requested without an entry offering both views.</returns>
    public bool TrySetSplitView(bool split)
    {
        if (split && Entry is not { HasMap2D: true, HasScene3D: true })
        {
            return false;
        }

        IsSplitView = split;
        return true;
    }

    /// <summary>Switches the open entry to another view, keeping the selection and recording the focus to apply.</summary>
    /// <param name="view">One view flag the entry offers.</param>
    /// <param name="focus">The focus captured from the view being left, or null.</param>
    /// <returns>
    ///     False when the entry does not offer the view; true otherwise. A focus of another entry is dropped, as is any
    ///     focus still waiting from an earlier switch.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The view is not exactly one view flag.</exception>
    public bool TrySwitch(WorldCapabilities view, WorldFocusTransfer? focus)
    {
        if (!CanShow(view))
        {
            return false;
        }

        View = view;
        PendingFocus = focus is not null && focus.IsFor(Entry!) ? focus : null;
        return true;
    }

    /// <summary>Marks a pending focus as applied.</summary>
    /// <param name="focus">The focus that was applied.</param>
    /// <returns>True when it was the pending focus, which is now cleared; false when a newer focus is waiting.</returns>
    public bool CompleteFocus(WorldFocusTransfer focus)
    {
        if (!ReferenceEquals(focus, PendingFocus))
        {
            return false;
        }

        PendingFocus = null;
        return true;
    }

    /// <summary>Records the selected element identity.</summary>
    /// <param name="elementId">The full identity, or null for no selection.</param>
    /// <returns>True when the selection changed.</returns>
    public bool Select(ulong? elementId)
    {
        if (SelectedElementId == elementId)
        {
            return false;
        }

        SelectedElementId = elementId;
        return true;
    }

    /// <summary>Rejects a value that is not exactly one view flag.</summary>
    /// <param name="view">The value.</param>
    /// <param name="parameter">The public argument name.</param>
    private static void RequireView(WorldCapabilities view, string parameter)
    {
        if (view is not (WorldCapabilities.Map2D or WorldCapabilities.Scene3D))
        {
            throw new ArgumentOutOfRangeException(parameter);
        }
    }
}
