// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Names the link a person opened in a cell of an item table.</summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <param name="item">The application's row.</param>
/// <param name="columnId">The column's identity.</param>
public sealed class ItemTableLinkInvokedEventArgs<TRow>(TRow item, string columnId) : EventArgs where TRow : class
{
    /// <summary>The application's row.</summary>
    public TRow Item { get; } = item;

    /// <summary>The column's identity.</summary>
    public string ColumnId { get; } = columnId;
}
