// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The two equal command columns used by the asset browser's hex preview.</summary>
internal static class HexCommandColumns
{
    internal const double Gap = 8;
    internal const double MaximumWidth = 384;

    internal static Grid Pair(FrameworkElement left, FrameworkElement right)
    {
        var row = new Grid { ColumnSpacing = Gap, MinWidth = 0 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition());
        left.MinWidth = 0;
        right.MinWidth = 0;
        left.HorizontalAlignment = HorizontalAlignment.Stretch;
        right.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(right, 1);
        row.Children.Add(left);
        row.Children.Add(right);
        return row;
    }
}
