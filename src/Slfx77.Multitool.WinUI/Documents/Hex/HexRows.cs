// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The part of the byte view that shows the rows: the preview's plain columns, or the full document's table.</summary>
internal abstract class HexRows : UserControl
{
    /// <summary>The number of whole rows the area holds.</summary>
    public int VisibleRows { get; private set; } = HexNavigator.DefaultVisibleRows;

    /// <summary>How many more rows are read for the last one, which the area may cut.</summary>
    public virtual int PartialRows => 0;

    /// <summary>Whether the text column takes the color of its region, as the bytes do.</summary>
    public virtual bool TintsText => false;

    /// <summary>Raised when the area holds another number of rows.</summary>
    public event EventHandler? VisibleRowsChanged;

    public abstract void Initialize(LocalizationController localization, string automationPrefix, HexViewTheme theme);

    public abstract void ShowAscii(bool visible);

    public abstract void Show(string offsetColumn, IReadOnlyList<HexRun> hexRuns, IReadOnlyList<HexRun> asciiRuns);

    public abstract void Clear();

    public abstract bool CopySelection();

    public abstract bool IsColumn(object? element);

    public abstract bool ScrollSideways(int delta);

    public abstract void ShowBytes(long offset, int length);

    protected void SetVisibleRows(int rows)
    {
        if (rows == VisibleRows)
        {
            return;
        }

        VisibleRows = rows;
        VisibleRowsChanged?.Invoke(this, EventArgs.Empty);
    }
}
