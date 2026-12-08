// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The table's expansion commands. A row's chevron, a section header's click or Enter, and the Left and Right keys
///     expand or collapse one row; Expand all and Collapse all work on every row, as methods and as two labelled commands an application
///     places in its own menu, as NMT's Textures Options menu holds them (TextureTab.xaml:49-57).
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Expand all opens every expandable row, loading children as it goes, and the rows appear as they load. Collapse
///     all, another Expand all or the end of the binding stops it; the rows it reached stay expanded. A table that does
///     not expand rows offers neither command. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableExpansion<TRow> : IDisposable where TRow : class
{
    private readonly TableProjection<TRow> _projection;
    private CancellationTokenSource? _run;
    private bool _stopped;

    /// <summary>Creates the commands of one binding.</summary>
    /// <param name="projection">The shown rows.</param>
    /// <param name="localization">The window's localization, for the commands' labels.</param>
    internal ItemTableExpansion(TableProjection<TRow> projection, LocalizationController localization)
    {
        _projection = projection;
        ExpandAllCommand = CreateCommand(localization, "Table.ExpandAll");
        ExpandAllCommand.ExecuteRequested += ExpandAll_ExecuteRequested;
        CollapseAllCommand = CreateCommand(localization, "Table.CollapseAll");
        CollapseAllCommand.ExecuteRequested += CollapseAll_ExecuteRequested;
    }

    /// <summary>Expand all, labelled from the catalog; it can run while the table expands rows.</summary>
    internal XamlUICommand ExpandAllCommand { get; }

    /// <summary>Collapse all, labelled from the catalog; it can run while the table expands rows.</summary>
    internal XamlUICommand CollapseAllCommand { get; }

    /// <summary>Whether the binding is live and its table expands rows.</summary>
    private bool Enabled => !_stopped && _projection.Options.Expansion != TableExpansion.None;

    /// <summary>Expands a collapsed row, or collapses an expanded one: a chevron or section header click.</summary>
    /// <param name="row">The row the click was on.</param>
    internal void Toggle(TableRow<TRow> row)
    {
        if (row.IsExpanded)
        {
            Collapse(row);
        }
        else
        {
            Expand(row);
        }
    }

    /// <summary>Expands a shown, collapsed, expandable row, loading its children the first time.</summary>
    /// <param name="row">The row.</param>
    /// <returns>Whether the row starts expanding.</returns>
    internal bool Expand(TableRow<TRow> row)
    {
        if (!Enabled || !row.CanExpand || row.IsExpanded || _projection.IndexOf(row) < 0)
        {
            return false;
        }

        // A failed load collapses the row and is reported by the projection's LoadFailed.
        _ = _projection.ExpandAsync(row.Item);
        return true;
    }

    /// <summary>Collapses a shown, expanded row; its loaded children are kept.</summary>
    /// <param name="row">The row.</param>
    /// <returns>Whether the row collapsed.</returns>
    internal bool Collapse(TableRow<TRow> row)
    {
        return Enabled && row.IsExpanded && _projection.IndexOf(row) >= 0 && _projection.Collapse(row.Item);
    }

    /// <summary>Expand all: expands every expandable row at every depth, stopping a previous Expand all first.</summary>
    /// <param name="cancellationToken">The caller's stop; the rows already expanded stay expanded.</param>
    /// <returns>Completion once every row is expanded or the run was stopped.</returns>
    /// <exception cref="OperationCanceledException">The caller's token was cancelled.</exception>
    internal async Task ExpandAllAsync(CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return;
        }

        var run = Restart();
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(run.Token, cancellationToken);
            await _projection.ExpandAllAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Collapse all, another Expand all or the end of the binding stopped this run.
        }
        finally
        {
            if (ReferenceEquals(_run, run))
            {
                _run = null;
            }

            run.Dispose();
        }
    }

    /// <summary>Collapse all: stops a running Expand all and collapses every row; loaded children are kept.</summary>
    internal void CollapseAll()
    {
        if (!Enabled)
        {
            return;
        }

        _run?.Cancel();
        _projection.CollapseAll();
    }

    /// <summary>Stops a running Expand all and disables both commands when the binding ends. Repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        if (_run is { } run)
        {
            // The run's own end disposes its token source again, which is harmless.
            _run = null;
            run.Cancel();
            run.Dispose();
        }

        ExpandAllCommand.NotifyCanExecuteChanged();
        CollapseAllCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Stops the running Expand all, if any, and starts the token of a new one.</summary>
    /// <returns>The new run's token source, which the run disposes.</returns>
    private CancellationTokenSource Restart()
    {
        _run?.Cancel();
        _run = new CancellationTokenSource();
        return _run;
    }

    /// <summary>A command labelled from the catalog that can run while the table expands rows.</summary>
    /// <param name="localization">The window's localization.</param>
    /// <param name="key">The label's catalog key.</param>
    private XamlUICommand CreateCommand(LocalizationController localization, string key)
    {
        var command = new XamlUICommand();
        localization.Bind(command, XamlUICommand.LabelProperty, key);
        command.CanExecuteRequested += Command_CanExecuteRequested;
        return command;
    }

    /// <summary>Runs Expand all from a menu; nothing waits for it, and it reports nothing.</summary>
    /// <param name="sender">The command.</param>
    /// <param name="args">Unused.</param>
    private void ExpandAll_ExecuteRequested(XamlUICommand sender, ExecuteRequestedEventArgs args)
    {
        _ = ExpandAllAsync(CancellationToken.None);
    }

    /// <summary>Runs Collapse all from a menu.</summary>
    /// <param name="sender">The command.</param>
    /// <param name="args">Unused.</param>
    private void CollapseAll_ExecuteRequested(XamlUICommand sender, ExecuteRequestedEventArgs args) => CollapseAll();

    /// <summary>Lets both commands run while the binding is live and its table expands rows.</summary>
    /// <param name="sender">The command.</param>
    /// <param name="args">Receives whether it can run.</param>
    private void Command_CanExecuteRequested(XamlUICommand sender, CanExecuteRequestedEventArgs args)
    {
        args.CanExecute = Enabled;
    }
}
