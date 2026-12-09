// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     A status column's cell: a text cell whose caption takes its status's severity colour and whose tooltip is the
///     status's detail, such as an export error, as NMT's and BMT's status columns colour their captions. A status
///     without a severity, and a value that is not a status, keep the cell's own colour.
/// </summary>
/// <remarks>
///     The caption is the column's text (<see cref="TableColumn{TRow}.GetText" />), which for a <see cref="TableStatus" />
///     value is its caption; the colours come from <c>ItemTable.xaml</c> until the owner's mock-ups replace them. Use on
///     the UI thread.
/// </remarks>
internal static class ItemTableStatusCell
{
    /// <summary>Colours a status cell for its value.</summary>
    /// <param name="cell">The cell's text, already showing the caption.</param>
    /// <param name="value">The column's value for the row.</param>
    /// <param name="styles">The table's look.</param>
    /// <returns>The status's detail for the cell's tooltip, or null.</returns>
    internal static string? Paint(TextBlock cell, object? value, ItemTableStyles styles)
    {
        if (value is TableStatus status && SeverityBrush(status.Severity, styles) is { } brush)
        {
            cell.Foreground = brush;
        }
        else
        {
            cell.ClearValue(TextBlock.ForegroundProperty);
        }

        return value is TableStatus { Detail: { Length: > 0 } detail } ? detail : null;
    }

    /// <summary>The caption colour of a severity, or null for the cell's own colour.</summary>
    /// <param name="severity">The status's severity.</param>
    /// <param name="styles">The table's look.</param>
    private static Brush? SeverityBrush(TableStatusSeverity severity, ItemTableStyles styles) => severity switch
    {
        TableStatusSeverity.Working => styles.StatusWorking,
        TableStatusSeverity.Success => styles.StatusSuccess,
        TableStatusSeverity.Warning => styles.StatusWarning,
        TableStatusSeverity.Error => styles.StatusError,
        _ => null
    };
}
