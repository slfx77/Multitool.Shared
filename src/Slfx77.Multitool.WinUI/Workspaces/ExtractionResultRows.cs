// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Draws one result: its name over as many lines as it needs, its state at the right end, a divider below.</summary>
internal sealed partial class ExtractionResultRows : IElementFactory
{
    private readonly Stack<Border> _free = [];

    /// <summary>Fills a row for one result, reusing one that has left the view.</summary>
    public UIElement GetElement(ElementFactoryGetArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var result = (ExtractionResult)args.Data;
        var row = _free.TryPop(out var free) ? free : Create();
        var cells = ((Grid)row.Child).Children;
        (((TextBlock)cells[0]).Text, ((TextBlock)cells[1]).Text) = (result.Name, result.State);
        return row;
    }

    /// <summary>Keeps a row that has left the view.</summary>
    public void RecycleElement(ElementFactoryRecycleArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Element is Border row)
        {
            _free.Push(row);
        }
    }

    private static Border Create()
    {
        var resources = Application.Current.Resources;
        var name = new TextBlock { Style = (Style)resources["ExplorePropertyValueStyle"], TextWrapping = TextWrapping.Wrap };
        var state = new TextBlock { Style = (Style)resources["ExplorePropertyLabelStyle"], TextWrapping = TextWrapping.NoWrap };
        Grid.SetColumn(state, 1);
        return new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 6, 0, 6),
            Child = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { name, state } }
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }
}
