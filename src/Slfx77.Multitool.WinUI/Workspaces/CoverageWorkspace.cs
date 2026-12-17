// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A stretch of a file that no known structure covers.</summary>
/// <param name="Index">Its number, from 1.</param>
/// <param name="Offset">Where it starts.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="Classification">What its bytes look like.</param>
/// <param name="Recoverable">What could be recovered from it, or null.</param>
/// <param name="Evidence">What points to that, or null.</param>
/// <param name="Context">What lies around it, or null.</param>
public sealed record CoverageGap(int Index, long Offset, long Size, string Classification, string? Recoverable = null, string? Evidence = null, string? Context = null);

/// <summary>How much of a file is understood: the totals at the left and every gap in a table.</summary>
public sealed partial class CoverageWorkspace : UserControl, IDisposable
{
    private readonly WorkspaceColumns _columns;
    private readonly ItemTable _table = new();

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="totals">The tables of totals, top to bottom.</param>
    /// <param name="gaps">The gaps, in file order.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public CoverageWorkspace(LocalizationController localization, IReadOnlyList<FigureTable> totals, IReadOnlyList<CoverageGap> gaps, string automationPrefix = "Coverage")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(totals);
        ArgumentNullException.ThrowIfNull(gaps);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        var list = new StackPanel();
        foreach (var table in totals)
        {
            list.Children.Add(table);
        }
        var left = new WorkspacePane
        {
            Body = new ScrollViewer { Content = list, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };

        var binding = _table.Bind(
            [
                new TableColumn<CoverageGap>("index", "Coverage.Index", TableColumnKind.Number, static gap => gap.Index) { Width = 81 },
                new TableColumn<CoverageGap>("offset", "Coverage.Offset", TableColumnKind.Text, static gap => gap.Offset)
                {
                    Width = 132, Text = static gap => "0x" + gap.Offset.ToString("X8", CultureInfo.InvariantCulture)
                },
                new TableColumn<CoverageGap>("size", "Coverage.Size", TableColumnKind.Bytes, static gap => gap.Size)
                {
                    Width = 87, Text = gap => SizeText.Format(gap.Size, localization.Language.Catalog)
                },
                new TableColumn<CoverageGap>("classification", "Coverage.Classification", TableColumnKind.Text, static gap => gap.Classification) { Width = 135 },
                new TableColumn<CoverageGap>("recoverable", "Coverage.Recoverable", TableColumnKind.Text, static gap => gap.Recoverable) { Width = 124 },
                new TableColumn<CoverageGap>("evidence", "Coverage.Evidence", TableColumnKind.Text, static gap => gap.Evidence) { Width = 99, ToolTip = static gap => gap.Evidence },
                new TableColumn<CoverageGap>("context", "Coverage.Context", TableColumnKind.Text, static gap => gap.Context) { Star = true, Width = 1, MinWidth = 240, ToolTip = static gap => gap.Context }
            ], new Rows(gaps), new TableOptions { Selection = TableSelection.One, DefaultSort = new TableSort("index", true) }, localization,
            searchFields: static gap => [gap.Classification, gap.Recoverable, gap.Evidence, gap.Context]);
        binding.SelectionChanged += (_, gap) =>
        {
            if (gap is not null)
            {
                GapOpened?.Invoke(this, gap);
            }
        };
        AutomationProperties.SetAutomationId(_table, automationPrefix + ".Gaps");
        var title = WorkspacePane.Title(string.Empty);
        localization.BindShared(title, TextBlock.TextProperty, "Coverage.Gaps");
        var main = new WorkspacePane { Header = title, Body = _table };
        main.UseCanvas();
        _columns = new WorkspaceColumns(left, main, null, new WorkspaceColumnSizes(List: 350, Main: 713, ListMinimum: 260));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
    }

    /// <summary>Raised when a gap is chosen, to show its bytes.</summary>
    public event EventHandler<CoverageGap>? GapOpened;

    /// <summary>Stops resizing and retires the table.</summary>
    public void Dispose()
    {
        _columns.Dispose();
        _table.Dispose();
    }

    private sealed class Rows(IReadOnlyList<CoverageGap> gaps) : ITableRows<CoverageGap>
    {
        public IReadOnlyList<CoverageGap> Roots => gaps;
        public bool CanExpand(CoverageGap row) => false;
        public ValueTask<IReadOnlyList<CoverageGap>> ChildrenAsync(CoverageGap row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<CoverageGap>>([]);
        public bool CanCheck(CoverageGap row) => false;
        public string? CheckBlockedReason(CoverageGap row) => null;
        public TableStatus? Status(CoverageGap row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
