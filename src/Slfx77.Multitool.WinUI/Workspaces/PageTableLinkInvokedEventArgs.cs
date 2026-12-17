// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Names the link a person opened in a <see cref="PageTable" />.</summary>
/// <param name="row">The row's place in the rows the table shows.</param>
/// <param name="column">The column's place from the left.</param>
public sealed class PageTableLinkInvokedEventArgs(int row, int column) : EventArgs
{
    /// <summary>The row's place in the rows the table shows.</summary>
    public int Row { get; } = row;

    /// <summary>The column's place from the left.</summary>
    public int Column { get; } = column;
}
