// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Styles;

/// <summary>Shows a line in full under the pointer while it ends in an ellipsis.</summary>
internal static class TrimmedText
{
    /// <summary>Adds the hover text to a line and returns it.</summary>
    internal static TextBlock NameOnHover(TextBlock line)
    {
        line.IsTextTrimmedChanged += (_, _) => Refresh(line);
        return line;
    }

    /// <summary>Takes a new text over while the line stays trimmed.</summary>
    internal static void Refresh(TextBlock line) => ToolTipService.SetToolTip(line, line.IsTextTrimmed ? line.Text : null);
}
