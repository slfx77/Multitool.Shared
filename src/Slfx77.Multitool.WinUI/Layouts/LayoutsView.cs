// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>Displays a source's game layouts beside a searchable entry list.</summary>
public sealed partial class LayoutsView : UserControl, IAsyncDisposable
{
    private readonly Dictionary<WorkspaceEntry, LayoutEntry> _entries = [];
    private readonly Dictionary<LayoutEntry, WorkspaceEntry> _rows = [];
    private DocumentWorkspace? _workspace;
    private LayoutPageHost? _pages;
    private BrowserSnapshot? _snapshot;
    private LayoutCatalog _catalog = LayoutCatalog.Empty;
    private bool _disposed;

    /// <summary>Creates a Layouts pane with no source.</summary>
    public LayoutsView()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Loaded += OnLoaded;
    }

    /// <summary>Raised before a user leaves the current entry so its owner can record the history location.</summary>
    public event EventHandler? EntryChanging;

    /// <summary>Raised after another entry opened, for the facts and commands the application shows beside it.</summary>
    public event EventHandler<LayoutEntry>? EntryChanged;

    /// <summary>The entry and its zero-based page, or null when there is no selection.</summary>
    public (LayoutEntry Entry, int Page)? Current => _pages?.Entry is { } entry ? (entry, _pages.Page) : null;

    /// <summary>Builds the pane for the application's window. Call it once, before the first source.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="kinds">The kinds the list can be narrowed to, named by provider kind, or null for one plain list.</param>
    /// <param name="commands">Commands beside the page buttons, or null.</param>
    /// <param name="details">The open entry's facts and links, or null for no side panel.</param>
    public void Initialize(LocalizationController localization, IReadOnlyList<WorkspaceEntryKind>? kinds = null,
        IReadOnlyList<UIElement>? commands = null, UIElement? details = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (_workspace is not null)
        {
            throw new InvalidOperationException("The Layouts view already belongs to a window.");
        }
        UiLocalization.SetContext(this, localization);
        var picture = new ImagePreviewControl { FilteringEnabled = false, Visibility = Visibility.Collapsed };
        picture.SetLocalization(localization);
        localization.BindShared(picture, AutomationProperties.NameProperty, "Layouts.Picture");
        AutomationProperties.SetAutomationId(picture, "Layouts.Page");
        var status = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 480,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        }.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(status, "Layouts.Status");
        var stage = new Grid();
        stage.Children.Add(picture);
        stage.Children.Add(status);
        _workspace = new DocumentWorkspace(localization, new DocumentWorkspaceParts
        {
            Kinds = kinds ?? [],
            Stage = stage,
            Commands = commands ?? [],
            Details = details
        });
        _pages = new LayoutPageHost(picture, status, _workspace);
        _workspace.PageRequested += (_, step) => _pages.TurnPage(step);
        _workspace.List.SelectionChanged += OnSelectionChanged;
        Content = _workspace;
        ShowCatalog();
    }

    /// <summary>Replaces the source and its catalog atomically. Passing null clears the pane.</summary>
    public void SetSource(BrowserSnapshot? snapshot, LayoutCatalog? catalog)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var nextCatalog = snapshot is null ? LayoutCatalog.Empty : catalog ?? LayoutCatalog.Empty;
        if (ReferenceEquals(_snapshot, snapshot) && ReferenceEquals(_catalog, nextCatalog))
        {
            return;
        }
        _snapshot = snapshot;
        _catalog = nextCatalog;
        ShowCatalog();
    }

    /// <summary>Shows the catalog entry and clamps the requested page to its opened document.</summary>
    public void Show(LayoutEntry entry, int page)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(entry);
        if (_workspace is null || !_rows.TryGetValue(entry, out var row))
        {
            return;
        }
        _workspace.List.Selected = row;
        Open(entry, page);
    }

    /// <summary>Cancels loading and waits for the last active page draw to retire.</summary>
    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            SetSource(null, null);
            _disposed = true;
            Loaded -= OnLoaded;
            _workspace?.Dispose();
        }

        return _pages?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => ShowFirstIfLoaded();

    private void ShowCatalog()
    {
        if (_workspace is null || _pages is null)
        {
            return;
        }
        _entries.Clear();
        _rows.Clear();
        _pages.SetSource(_snapshot, _catalog);
        _workspace.ShowName(string.Empty);
        foreach (var entry in _catalog.Entries)
        {
            var row = new WorkspaceEntry(entry.Id, entry.Title, entry.Detail, entry.Kind);
            _entries.Add(row, entry);
            _rows.Add(entry, row);
        }
        _workspace.List.SetEntries([.. _catalog.Entries.Select(entry => _rows[entry])]);
        ShowFirstIfLoaded();
    }

    private void ShowFirstIfLoaded()
    {
        if (IsLoaded && _pages is { Entry: null } && _workspace!.List.Shown.Count > 0)
        {
            Show(_entries[_workspace.List.Shown[0]], 0);
        }
    }

    private void OnSelectionChanged(object? sender, EventArgs args)
    {
        if (_workspace!.List.Selected is not { } row || _entries[row] is var entry && entry == _pages!.Entry)
        {
            return;
        }
        var snapshot = _snapshot;
        var catalog = _catalog;
        if (_pages!.Entry is not null)
        {
            EntryChanging?.Invoke(this, EventArgs.Empty);
        }
        // The owner may have replaced the source while it recorded the location.
        if (ReferenceEquals(_snapshot, snapshot) && ReferenceEquals(_catalog, catalog))
        {
            Open(entry, 0);
        }
    }

    private void Open(LayoutEntry entry, int page)
    {
        bool changed = entry != _pages!.Entry;
        _workspace!.ShowName(entry.Title, entry.Detail);
        _pages.Show(entry, page);
        if (changed)
        {
            EntryChanged?.Invoke(this, entry);
        }
    }
}
