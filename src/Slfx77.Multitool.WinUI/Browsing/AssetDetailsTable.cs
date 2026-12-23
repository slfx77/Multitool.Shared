// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>A sortable Name, Details and Size view over a file gallery's existing tiles.</summary>
/// <remarks>The application keeps its source order, checks, selection and thumbnail lifecycle.</remarks>
public sealed class AssetDetailsTable : IDisposable
{
    private readonly ThumbnailGallery _gallery;
    private readonly Button _name = HeaderButton("name");
    private readonly Button _details = HeaderButton("details");
    private readonly Button _size = HeaderButton("size");
    private readonly Action<TableSort> _arrange;
    private TableSort _sort = TableSort.None;
    private bool _disposed;

    /// <summary>Attaches to an unmounted gallery. Place Host in the results pane and dispose before the gallery.</summary>
    /// <param name="gallery">Gallery used in both Details and Thumbnails.</param>
    /// <param name="arrange">Applies a sort by name, details or size through the application's projection.</param>
    public AssetDetailsTable(ThumbnailGallery gallery, Action<TableSort> arrange)
    {
        ArgumentNullException.ThrowIfNull(gallery);
        ArgumentNullException.ThrowIfNull(arrange);
        _gallery = gallery;
        _arrange = arrange;
        var header = new Grid { Style = (Style)Application.Current.Resources["MultitoolColumnHeaderGridStyle"] };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 112 });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 80 });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80), MinWidth = 80 });
        _size.HorizontalContentAlignment = HorizontalAlignment.Right;
        foreach (var button in new[] { _name, _details, _size })
        {
            Grid.SetColumn(button, header.Children.Count);
            header.Children.Add(button);
            button.Click += OnSort;
        }
        gallery.ListHeader = header;
        gallery.ListItemTemplate = (DataTemplate)gallery.Resources["FileDetailsTemplate"];
        Host.Children.Add(gallery);
        FileTableBehavior.SetHeader(Host, header);
        FileTableBehavior.SetItemsView(Host, gallery.ItemsView);
        FileTableBehavior.SetIsEnabled(Host, true);
    }

    /// <summary>The gallery and its shared column sizing, horizontal scrolling and cell copy behavior.</summary>
    public Grid Host { get; } = new();

    /// <summary>Reflects a language or sort change without changing item order or opening a source.</summary>
    /// <param name="name">Localized name caption.</param>
    /// <param name="details">Localized details caption.</param>
    /// <param name="size">Localized size caption.</param>
    /// <param name="sort">The sort actually applied by the application, including any toolbar sort.</param>
    public void RefreshHeaders(string name, string details, string size, TableSort sort)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sort = sort;
        SetLabel(_name, name);
        SetLabel(_details, details);
        SetLabel(_size, size);
    }

    private static Button HeaderButton(string key)
    {
        var button = new Button
        {
            Tag = key,
            Style = (Style)Application.Current.Resources["MultitoolSortableColumnHeaderButtonStyle"]
        };
        AutomationProperties.SetAutomationId(button, "Gallery.Sort." + key);
        return button;
    }

    private void SetLabel(Button button, string label)
    {
        var active = _sort.ColumnId == (string)button.Tag;
        button.Content = active ? label + (_sort.Ascending ? " ▲" : " ▼") : label;
    }

    private void OnSort(object sender, RoutedEventArgs args) =>
        _arrange(_sort.Toggle((string)((Button)sender).Tag));

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _name.Click -= OnSort;
        _details.Click -= OnSort;
        _size.Click -= OnSort;
        FileTableBehavior.SetIsEnabled(Host, false);
        FileTableBehavior.SetHeader(Host, null);
        FileTableBehavior.SetItemsView(Host, null);
        _gallery.ListHeader = null;
        _gallery.ListItemTemplate = null;
        Host.Children.Remove(_gallery);
    }
}
