// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>A sortable, lazily expanded record tree beside the Shared record detail view.</summary>
public sealed partial class RecordBrowserView : UserControl, IAsyncDisposable
{
    private static readonly TableColumn<RecordNode>[] Columns =
    [
        new("icon", "Records.Column.Icon", TableColumnKind.Icon, row => row.Glyph) { Width = 32, MinWidth = 24 },
        new("name", "Records.Column.Name", TableColumnKind.Text, row => row.DisplayName)
            { Width = 2, MinWidth = 105, Star = true },
        new("detail", "Records.Column.Detail", TableColumnKind.Text, row => row.Detail ?? row.Kind)
            { Width = 1, MinWidth = 80, Star = true },
        new("count", "Records.Column.Count", TableColumnKind.Number, row => row.Count)
            { Width = 54, MinWidth = 48 }
    ];

    private readonly RecordTableRows _rows = new();
    private readonly RecordSelectionState _selection = new();
    private ItemTableBinding<RecordNode>? _binding;
    private LocalizationController? _localization;
    private bool _disposed;

    /// <summary>Creates an empty record browser.</summary>
    public RecordBrowserView() => InitializeComponent();

    /// <summary>Raised on the UI thread when the selected record changes.</summary>
    public event EventHandler<RecordSelection?>? SelectionChanged;

    /// <summary>Raised when someone invokes an application-owned link from the record detail.</summary>
    public event EventHandler<RecordLinkInvokedEventArgs>? LinkInvoked;

    /// <summary>Raised when someone activates a record row.</summary>
    public event EventHandler<RecordNode>? RecordInvoked;

    /// <summary>The current selection request, or null when no record is selected.</summary>
    public RecordSelection? Selection => _selection.Current;

    /// <summary>App navigation controls offered next to the record detail.</summary>
    public UIElement? DetailCommands
    {
        get => CommandSlot.Content as UIElement;
        set => CommandSlot.Content = value;
    }

    /// <summary>Optional app content below the record detail.</summary>
    public UIElement? ExtraContent
    {
        get => ExtraSlot.Content as UIElement;
        set => ExtraSlot.Content = value;
    }

    /// <summary>Connects the browser to its window's display language and creates the table binding.</summary>
    public void Initialize(LocalizationController localization)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (_binding is not null)
        {
            throw new InvalidOperationException("The record browser already has a table binding.");
        }

        _localization = localization;
        UiLocalization.SetContext(this, localization);
        UiLocalization.BindShared(Records, AutomationProperties.NameProperty, "Records.Browse");
        Toolbar.InitializeSearch(localization);
        Records.Toolbar = Toolbar;
        Details.Initialize(localization);
        Details.LinkInvoked += OnLinkInvoked;
        _binding = Records.Bind(Columns, _rows, new TableOptions
        {
            Expansion = TableExpansion.Rows,
            DefaultSort = new TableSort("name", true)
        }, localization, searchFields: RecordTableRows.SearchFields);
        Toolbar.SearchChanged += OnSearchChanged;
        _binding.SelectionChanged += OnSelectionChanged;
        _binding.ItemActivated += OnRecordInvoked;
        _binding.Projection.LoadFailed += OnLoadFailed;
        _binding.Projection.ProjectionChanged += OnProjectionChanged;
        UpdateSearchStatus();
    }

    /// <summary>Replaces the source's records and clears details from the previous source.</summary>
    public void SetRecords(IReadOnlyList<RecordNode> roots)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(roots);
        _selection.Replace(null);
        if (_binding is { } binding)
        {
            binding.SelectedItem = null;
        }

        Details.Show(null);
        Failure.IsOpen = false;
        _rows.Replace(roots);
        RevealSearchMatches();
    }

    // The Gallery follows cross-tab links to already loaded rows only.
    internal string SearchText
    {
        get => Toolbar.Query;
        set
        {
            Toolbar.Query = value;
            // TextChanged may be deferred. Publish the projection before locating the destination.
            _binding?.Projection.SetSearch(value);
            RevealSearchMatches();
        }
    }

    internal bool TryRevealRecord(RecordNode row, RecordNode? parent)
    {
        if (_binding is not { } binding)
        {
            return false;
        }

        var projection = binding.Projection;
        if (parent is not null)
        {
            if (!projection.IsKnown(parent) || parent.KnownChildren?.Any(child => ReferenceEquals(child, row)) != true)
            {
                return false;
            }

            if (!projection.IsExpanded(parent))
            {
                // RecordTableRows completes known groups synchronously.
                _ = projection.ExpandAsync(parent);
            }
        }

        if (!projection.IsKnown(row))
        {
            return false;
        }

        if (projection.IndexOfItem(row) < 0 && SearchText.Length > 0)
        {
            SearchText = "";
        }

        if (projection.IndexOfItem(row) < 0)
        {
            return false;
        }

        binding.SelectedItem = row;
        OnSelectionChanged(binding, row);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_binding != binding || !ReferenceEquals(binding.SelectedItem, row))
            {
                return;
            }

            var index = projection.IndexOfItem(row);
            if (index >= 0)
            {
                Records.Gallery.ItemsView.ScrollIntoView(projection.RowAt(index));
            }
        });
        return true;
    }

    /// <summary>Publishes detail only for the selection request that started the read.</summary>
    public bool ShowRecord(RecordSelection selection, RecordDocument? document)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (_disposed || !_selection.IsCurrent(selection))
        {
            return false;
        }

        Failure.IsOpen = false;
        Details.Show(document);
        return true;
    }

    /// <summary>Retires the table and detaches its toolbar.</summary>
    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _selection.Replace(null);
        Toolbar.SearchChanged -= OnSearchChanged;
        if (_binding is { } binding)
        {
            binding.SelectionChanged -= OnSelectionChanged;
            binding.ItemActivated -= OnRecordInvoked;
            binding.Projection.LoadFailed -= OnLoadFailed;
            binding.Projection.ProjectionChanged -= OnProjectionChanged;
            _binding = null;
        }

        Details.LinkInvoked -= OnLinkInvoked;
        Details.Show(null);
        Records.Toolbar = null;
        Records.Dispose();
        return Toolbar.DisposeAsync();
    }

    private void OnSelectionChanged(object? sender, RecordNode? record)
    {
        var selection = _selection.Replace(record);
        Details.Show(null);
        Failure.IsOpen = false;
        SelectionChanged?.Invoke(this, selection);
    }

    private void OnLinkInvoked(object? sender, RecordLinkInvokedEventArgs args) => LinkInvoked?.Invoke(this, args);

    private void OnRecordInvoked(object? sender, RecordNode row) => RecordInvoked?.Invoke(this, row);

    private void OnLoadFailed(object? sender, TableLoadFailedEventArgs<RecordNode> args)
    {
        UiLocalization.BindShared(Failure, InfoBar.TitleProperty, "Records.ChildrenUnavailable");
        Failure.IsOpen = true;
    }

    private void OnProjectionChanged(object? sender, EventArgs args) => UpdateSearchStatus();

    private void OnSearchChanged(object? sender, EventArgs args) => RevealSearchMatches();

    private void RevealSearchMatches()
    {
        if (_binding is { } binding)
        {
            _rows.RevealKnownMatches(binding.Projection, Toolbar.Query);
        }
    }

    private void UpdateSearchStatus()
    {
        if (_binding is not { } binding || _localization is not { } localization)
        {
            return;
        }

        var count = binding.Projection.Count;
        var key = count == 0 ? "Records.NoMatches" : "Records.ShownRows";
        localization.Bind(SearchStatus, TextBlock.TextProperty, catalog =>
            Slfx77.Multitool.Core.Localization.SharedStrings
                .Create(catalog.Culture, localization.Language.IsPseudoLocalized).Format(key, count));
    }
}
