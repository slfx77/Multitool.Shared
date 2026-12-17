// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The small state at the end of a heading, such as "Ready" or "Matched".</summary>
internal static class StatusBadge
{
    /// <summary>Creates the badge: success in green, a warning or failure in amber, anything else plain.</summary>
    internal static Border Create(string text, TableStatusSeverity severity)
    {
        var resources = Application.Current.Resources;
        var name = new TextBlock { Text = text, Style = (Style)resources["ExploreMetadataStyle"], LineHeight = 18 };
        var badge = new Border { Child = name, Style = (Style)resources["WorkspaceBadgeStyle"], Margin = new Thickness(8, 0, 0, 0) };
        string? color = severity switch
        {
            TableStatusSeverity.Success => "ExploreReady",
            TableStatusSeverity.Warning or TableStatusSeverity.Error => "ExploreWarning",
            _ => null
        };
        if (color is null)
        {
            return badge;
        }
        (badge.BorderThickness, badge.Padding) = (new Thickness(0), new Thickness(7, 1, 7, 1));
        badge.Paint(Border.BackgroundProperty, color + "Brush");
        name.Paint(TextBlock.ForegroundProperty, color + "TextBrush");
        return badge;
    }
}
