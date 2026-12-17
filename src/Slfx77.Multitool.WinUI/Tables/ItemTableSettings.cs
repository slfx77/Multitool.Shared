// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Diagnostics.CodeAnalysis;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Settings;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     One table's kept views across its bindings, in the application's workflow store: per settings key, the stored
///     view read once off the UI thread, the user's changes on top of it, and the writes of each changed setting. A new
///     binding of a key the table has read starts from that view at once, so a new source keeps the user's sort, widths
///     and hidden columns without waiting for the store. Without a store the user's changes are kept in memory for the
///     table's life, as BMT keeps its Details widths per tab, and nothing is written.
/// </summary>
/// <remarks>
///     <para>
///         Writes follow BMT's preference writer (LatestValueWriter): they run one after another off the UI thread, in
///         the order the user made the changes; a value equal to the last one queued for its setting is not written
///         again; and a failed write lets the same value be written again. A column width is written once a drag has
///         settled, half a second after its last change, as the asset browser's pane widths are; the sort and hidden
///         columns are written at once. A change made before the stored view has been read waits for the read and is
///         then applied on top of the stored view, so the user's change wins and nothing stored is lost.
///     </para>
///     <para>
///         Read and write failures go to the failure callback, which must not throw. A failed read is tried again by the
///         next binding of its key. Construct, change and dispose on the table's UI thread.
///     </para>
/// </remarks>
internal sealed class ItemTableSettings : IDisposable
{
    private static readonly TimeSpan WidthSaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Action<Exception> _failed;
    private readonly Dictionary<string, string?> _queued = new(StringComparer.Ordinal);
    private readonly DispatcherQueueTimer _timer;
    private readonly Dictionary<string, string?> _waiting = new(StringComparer.Ordinal);
    private bool _disposed;
    private WorkflowSettingsStore? _store;
    private Task _tail = Task.CompletedTask;

    /// <summary>Creates the kept views of one table, with no store yet.</summary>
    /// <param name="queue">The table's UI thread, which runs the width timer.</param>
    /// <param name="failed">Told of each read or write failure on the UI thread; must not throw.</param>
    internal ItemTableSettings(DispatcherQueue queue, Action<Exception> failed)
    {
        _failed = failed;
        _timer = queue.CreateTimer();
        _timer.Interval = WidthSaveDelay;
        _timer.IsRepeating = false;
        _timer.Tick += Timer_Tick;
    }

    /// <summary>
    ///     The application's workflow store, or null to keep the user's changes only for the table's life. Replacing it
    ///     writes what is waiting to the previous store and forgets every view read or kept so far.
    /// </summary>
    internal WorkflowSettingsStore? Store
    {
        get => _store;
        set
        {
            if (ReferenceEquals(_store, value) || _disposed)
            {
                return;
            }

            Flush();
            _entries.Clear();
            _queued.Clear();
            _store = value;
        }
    }

    /// <summary>The view of a key when it has been read, with the user's changes on top.</summary>
    /// <param name="key">A table settings key.</param>
    /// <param name="view">The view, or null.</param>
    /// <returns>Whether the view is known.</returns>
    internal bool TryGetKnown(string key, [NotNullWhen(true)] out TableViewSettings? view)
    {
        view = _entries.TryGetValue(key, out var entry) && entry.Loaded ? entry.View : null;
        return view is not null;
    }

    /// <summary>Reads the view of a key once, sharing a read already under way.</summary>
    /// <param name="key">A table settings key.</param>
    /// <returns>The view with the user's changes on top, or null without a store or after a failed read.</returns>
    internal Task<TableViewSettings?> ReadAsync(string key)
    {
        if (_disposed || _store is not { } store)
        {
            return Task.FromResult<TableViewSettings?>(null);
        }

        var entry = EntryOf(key);
        if (entry.Loaded)
        {
            return Task.FromResult<TableViewSettings?>(entry.View);
        }

        if (entry.Read is { } pending)
        {
            return pending;
        }

        var read = LoadAsync(store, key, entry);
        if (!read.IsCompleted)
        {
            entry.Read = read;
        }

        return read;
    }

    /// <summary>
    ///     Records a user change of one setting and queues its write; a change before the read waits for it. Without a
    ///     store the change is kept for the table's life and not written, as BMT keeps its Details widths per tab.
    /// </summary>
    /// <param name="key">A table settings key.</param>
    /// <param name="name">The changed setting (<see cref="TableViewSettings.Names" />).</param>
    /// <param name="change">Applies the change to a view.</param>
    internal void Change(string key, string name, Func<TableViewSettings, TableViewSettings> change)
    {
        if (_disposed)
        {
            return;
        }

        var entry = EntryOf(key);
        if (_store is null)
        {
            entry.View = change(entry.View);
            entry.Loaded = true;
            return;
        }

        if (!entry.Loaded)
        {
            entry.Pending.Add(change);
            entry.Dirty.Add(name);
            _ = ReadAsync(key);
            return;
        }

        entry.View = change(entry.View);
        var storeKey = TableViewSettings.SettingKey(key, name);
        if (name == TableViewSettings.ColumnWidthsName)
        {
            _waiting[storeKey] = entry.View.Format(name);
            _timer.Stop();
            _timer.Start();
            return;
        }

        Queue(storeKey, entry.View.Format(name));
    }

    /// <summary>Queues the widths waiting for their drag to settle.</summary>
    internal void Flush()
    {
        _timer.Stop();
        foreach (var (storeKey, value) in _waiting.ToArray())
        {
            Queue(storeKey, value);
        }

        _waiting.Clear();
    }

    /// <summary>Queues what is waiting and stops; queued writes finish on their own.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Flush();
        _timer.Tick -= Timer_Tick;
        _disposed = true;
    }

    /// <summary>The entry of a key, created empty the first time.</summary>
    /// <param name="key">A table settings key.</param>
    private Entry EntryOf(string key)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            entry = new Entry();
            _entries.Add(key, entry);
        }

        return entry;
    }

    /// <summary>
    ///     Reads the stored view, applies the changes made meanwhile on top of it, and queues the writes of the settings
    ///     they changed.
    /// </summary>
    /// <param name="store">The store read from.</param>
    /// <param name="key">The table settings key.</param>
    /// <param name="entry">The key's entry.</param>
    /// <returns>The view, or null after a failed read or once the store was replaced.</returns>
    private async Task<TableViewSettings?> LoadAsync(WorkflowSettingsStore store, string key, Entry entry)
    {
        TableViewSettings stored;
        try
        {
            stored = await Task.Run(() => TableViewSettings.Parse(store.Load(), key), CancellationToken.None);
        }
        catch (Exception failure)
        {
            entry.Read = null;
            if (!_disposed && ReferenceEquals(_store, store))
            {
                _failed(failure);
            }

            return null;
        }

        if (_disposed || !ReferenceEquals(_store, store) || !_entries.TryGetValue(key, out var current) ||
            !ReferenceEquals(current, entry))
        {
            return null;
        }

        var view = stored;
        foreach (var change in entry.Pending)
        {
            view = change(view);
        }

        entry.Pending.Clear();
        entry.View = view;
        entry.Loaded = true;
        entry.Read = null;
        foreach (var name in TableViewSettings.Names)
        {
            // What the store holds needs no write when the user chooses it again.
            _queued.TryAdd(TableViewSettings.SettingKey(key, name), stored.Format(name));
        }

        foreach (var name in entry.Dirty)
        {
            Queue(TableViewSettings.SettingKey(key, name), view.Format(name));
        }

        entry.Dirty.Clear();
        return view;
    }

    /// <summary>Queues one setting's write after the writes before it, unless it is the last value queued for it.</summary>
    /// <param name="storeKey">The setting's stored name.</param>
    /// <param name="value">The value, or null to remove the setting.</param>
    private void Queue(string storeKey, string? value)
    {
        if (_store is not { } store ||
            (_queued.TryGetValue(storeKey, out var last) && string.Equals(last, value, StringComparison.Ordinal)))
        {
            return;
        }

        _queued[storeKey] = value;
        _tail = WriteAfterAsync(_tail, store, storeKey, value);
    }

    /// <summary>Writes one setting off the UI thread after the preceding write has ended; never faults.</summary>
    /// <param name="previous">The preceding write, which never faults.</param>
    /// <param name="store">The store written to.</param>
    /// <param name="storeKey">The setting's stored name.</param>
    /// <param name="value">The value captured when the write was queued.</param>
    private async Task WriteAfterAsync(Task previous, WorkflowSettingsStore store, string storeKey, string? value)
    {
        await previous;
        try
        {
            // A write queued before the table closed still finishes, so the user's last choice is kept.
            await Task.Run(() => store.Set(storeKey, value), CancellationToken.None);
        }
        catch (Exception failure)
        {
            // The store may not hold this value: let the same choice be written again.
            if (_queued.TryGetValue(storeKey, out var last) && string.Equals(last, value, StringComparison.Ordinal))
            {
                _queued.Remove(storeKey);
            }

            _failed(failure);
        }
    }

    /// <summary>Queues the widths once a drag has settled.</summary>
    /// <param name="sender">The width timer.</param>
    /// <param name="args">The tick.</param>
    private void Timer_Tick(DispatcherQueueTimer sender, object args)
    {
        Flush();
    }

    /// <summary>One settings key's view, the read under way, and the changes waiting for it.</summary>
    private sealed class Entry
    {
        /// <summary>The stored view with the user's changes on top, once <see cref="Loaded" />.</summary>
        internal TableViewSettings View { get; set; } = TableViewSettings.Default;

        /// <summary>Whether the stored view has been read.</summary>
        internal bool Loaded { get; set; }

        /// <summary>The read under way, or null.</summary>
        internal Task<TableViewSettings?>? Read { get; set; }

        /// <summary>The changes made before the read ended, in the order they were made.</summary>
        internal List<Func<TableViewSettings, TableViewSettings>> Pending { get; } = [];

        /// <summary>The settings those changes touched, written once the read ends.</summary>
        internal HashSet<string> Dirty { get; } = new(StringComparer.Ordinal);
    }
}
