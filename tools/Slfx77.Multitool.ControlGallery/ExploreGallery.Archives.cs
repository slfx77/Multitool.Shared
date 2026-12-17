// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Both extractors use the same resizable browser, with source and filters
    // above the table. Each app decides which rows an output command includes.
    private BrowserWorkspace ArchivePane(string key, TextBlock title, TextBlock summary, Button open,
        TextBox search, ComboBox? type, Button select, Button clear, ItemTable table,
        FrameworkElement footer, FrameworkElement inspector)
    {
        var view = BrowserWorkspace.CreateExploreWorkspace();
        view.HasPreview = false;
        view.FillPanel = BrowserWorkspaceFillPanel.Browser;
        view.InitialBrowserWidth = new GridLength(1, GridUnitType.Star);
        view.InitialInspectorWidth = new GridLength(268);
        view.InspectorMinimumWidth = 202;
        view.Initialize(_localization, "Gallery.Column.Archive", "Gallery.Ddx.Options", key);
        _workspaces.Add(view);
        open.Content = "Open archive…";
        var source = ArchiveLine(title, open);
        var filters = ArchiveLine(search, select, clear);
        if (type != null)
        {
            type.MinWidth = 94;
            type.MaxWidth = 145;
            filters.ColumnDefinitions.Insert(0, new ColumnDefinition { Width = GridLength.Auto });
            foreach (FrameworkElement control in filters.Children)
            {
                Grid.SetColumn(control, Grid.GetColumn(control) + 1);
            }
            filters.Children.Add(type);
        }
        var header = Column(source, summary, filters);
        header.Spacing = 6;
        view.BrowserContent = JobLayout(header, table, footer);
        view.InspectorContent = Scroll(inspector);
        return view;
    }

    private static Grid ArchiveLine(FrameworkElement field, params Button[] commands)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        field.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(field);
        foreach (var command in commands)
        {
            Grid.SetColumn(command, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(command);
        }
        return grid;
    }
}
