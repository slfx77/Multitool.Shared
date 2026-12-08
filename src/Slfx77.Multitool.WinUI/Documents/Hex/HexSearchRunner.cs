// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     Runs the hex view's search steps one after another off the UI thread, with progress, cancel and the search bar's
///     and status line's results (BMT Raw View's search panel plus AWE Contents' statuses and Cancel).
/// </summary>
/// <remarks>
///     <para>
///         A step reads the query, hex mode and case rule from the search bar when it starts and runs the session's
///         <see cref="HexSearchController" />. Each step waits for the one before it, which a new step cancels first,
///         so two scans never run at once; a scan's reads may overlap the view's page reads, as IByteSource allows. A
///         step whose session retired, or that a later step superseded, changes nothing when it ends. Steps are tracked
///         by their session, so the source is disposed only after its scan stopped.
///     </para>
///     <para>
///         Statuses: <see cref="HexViewStatus.Searching" />, then <see cref="HexViewStatus.Found" /> with the match's
///         offset as the offset column shows it (with the layout's offset base, like the position line and the offset
///         box), <see cref="HexViewStatus.NotFound" />, <see cref="HexViewStatus.InvalidPattern" /> with the reason
///         (and the bar's Invalid hex note for a hex query), <see cref="HexViewStatus.Canceled" /> (also when hiding
///         the view canceled it, so the user sees why on return), or <see cref="HexViewStatus.Failed" />, which is also
///         reported. Use on the view's UI thread.
///     </para>
/// </remarks>
internal sealed class HexSearchRunner
{
    private readonly Action _finished;
    private readonly HexSearchPanel _panel;
    private readonly Action<Exception> _report;
    private readonly Action<long, int> _showMatch;
    private readonly HexPositionLine _status;
    private CancellationTokenSource? _cancellation;
    private long _request;

    /// <summary>Reports into the view's parts, all borrowed.</summary>
    /// <param name="panel">The search bar: query, options, results and progress.</param>
    /// <param name="status">The status line.</param>
    /// <param name="showMatch">Highlights a match (offset, length) and goes there through the history.</param>
    /// <param name="finished">Called when the latest step ended; the view refreshes and draws deferred pages.</param>
    /// <param name="report">Receives search failures; it must not throw.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public HexSearchRunner(HexSearchPanel panel, HexPositionLine status, Action<long, int> showMatch,
        Action finished, Action<Exception> report)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(showMatch);
        ArgumentNullException.ThrowIfNull(finished);
        ArgumentNullException.ThrowIfNull(report);
        _panel = panel;
        _status = status;
        _showMatch = showMatch;
        _finished = finished;
        _report = report;
    }

    /// <summary>Whether the latest step still runs.</summary>
    public bool IsSearching { get; private set; }

    /// <summary>The latest step; the view drains it before disposing its sources. It never faults.</summary>
    public Task Work { get; private set; } = Task.CompletedTask;

    /// <summary>Starts a step: the next or previous match of the search bar's query, scanning when it is new.</summary>
    /// <param name="session">The shown source's session.</param>
    /// <param name="encoding">The text encoding.</param>
    /// <param name="fromOffset">Where a new query starts: the view's current offset.</param>
    /// <param name="backward">Whether to step to the previous match.</param>
    /// <exception cref="ArgumentNullException">The session is null.</exception>
    public void Start(HexSourceSession session, AssetContentEncoding encoding, long fromOffset, bool backward)
    {
        ArgumentNullException.ThrowIfNull(session);
        Cancel();
        var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        var request = ++_request;
        IsSearching = true;
        _panel.ClearResult();
        _panel.SetSearching(true);
        _status.Settle(HexViewStatus.Searching);
        var length = session.Layout.Length;
        var progress = new Progress<long>(offset =>
        {
            if (IsCurrent(session, request))
            {
                _panel.ShowProgress(offset, length);
            }
        });
        var query = new HexSearchQuery(_panel.Query, _panel.IsHexMode, encoding, _panel.MatchCase);
        Work = StepAsync(Work, session, query, fromOffset, backward, progress, cancellation, request);
        session.Track(Work);
    }

    /// <summary>
    ///     Cancels the step in flight; it settles <see cref="HexViewStatus.Canceled" /> if its source is still shown.
    /// </summary>
    public void Cancel()
    {
        _cancellation?.Cancel();
        _cancellation = null;
    }

    /// <summary>Runs one step after the one before it and shows its result.</summary>
    private async Task StepAsync(Task previous, HexSourceSession session, HexSearchQuery query, long fromOffset,
        bool backward, IProgress<long> progress, CancellationTokenSource cancellation, long request)
    {
        var token = cancellation.Token;
        try
        {
            await HexSourceRetirement.DrainAsync(previous);
            token.ThrowIfCancellationRequested();
            var search = session.Search;
            var found = await search.FindAsync(session.Source, query.Text, query.Hex, query.Encoding,
                query.MatchCase, backward, fromOffset, progress, token);
            if (!IsCurrent(session, request))
            {
                return;
            }

            if (!found)
            {
                _panel.ShowNoResults();
                _status.Settle(HexViewStatus.NotFound);
                return;
            }

            _panel.ShowResult(search.MatchNumber, search.KnownTotal, search.IsCapped);
            _status.Settle(HexViewStatus.Found, session.Layout.ShownOffset(search.MatchOffset));
            _showMatch(search.MatchOffset, search.MatchLength);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested ||
                                                 session.Source.SourceCancellation.IsCancellationRequested)
        {
            if (IsCurrent(session, request))
            {
                _status.Settle(HexViewStatus.Canceled);
            }
        }
        catch (Exception error) when (error is FormatException or ArgumentException)
        {
            if (IsCurrent(session, request))
            {
                if (error is FormatException)
                {
                    _panel.ShowInvalidHex();
                }

                _status.Settle(HexViewStatus.InvalidPattern, error.Message);
            }
        }
        catch (Exception error)
        {
            if (IsCurrent(session, request))
            {
                _status.Settle(HexViewStatus.Failed, error.Message);
                _report(error);
            }
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                _cancellation = null;
            }

            cancellation.Dispose();
            if (request == _request)
            {
                IsSearching = false;
                _panel.SetSearching(false);
                _finished();
            }
        }
    }

    /// <summary>Whether a step is the latest and its session is still shown.</summary>
    private bool IsCurrent(HexSourceSession session, long request) => request == _request && !session.IsRetired;
}
