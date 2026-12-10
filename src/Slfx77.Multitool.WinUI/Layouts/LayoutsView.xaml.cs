// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Localization;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>Displays a source's game layouts beside a searchable entry list.</summary>
public sealed partial class LayoutsView : UserControl, IAsyncDisposable
{
    private readonly LayoutPageHost _pages;
    private BrowserSnapshot? _snapshot;
    private LayoutCatalog _catalog = LayoutCatalog.Empty;
    private IReadOnlyList<LayoutEntry> _rows = [];
    private bool _settingRows;
    private bool _disposed;

    /// <summary>Creates a Layouts pane with no source.</summary>
    public LayoutsView()
    {
        InitializeComponent();
        _pages = new LayoutPageHost(PagePicture, PageNumberText, StatusText, PreviousButton, NextButton);
        UiLocalization.BindShared(SearchBox, TextBox.PlaceholderTextProperty, "Layouts.Search");
        UiLocalization.BindShared(SearchBox, AutomationProperties.NameProperty, "Layouts.Search");
        UiLocalization.BindShared(EntryList, AutomationProperties.NameProperty, "Layouts.List");
        UiLocalization.BindShared(PagePicture, AutomationProperties.NameProperty, "Layouts.Picture");
        UiLocalization.BindShared(PreviousButton, ContentControl.ContentProperty, "Layouts.PreviousPage");
        UiLocalization.BindShared(NextButton, ContentControl.ContentProperty, "Layouts.NextPage");
        Loaded += OnLoaded;
    }

    /// <summary>Raised before a user leaves the current entry so its owner can record the history location.</summary>
    public event EventHandler? EntryChanging;

    /// <summary>The entry and its zero-based page, or null when there is no selection.</summary>
    public (LayoutEntry Entry, int Page)? Current => _pages.Entry is { } entry ? (entry, _pages.Page) : null;

    /// <summary>Associates all display bindings with the application's window localization owner.</summary>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        UiLocalization.SetContext(this, localization);
        PagePicture.SetLocalization(localization);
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
        _pages.SetSource(snapshot, nextCatalog);
        ShowHeading(null);
        SearchBox.Text = string.Empty;
        ShowRows(_catalog.Entries);
        ShowFirstIfLoaded();
    }

    /// <summary>Shows the catalog entry and clamps the requested page to its opened document.</summary>
    public void Show(LayoutEntry entry, int page)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(entry);
        if (_catalog.Find(entry.Kind, entry.Id) is not { } listed || listed != entry)
        {
            return;
        }

        ShowHeading(listed);
        _pages.Show(listed, page);
        if (!_rows.Contains(listed))
        {
            SearchBox.Text = string.Empty;
            ShowRows(_catalog.Entries);
        }
        else
        {
            _settingRows = true;
            try
            {
                EntryList.SelectedItem = listed;
            }
            finally
            {
                _settingRows = false;
            }
        }

        EntryList.ScrollIntoView(listed);
    }

    /// <summary>Cancels loading and waits for the last active page draw to retire.</summary>
    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            SetSource(null, null);
            _disposed = true;
            Loaded -= OnLoaded;
        }

        return _pages.DisposeAsync();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => ShowFirstIfLoaded();

    private void ShowFirstIfLoaded()
    {
        if (IsLoaded && _pages.Entry is null && _rows.Count > 0)
        {
            Show(_rows[0], 0);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        ShowRows(_catalog.Search(SearchBox.Text));

    private void EntryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settingRows || EntryList.SelectedItem is not LayoutEntry entry || entry == _pages.Entry)
        {
            return;
        }

        var snapshot = _snapshot;
        var catalog = _catalog;
        if (_pages.Entry is not null)
        {
            EntryChanging?.Invoke(this, EventArgs.Empty);
        }

        if (ReferenceEquals(_snapshot, snapshot) && ReferenceEquals(_catalog, catalog))
        {
            ShowHeading(entry);
            _pages.Show(entry, 0);
        }
    }

    private void PreviousButton_Click(object sender, RoutedEventArgs e) => _pages.TurnPage(-1);

    private void NextButton_Click(object sender, RoutedEventArgs e) => _pages.TurnPage(1);

    private void ShowRows(IReadOnlyList<LayoutEntry> rows)
    {
        _settingRows = true;
        try
        {
            _rows = rows;
            EntryList.ItemsSource = rows;
            EntryList.SelectedItem = _pages.Entry is { } shown && rows.Contains(shown) ? shown : null;
        }
        finally
        {
            _settingRows = false;
        }
    }

    private void ShowHeading(LayoutEntry? entry)
    {
        TitleText.Text = entry?.Title ?? string.Empty;
        DetailText.Text = entry?.Detail ?? string.Empty;
        DetailText.Visibility = string.IsNullOrWhiteSpace(entry?.Detail) ? Visibility.Collapsed : Visibility.Visible;
    }
}
