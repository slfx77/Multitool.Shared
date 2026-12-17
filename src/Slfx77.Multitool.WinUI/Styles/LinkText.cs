// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Styles;

/// <summary>Shows a text as a link inside its own text block, so a row with a link is as high as one without.</summary>
internal static class LinkText
{
    /// <summary>The theme color of every link.</summary>
    internal const string BrushKey = "HyperlinkButtonForeground";

    /// <summary>Replaces the block's text with a link.</summary>
    /// <param name="block">The text block. Setting its text again removes the link.</param>
    /// <param name="text">The link's text.</param>
    /// <param name="color">The link color. The owner of many links keeps one brush for all of them.</param>
    /// <param name="open">Opens what the link leads to.</param>
    internal static void Show(TextBlock block, string text, Brush color, Action open)
    {
        var link = new Hyperlink { Foreground = color, UnderlineStyle = UnderlineStyle.None, Inlines = { new Run { Text = text } } };
        link.Click += (_, _) => open();
        block.Inlines.Clear();
        block.Inlines.Add(link);
    }
}
