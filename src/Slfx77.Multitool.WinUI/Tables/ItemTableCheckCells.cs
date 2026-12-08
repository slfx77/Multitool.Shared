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
///     none is or some are, and checks or clears exactly those rows, as OTV's catalog header does.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Checks are attached through <see cref="Attach" /> so the header follows them. A click on a box whose row or source
///     opening has gone changes nothing; the box always returns to the published check. Space on a focused box toggles it
///     as any check box does; the row-level keys come with the table's keyboard handling. Use on the UI thread.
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
        cell.Visibility = row.CanCheck || row.CheckBlockedReason is not null ? Visibility.Visible : Visibility.Collapsed;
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

    /// <summary>Shows the shown rows' combined check in the header box, enabled while one of them can be checked.</summary>
    internal void RefreshHeader()
    {
        if (_header is not { } box)
        {
            return;
        }

        var usable = Usable() is not null;
        var anyCheckable = usable && _projection.Rows.Any(row => row.CanCheck);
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

    /// <summary>The shown checkable rows' combined check: true when all are checked, false when none is, else null.</summary>
    private bool? Combined()
    {
        var anyChecked = false;
        var anyClear = false;
        foreach (var row in _projection.Rows)
        {
            if (!row.CanCheck)
            {
                continue;
            }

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

    /// <summary>Checks or clears the clicked row, then shows its published check.</summary>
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
                checks.SetChecked(row.Item, box.IsChecked);
            }
        }
        finally
        {
            box.IsChecked = row.CheckState;
        }
    }

    /// <summary>Checks every shown checkable row unless all are checked already, in which case it clears them.</summary>
    /// <param name="sender">The header box.</param>
    /// <param name="args">Unused.</param>
    private void HeaderBox_Click(object sender, RoutedEventArgs args)
    {
        try
        {
            if (Usable() is { } checks)
            {
                var targets = _projection.Rows.Where(row => row.CanCheck).Select(row => row.Item).ToArray();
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
