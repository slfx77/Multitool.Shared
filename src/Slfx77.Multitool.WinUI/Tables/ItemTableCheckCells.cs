// SPDX-License-Identifier: 0BSD

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The check column's cells: each row's check box and the header's check-all box, over the projection's
///     <see cref="TableChecks{TRow}" />. A row's box shows the row's published check, is enabled only while it can be
///     changed, and says why not in its tooltip; a row that cannot be checked and has no reason shows no box, as BMT
///     hides the box of a file it cannot export. The header box shows whether every shown checkable row is checked,
///     none is or some are, and checks or clears exactly those rows, as OTV's catalog header does. In a tree
///     (<see cref="TableCheckMode.Tree" />) a parent's box shows mixed while its children differ, and checking it checks
///     every row below it, as BMT's asset tree does; so while a search or filter narrows the rows, the header box and
///     Select all leave out a shown row that can expand, whose check would cover the rows the filter hides, as BMT's
///     Select all leaves out a shown folder then.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Checks are attached through <see cref="Attach" /> so the header follows them. A click on a box whose row or source
///     opening has gone changes nothing; the box always returns to the published check. Space on a focused box toggles it
///     as any check box does, and Space on the focused row toggles the row through <see cref="Toggle" />. Use on the UI
///     thread.
/// </remarks>
internal sealed class ItemTableCheckCells<TRow> where TRow : class
{
    private readonly TableCheckAll _checkAll;
    private readonly LocalizationController _localization;
    private readonly string _prefix;
    private readonly TableProjection<TRow> _projection;
    private readonly ItemTableStyles _styles;
    private TableChecks<TRow>? _followed;
    private CheckBox? _header;
    private bool _stopped;

    /// <summary>Creates the check cells of one binding.</summary>
    /// <param name="projection">The rows and their checks.</param>
    /// <param name="checkAll">Whether the check column's header holds a check-all box.</param>
    /// <param name="styles">The table's look.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The table's automation identity.</param>
    internal ItemTableCheckCells(TableProjection<TRow> projection, TableCheckAll checkAll, ItemTableStyles styles,
        LocalizationController localization, string prefix)
    {
        _projection = projection;
        _checkAll = checkAll;
        _styles = styles;
        _localization = localization;
        _prefix = prefix;
    }

    /// <summary>Attaches checks for a source opening and follows them in the header.</summary>
    /// <param name="snapshot">The source opening the rows belong to.</param>
    /// <param name="exportIdentity">A row's export identity, or null for a row nothing is exported for.</param>
    /// <returns>The checks.</returns>
    internal TableChecks<TRow> Attach(BrowserSnapshot snapshot, Func<TRow, AssetReference?> exportIdentity)
    {
        var checks = _projection.AttachChecks(snapshot, exportIdentity);
        Follow(checks);
        return checks;
    }

    /// <summary>
    ///     Removes the checks; every row then publishes that it cannot be checked, so its box hides (BMT shows a box only
    ///     where a row can be checked) and the check-all box clears and disables.
    /// </summary>
    internal void Detach()
    {
        _projection.DetachChecks();
        Follow(null);
    }

    /// <summary>
    ///     Checks or clears a shown row as a click on its box does: an unchecked row is checked and a checked one cleared,
    ///     with every row below it in a tree. A mixed tree row clears, as BMT's and OTV's trees do; a mixed section header
    ///     checks its section, as the Shared gallery's group header does.
    /// </summary>
    /// <param name="row">The shown row.</param>
    /// <returns>Whether the row was checked or cleared; false when it cannot be checked.</returns>
    internal bool Toggle(TableRow<TRow> row)
    {
        if (Usable() is not { } checks || !row.CanCheck || _projection.IndexOf(row) < 0)
        {
            return false;
        }

        checks.SetChecked(row.Item, NextCheck(row));
        return true;
    }

    /// <summary>
    ///     Select all: checks every row of the source, shown or hidden, as BMT's Select all does; while a search or
    ///     filter narrows the rows, only the shown ones the header box would check (the owner's choice of December 7,
    ///     "Only the items the search and filters show").
    /// </summary>
    internal void SelectAll()
    {
        if (Usable() is not { } checks)
        {
            return;
        }

        if (!_projection.IsFiltered)
        {
            checks.SelectAll();
            return;
        }

        var targets = Targets().Select(row => row.Item).ToArray();
        if (targets.Length > 0)
        {
            checks.SetChecked(targets, true);
        }
    }

    /// <summary>Clear selection: clears every check, shown, hidden or remembered.</summary>
    internal void SelectNone() => Usable()?.SelectNone();

    /// <summary>Stops following the checks when the binding is disposed.</summary>
    internal void Stop()
    {
        _stopped = true;
        Follow(null);
        ReleaseHeaderCell();
    }

    /// <summary>Creates a row's check cell: a hit-testable holder, so a disabled box still shows its reason, and the box.</summary>
    /// <returns>The cell.</returns>
    internal Border CreateRowCell()
    {
        var box = new CheckBox { Style = _styles.CheckBox, IsThreeState = false };
        AutomationProperties.SetAutomationId(box, _prefix + ".Check");
        box.Click += RowBox_Click;
        return new Border
        {
            Background = new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = box
        };
    }

    /// <summary>Shows a row's published check in its cell.</summary>
    /// <param name="cell">A cell from <see cref="CreateRowCell" />.</param>
    /// <param name="row">The shown row.</param>
    /// <param name="name">The row's name, the box's accessible name.</param>
    internal static void ShowRowCell(Border cell, TableRow<TRow> row, string name)
    {
        if (cell.Child is not CheckBox box)
        {
            return;
        }

        box.IsChecked = row.CheckState;
        box.IsEnabled = row.CanCheck;
        cell.Visibility = ShowsBox(row) ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(box, name);
        if (row.CheckBlockedReason is { } reason)
        {
            ToolTipService.SetToolTip(cell, reason);
            AutomationProperties.SetHelpText(box, reason);
        }
        else
        {
            cell.ClearValue(ToolTipService.ToolTipProperty);
            box.ClearValue(AutomationProperties.HelpTextProperty);
        }
    }

    /// <summary>Whether a row's cell shows its box: while the row can be checked, or says why it cannot.</summary>
    /// <param name="row">The shown row.</param>
    internal static bool ShowsBox(TableRow<TRow> row) => row.CanCheck || row.CheckBlockedReason is not null;

    /// <summary>The check column's header cell: the check-all box when the options ask for it, else nothing.</summary>
    /// <returns>The box, or null.</returns>
    internal CheckBox? CreateHeaderCell()
    {
        ReleaseHeaderCell();
        if (_checkAll != TableCheckAll.Header || _stopped)
        {
            return null;
        }

        var box = new CheckBox { Style = _styles.CheckBox, IsThreeState = false };
        AutomationProperties.SetAutomationId(box, _prefix + ".CheckAll");
        _localization.Bind(box, AutomationProperties.NameProperty, "Table.CheckAll");
        _localization.Bind(box, ToolTipService.ToolTipProperty, "Table.CheckAll");
        box.Click += HeaderBox_Click;
        _header = box;
        RefreshHeader();
        return box;
    }

    /// <summary>Forgets the header box when the header is rebuilt or cleared.</summary>
    internal void ReleaseHeaderCell()
    {
        if (_header is { } box)
        {
            box.Click -= HeaderBox_Click;
        }

        _header = null;
    }

    /// <summary>Shows the combined check of the rows the header box checks, enabled while there is one.</summary>
    internal void RefreshHeader()
    {
        if (_header is not { } box)
        {
            return;
        }

        var usable = Usable() is not null;
        var anyCheckable = usable && Targets().Any();
        box.IsEnabled = anyCheckable;
        box.IsChecked = anyCheckable ? Combined() : false;
    }

    /// <summary>The attached checks while their source opening is current and this binding follows them.</summary>
    private TableChecks<TRow>? Usable()
    {
        return !_stopped && _followed is { } checks && ReferenceEquals(_projection.Checks, checks) &&
               !checks.Snapshot.CancellationToken.IsCancellationRequested
            ? checks
            : null;
    }

    /// <summary>Follows another attachment of checks, or none.</summary>
    /// <param name="checks">The attached checks, or null.</param>
    private void Follow(TableChecks<TRow>? checks)
    {
        if (_followed is { } previous)
        {
            previous.Changed -= Checks_Changed;
        }

        _followed = checks;
        if (checks is not null)
        {
            checks.Changed += Checks_Changed;
        }

        RefreshHeader();
    }

    /// <summary>
    ///     The rows the header box and a filtered Select all check: the shown checkable rows, less, while a search or
    ///     filter narrows a tree, those that can expand, whose check would also cover the rows the filter hides.
    /// </summary>
    private IEnumerable<TableRow<TRow>> Targets()
    {
        var narrowedTree = _projection.Options.Checks == TableCheckMode.Tree && _projection.IsFiltered;
        return _projection.Rows.Where(row => row.CanCheck && !(narrowedTree && row.CanExpand));
    }

    /// <summary>
    ///     The check a click or Space gives a row: an unchecked row is checked and a checked one cleared; a mixed row
    ///     clears, except a section header, which checks its section.
    /// </summary>
    /// <param name="row">The shown row.</param>
    private bool NextCheck(TableRow<TRow> row) =>
        ItemTableTreeCells<TRow>.IsSectionHeader(_projection.Options.Expansion, row)
            ? row.CheckState != true
            : row.CheckState == false;

    /// <summary>The combined check of the rows the header box checks: true when all are checked, false when none is, else null.</summary>
    private bool? Combined()
    {
        var anyChecked = false;
        var anyClear = false;
        foreach (var row in Targets())
        {
            switch (row.CheckState)
            {
                case true:
                    anyChecked = true;
                    break;
                case false:
                    anyClear = true;
                    break;
                default:
                    return null;
            }

            if (anyChecked && anyClear)
            {
                return null;
            }
        }

        return anyChecked;
    }

    /// <summary>Shows the header again after the checks changed; the rows' own boxes follow their published checks.</summary>
    /// <param name="sender">The checks.</param>
    /// <param name="args">Unused.</param>
    private void Checks_Changed(object? sender, EventArgs args) => RefreshHeader();

    /// <summary>Checks or clears the clicked row as <see cref="Toggle" /> does, then shows its published check.</summary>
    /// <param name="sender">A row's box.</param>
    /// <param name="args">Unused.</param>
    private void RowBox_Click(object sender, RoutedEventArgs args)
    {
        if (sender is not CheckBox box || box.DataContext is not TableRow<TRow> row)
        {
            return;
        }

        try
        {
            if (box.IsLoaded && Usable() is { } checks && row.CanCheck && _projection.IndexOf(row) >= 0)
            {
                checks.SetChecked(row.Item, NextCheck(row));
            }
        }
        finally
        {
            box.IsChecked = row.CheckState;
        }
    }

    /// <summary>Checks the header box's rows unless all are checked already, in which case it clears them.</summary>
    /// <param name="sender">The header box.</param>
    /// <param name="args">Unused.</param>
    private void HeaderBox_Click(object sender, RoutedEventArgs args)
    {
        try
        {
            if (Usable() is { } checks)
            {
                var targets = Targets().Select(row => row.Item).ToArray();
                if (targets.Length > 0)
                {
                    checks.SetChecked(targets, Combined() != true);
                }
            }
        }
        finally
        {
            RefreshHeader();
        }
    }
}
