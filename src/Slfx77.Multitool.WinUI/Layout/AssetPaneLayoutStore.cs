// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Settings;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     Persists an <see cref="AssetBrowserLayout" />'s pane widths and collapsed flags as BMT's asset browser does.
/// </summary>
/// <remarks>
///     <para>
///         In-session the Shared panels restore the exact expanded width on expand. Across sessions
///         <see cref="AssetPaneLayout" /> is written to the workflow store, debounced after a resize and immediately
///         after a collapse or expand; the pending write is awaited at disposal.
///     </para>
///     <para>
///         Until the user drags the preview splitter, the preview column follows the window at half of the three columns
///         (<see cref="AssetPaneLayout.DefaultPreviewWidth" />); a width the layout applied itself is never stored as a
///         choice (<see cref="AssetPaneLayout.IsUserWidth" />), and a dragged width is kept from then on
///         (<see cref="AssetPaneLayout.PreviewWidthChosen" />). A width the narrow-window clamp forced is not stored
///         either: the clamp only acts once the gallery sits at its minimum, so a wider gallery means the user dragged.
///     </para>
///     <para>Construct, change and dispose on the layout's UI thread.</para>
/// </remarks>
internal sealed class AssetPaneLayoutStore : IAsyncDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly Func<double> _availableColumnWidth;
    private readonly Grid _columns;
    private readonly Action<Exception> _failed;
    private readonly ColumnDefinition _galleryColumn;
    private readonly string _layoutId;
    private readonly bool _exploreSizing;
    private readonly ColumnDefinition _previewColumn;
    private readonly CollapsiblePanel _previewPanel;
    private readonly DispatcherQueueTimer _saveTimer;
    private readonly WorkflowSettingsStore? _settings;
    private readonly ColumnDefinition _treeColumn;
    private readonly CollapsiblePanel _treePanel;

    /// <summary>The preview width this store last applied itself (the XAML width until the first default).</summary>
    private const double ExploreTreeWidth = 224;
    private double _appliedPreviewWidth = AssetPaneLayout.InitialPreviewWidth;

    private bool _applying;
    private bool _disposed;
    private AssetPaneLayout _layout = AssetPaneLayout.Default;
    private bool _restored;
    private AssetPaneLayout? _saved;
    private Task _saveWork = Task.CompletedTask;

    /// <summary>Connects the save timer and the panes' and columns' notifications; nothing is read until <see cref="Restore" />.</summary>
    /// <param name="columns">The layout's column grid, whose width the default preview width follows.</param>
    /// <param name="availableColumnWidth">The visible column allocation used by the pane width clamp.</param>
    /// <param name="treeColumn">The tree column.</param>
    /// <param name="galleryColumn">The gallery column, whose minimum tells a clamped width from a dragged one.</param>
    /// <param name="previewColumn">The preview column.</param>
    /// <param name="treePanel">The initialized tree pane.</param>
    /// <param name="previewPanel">The initialized preview pane.</param>
    /// <param name="settings">The application's workflow store, or null to persist nothing.</param>
    /// <param name="layoutId">The layout's valid identifier, naming its settings.</param>
    /// <param name="failed">Receives each read or write failure on the UI thread.</param>
    /// <param name="exploreSizing">Uses the Explore board's initial widths until the user chooses a size.</param>
    internal AssetPaneLayoutStore(Grid columns, Func<double> availableColumnWidth, ColumnDefinition treeColumn, ColumnDefinition galleryColumn,
        ColumnDefinition previewColumn, CollapsiblePanel treePanel, CollapsiblePanel previewPanel,
        WorkflowSettingsStore? settings, string layoutId, Action<Exception> failed, bool exploreSizing)
    {
        _columns = columns;
        _availableColumnWidth = availableColumnWidth;
        _treeColumn = treeColumn;
        _galleryColumn = galleryColumn;
        _previewColumn = previewColumn;
        _treePanel = treePanel;
        _previewPanel = previewPanel;
        _settings = settings;
        _layoutId = layoutId;
        _exploreSizing = exploreSizing;
        if (exploreSizing)
        {
            _layout = _layout.WithTreeWidth(ExploreTreeWidth);
            _treeColumn.Width = new GridLength(_layout.TreeWidth);
        }
        _failed = failed;
        _saveTimer = columns.DispatcherQueue.CreateTimer();
        _saveTimer.Interval = SaveDelay;
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += OnSaveTimerTick;
        treePanel.CollapsedChanged += OnTreeCollapsedChanged;
        previewPanel.CollapsedChanged += OnPreviewCollapsedChanged;
        treePanel.SizeChanged += OnPaneSizeChanged;
        previewPanel.SizeChanged += OnPaneSizeChanged;
        columns.SizeChanged += OnColumnsSizeChanged;
    }

    /// <summary>Stops the timer, flushes a pending write and awaits every write; the layout on screen is left as it is.</summary>
    /// <returns>Completion after every stage has been attempted.</returns>
    /// <exception cref="AggregateException">One or more stages failed.</exception>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        List<Exception> failures = [];
        _treePanel.CollapsedChanged -= OnTreeCollapsedChanged;
        _previewPanel.CollapsedChanged -= OnPreviewCollapsedChanged;
        _treePanel.SizeChanged -= OnPaneSizeChanged;
        _previewPanel.SizeChanged -= OnPaneSizeChanged;
        _columns.SizeChanged -= OnColumnsSizeChanged;
        var pending = _saveTimer.IsRunning;
        try
        {
            _saveTimer.Stop();
            _saveTimer.Tick -= OnSaveTimerTick;
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        if (pending)
        {
            try
            {
                QueueSaveCore();
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        try
        {
            await _saveWork;
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        if (failures.Count != 0)
        {
            throw new AggregateException("The asset browser's pane layout retirement failed.", failures);
        }
    }

    /// <summary>Reads the persisted layout off the UI thread once and applies widths before collapsed flags.</summary>
    /// <remarks>A failed read leaves the XAML defaults and is reported; either way the preview then follows the window.</remarks>
    internal void Restore()
    {
        _ = RestoreAsync();
    }

    /// <summary>Reads, applies, then lets an undragged preview follow the window.</summary>
    /// <returns>Observed restoration; failures are reported through the failure callback.</returns>
    private async Task RestoreAsync()
    {
        if (_settings is { } settings)
        {
            try
            {
                // This application preference read is independent of the browser source; retirement is checked below.
                var layoutId = _layoutId;
                var layout = await Task.Run(() =>
                {
                    var values = settings.Load();
                    var restored = AssetPaneLayout.Parse(values, layoutId);
                    return _exploreSizing && !values.ContainsKey(AssetPaneLayout.SettingKey(layoutId, AssetPaneLayout.TreeWidthName))
                        ? restored.WithTreeWidth(ExploreTreeWidth) : restored;
                }, CancellationToken.None);
                if (_disposed)
                {
                    return;
                }

                _saved = layout;
                Apply(layout);
            }
            catch (Exception failure)
            {
                _failed(failure);
            }
            finally
            {
                _restored = true;
            }
        }
        else
        {
            _restored = true;
        }

        // A failed read keeps the default layout, whose preview width still follows the window.
        if (!_disposed)
        {
            ApplyDefaultPreviewWidth();
        }
    }

    /// <summary>
    ///     Applies persisted widths to expanded columns (a preview width only when the user chose it, else the default
    ///     half of the columns), then the collapsed flags through the Shared panels.
    /// </summary>
    /// <param name="layout">The parsed, already clamped layout.</param>
    private void Apply(AssetPaneLayout layout)
    {
        _applying = true;
        try
        {
            _layout = layout;
            if (!_treePanel.IsCollapsed)
            {
                _treeColumn.Width = new GridLength(layout.TreeWidth);
            }

            if (!_previewPanel.IsCollapsed)
            {
                if (layout.PreviewWidthChosen)
                {
                    _previewColumn.Width = new GridLength(layout.PreviewWidth);
                    _appliedPreviewWidth = layout.PreviewWidth;
                }
                else
                {
                    ApplyDefaultPreviewWidth();
                }
            }

            _treePanel.SetCollapsed(layout.TreeCollapsed);
            _previewPanel.SetCollapsed(layout.PreviewCollapsed);
        }
        finally
        {
            _applying = false;
        }
    }

    /// <summary>
    ///     Gives an expanded preview column the default width for the current columns (half of them, within the gallery's
    ///     and the preview's minima) while the user has not chosen one; a column not laid out yet waits for its size.
    /// </summary>
    private void ApplyDefaultPreviewWidth()
    {
        // A constrained grid can report a width larger than its slot. Using that width here grows
        // the preview after the clamp shrank it. The open rail sits outside the three pane columns.
        var columns = _availableColumnWidth() - PanelRail.DefaultWidth;
        if (_layout.PreviewWidthChosen || _previewPanel.IsCollapsed || !double.IsFinite(columns) || columns <= 0)
        {
            return;
        }

        var tree = _treeColumn.Width.IsAbsolute ? _treeColumn.Width.Value : _treeColumn.ActualWidth;
        var width = AssetPaneLayout.DefaultPreviewWidth(columns, tree);
        if (_exploreSizing)
        {
            width = Math.Min(width, Math.Clamp(columns * .33, AssetPaneLayout.PreviewMinWidth, 560));
        }
        _appliedPreviewWidth = width;
        if (!_previewColumn.Width.IsAbsolute || AssetPaneLayout.IsUserWidth(_previewColumn.Width.Value, width))
        {
            _previewColumn.Width = new GridLength(width);
        }
    }

    /// <summary>Lets an undragged preview column follow the window once the persisted layout is restored.</summary>
    /// <param name="sender">The column grid.</param>
    /// <param name="args">The new size.</param>
    private void OnColumnsSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (_disposed || !_restored)
        {
            return;
        }

        ApplyDefaultPreviewWidth();
    }

    /// <summary>Records the tree pane's collapsed flag.</summary>
    /// <param name="sender">The tree pane.</param>
    /// <param name="args">The completed transition.</param>
    private void OnTreeCollapsedChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _layout = _layout.WithTreeCollapsed(_treePanel.IsCollapsed);
        if (!_applying)
        {
            QueueSave();
        }
    }

    /// <summary>Records the preview pane's collapsed flag; an undragged column expands to the current default width.</summary>
    /// <param name="sender">The preview pane.</param>
    /// <param name="args">The completed transition.</param>
    private void OnPreviewCollapsedChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _layout = _layout.WithPreviewCollapsed(_previewPanel.IsCollapsed);
        // Expanding restores the width the column had; an undragged column takes the current default instead.
        if (!_previewPanel.IsCollapsed && _restored)
        {
            ApplyDefaultPreviewWidth();
        }

        if (!_applying)
        {
            QueueSave();
        }
    }

    /// <summary>Records an expanded pane's new width and restarts the debounced save.</summary>
    /// <param name="sender">The tree or preview pane.</param>
    /// <param name="args">The new size; a collapsed pane's strip width is never recorded.</param>
    /// <remarks>
    ///     Only the user's drag is recorded (<see cref="AssetPaneLayout.AfterTreeResize" />,
    ///     <see cref="AssetPaneLayout.AfterPreviewResize" />): not a width the narrow-window clamp forced, since the clamp
    ///     only acts once the gallery column sits at its minimum, nor the default preview width this store applied itself,
    ///     which the column keeps following with the window until a drag moves it more than half a DIP.
    /// </remarks>
    private void OnPaneSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (_disposed || _applying || !_restored)
        {
            return;
        }

        var width = args.NewSize.Width;
        // WinUI can deliver a previous arrange pass after the host has assigned a new
        // default. That stale size is not a splitter drag and must not pin the preview.
        if (_exploreSizing && ReferenceEquals(sender, _previewPanel) && !_layout.PreviewWidthChosen &&
            _previewColumn.Width.IsAbsolute && AssetPaneLayout.IsUserWidth(width, _previewColumn.Width.Value))
        {
            return;
        }

        var gallery = _galleryColumn.ActualWidth;
        var next = ReferenceEquals(sender, _treePanel)
            ? _layout.AfterTreeResize(width, _treePanel.IsCollapsed, gallery)
            : _layout.AfterPreviewResize(width, _previewPanel.IsCollapsed, gallery, _appliedPreviewWidth);
        if (next.Equals(_layout))
        {
            return;
        }

        _layout = next;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Flushes the debounced width change once the resize has settled.</summary>
    /// <param name="sender">The save timer.</param>
    /// <param name="args">The tick.</param>
    private void OnSaveTimerTick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        QueueSave();
    }

    /// <summary>Queues one serialized write of the current layout unless it already matches the stored one.</summary>
    private void QueueSave()
    {
        if (_disposed)
        {
            return;
        }

        QueueSaveCore();
    }

    /// <summary>Queues the write without the retirement gate, so disposal can flush a pending change.</summary>
    private void QueueSaveCore()
    {
        if (_settings is not { } settings)
        {
            return;
        }

        var layout = _layout;
        if (layout.Equals(_saved))
        {
            return;
        }

        var previous = _saveWork;
        _saveWork = SaveAsync(previous, settings, layout);
    }

    /// <summary>Writes every layout setting off the UI thread after the preceding write has settled.</summary>
    /// <param name="previous">The preceding serialized write.</param>
    /// <param name="settings">The workflow store.</param>
    /// <param name="layout">The layout captured when the write was queued.</param>
    /// <returns>Completion after this write is attempted; failures are reported through the failure callback.</returns>
    /// <remarks>A failing failure callback propagates to the next queued write or to disposal.</remarks>
    private async Task SaveAsync(Task previous, WorkflowSettingsStore settings, AssetPaneLayout layout)
    {
        Exception? previousFailure = null;
        try
        {
            await previous;
        }
        catch (Exception failure)
        {
            previousFailure = failure;
        }

        try
        {
            // Disposal flushes these settings after the source is cancelled, so the write must finish.
            var layoutId = _layoutId;
            await Task.Run(() =>
            {
                foreach (var (name, value) in layout.ToSettings(layoutId))
                {
                    settings.Set(name, value);
                }
            }, CancellationToken.None);
            _saved = layout;
        }
        catch (Exception failure)
        {
            _failed(failure);
        }

        // Attempt this write before reporting a predecessor failure: the callback can also fail.
        if (previousFailure is not null)
        {
            _failed(previousFailure);
        }
    }
}
