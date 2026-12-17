// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Reports a row whose children failed to load; the row has collapsed and loads again when next expanded.</summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
public sealed class TableLoadFailedEventArgs<TRow> : EventArgs where TRow : class
{
    /// <summary>Reports one failed load.</summary>
    /// <param name="row">The row whose children failed to load.</param>
    /// <param name="error">The failure.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public TableLoadFailedEventArgs(TRow row, Exception error)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(error);
        Row = row;
        Error = error;
    }

    /// <summary>The row whose children failed to load.</summary>
    public TRow Row { get; }

    /// <summary>The failure.</summary>
    public Exception Error { get; }
}
