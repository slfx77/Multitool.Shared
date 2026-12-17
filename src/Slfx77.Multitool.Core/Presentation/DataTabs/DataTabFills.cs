// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Presentation/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>
///     The fill bookkeeping of a Data tab host: which tabs are filled for the current source, which fills are running,
///     and the cancellation of fills a new source or a reset makes stale. It replaces BMT's per-tab populated flags and
///     the checks in its sub-tab selection handler with one rule for every tab.
/// </summary>
/// <remarks>
///     <para>
///         A tab fills once per source: <see cref="FillAsync" /> runs the application's fill only while the source is
///         ready (<see cref="MarkSourceReady" />) and the tab is neither filled nor filling. A request for a tab whose
///         fill is running joins that fill, and one for a filled tab ends at once as filled, so a caller can always
///         wait for a tab's content. A fill that throws leaves the tab <see cref="DataTabFillState.Failed" />, including
///         one that throws <see cref="OperationCanceledException" /> of its own; a fill stopped through this ledger
///         leaves it <see cref="DataTabFillState.Unfilled" />. Either way the next request fills it again.
///     </para>
///     <para>
///         <see cref="ResetSource" /> cancels every running fill, forgets every filled tab and closes the source until it
///         is marked ready again; <see cref="ResetSourceAsync" /> does the same and then waits until every cancelled fill
///         has ended, so the application can dispose the source they read. <see cref="ResetTab" /> unfills one tab and
///         <see cref="Cancel" /> only stops a tab's running fill. A cancelled fill that still finishes is discarded, so a
///         late result never marks a tab of the new source filled. A new fill of a tab waits until that tab's previous
///         fill has finished, so a fill that ignores its token cannot write into the tab's view after the fill that
///         replaced it.
///     </para>
///     <para>
///         Use on one thread, the host's UI thread. The fill runs where <see cref="FillAsync" /> is called and continues
///         on that thread's synchronization context.
///     </para>
/// </remarks>
public sealed class DataTabFills
{
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _filled = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RunningFill> _running = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Task> _settling = new(StringComparer.Ordinal);

    /// <summary>Whether a source is ready to fill tabs from; false until <see cref="MarkSourceReady" />.</summary>
    public bool IsSourceReady { get; private set; }

    /// <summary>Where a tab's fill stands for the current source.</summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>The tab's state; a tab never asked about is <see cref="DataTabFillState.Unfilled" />.</returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public DataTabFillState StateOf(string key)
    {
        DataTabKeys.Validate(key, nameof(key));
        if (_running.ContainsKey(key))
        {
            return DataTabFillState.Filling;
        }

        if (_filled.Contains(key))
        {
            return DataTabFillState.Filled;
        }

        return _failed.Contains(key) ? DataTabFillState.Failed : DataTabFillState.Unfilled;
    }

    /// <summary>Whether a request to fill the tab would start a new fill now.</summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>True when the source is ready and the tab is neither filled nor filling.</returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public bool CanBegin(string key)
    {
        DataTabKeys.Validate(key, nameof(key));
        return IsSourceReady && !_running.ContainsKey(key) && !_filled.Contains(key);
    }

    /// <summary>Opens the current source: from now on a tab fills on request.</summary>
    public void MarkSourceReady()
    {
        IsSourceReady = true;
    }

    /// <summary>
    ///     Fills a tab once for the current source, or joins the fill that is running. A new fill makes the tab
    ///     <see cref="DataTabFillState.Filling" /> as soon as this returns; the fill itself starts at once, or once the
    ///     tab's previous, cancelled fill has finished.
    /// </summary>
    /// <param name="key">The tab's key.</param>
    /// <param name="fill">
    ///     The application's fill; it should stop and stop writing to its view once its token is cancelled. It is not
    ///     called when the request joins a running fill or the tab is already filled.
    /// </param>
    /// <returns>
    ///     How the request ended: the running fill's result for a tab that is filling, <see cref="DataTabFillOutcome.Filled" />
    ///     at once for a filled tab, and <see cref="DataTabFillOutcome.NotStarted" /> at once while no source is ready.
    ///     It never faults: a failure of the fill is returned as <see cref="DataTabFillOutcome.Failed" />; only an
    ///     <see cref="OutOfMemoryException" /> of the fill faults it, after the tab is recorded as failed.
    /// </returns>
    /// <exception cref="ArgumentNullException">The fill is null.</exception>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public Task<DataTabFillResult> FillAsync(string key, Func<CancellationToken, Task> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        DataTabKeys.Validate(key, nameof(key));
        if (_running.TryGetValue(key, out var running))
        {
            return running.Completion.Task;
        }

        if (_filled.Contains(key))
        {
            return Task.FromResult(new DataTabFillResult(key, DataTabFillOutcome.Filled));
        }

        if (!IsSourceReady)
        {
            return Task.FromResult(new DataTabFillResult(key, DataTabFillOutcome.NotStarted));
        }

        var entry = new RunningFill();
        _running.Add(key, entry);
        _failed.Remove(key);
        _ = RunAsync(key, entry, fill);
        return entry.Completion.Task;
    }

    /// <summary>Stops a tab's running fill, as when the tab leaves the strip; its filled or failed state is kept.</summary>
    /// <param name="key">The tab's key.</param>
    /// <returns>True when a fill was running and is now cancelled; the tab is then unfilled.</returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    /// <exception cref="AggregateException">A callback registered on the fill's token failed.</exception>
    public bool Cancel(string key)
    {
        DataTabKeys.Validate(key, nameof(key));
        if (!_running.Remove(key, out var entry))
        {
            return false;
        }

        entry.Source.Cancel();
        return true;
    }

    /// <summary>Forgets one tab's fill for the current source: a running fill is cancelled and the tab is unfilled.</summary>
    /// <param name="key">The tab's key.</param>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    /// <exception cref="AggregateException">A callback registered on the fill's token failed.</exception>
    public void ResetTab(string key)
    {
        DataTabKeys.Validate(key, nameof(key));
        _filled.Remove(key);
        _failed.Remove(key);
        if (_running.Remove(key, out var entry))
        {
            entry.Source.Cancel();
        }
    }

    /// <summary>
    ///     Leaves the current source: every running fill is cancelled, every tab is unfilled, and no tab fills until
    ///     <see cref="MarkSourceReady" />. Use <see cref="ResetSourceAsync" /> to also wait for the cancelled fills.
    /// </summary>
    /// <exception cref="AggregateException">
    ///     A callback registered on a fill's token failed; every fill is still cancelled and the state still reset.
    /// </exception>
    public void ResetSource()
    {
        IsSourceReady = false;
        var running = _running.Values.ToArray();
        _running.Clear();
        _filled.Clear();
        _failed.Clear();
        List<Exception>? failures = null;
        foreach (var entry in running)
        {
            try
            {
                entry.Source.Cancel();
            }
            catch (AggregateException exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is not null)
        {
            throw new AggregateException("A callback on a cancelled Data tab fill failed.", failures);
        }
    }

    /// <summary>
    ///     Leaves the current source as <see cref="ResetSource" /> does, at once, then waits until every fill started so
    ///     far has ended, including fills that ignore their token. Await it before the source those fills read is
    ///     disposed or replaced, and when the view that shows them closes.
    /// </summary>
    /// <returns>
    ///     A task that completes once every fill has ended. It faults only with the <see cref="AggregateException" /> of a
    ///     failed token callback, and only after that wait.
    /// </returns>
    public async Task ResetSourceAsync()
    {
        try
        {
            ResetSource();
        }
        finally
        {
            // Settle tasks only ever complete successfully, so the wait itself never faults.
            await Task.WhenAll(_settling.Values.ToArray());
        }
    }

    /// <summary>Runs one fill after the tab's previous fill has finished, then records how it ended.</summary>
    /// <param name="key">The tab's key.</param>
    /// <param name="entry">The fill's running entry, already recorded for the key.</param>
    /// <param name="fill">The application's fill.</param>
    /// <returns>A task that ends with the fill; its outcome goes to the entry's completion.</returns>
    private async Task RunAsync(string key, RunningFill entry, Func<CancellationToken, Task> fill)
    {
        var settled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = _settling.GetValueOrDefault(key);
        _settling[key] = settled.Task;
        Exception? failure = null;
        DataTabFillResult result;
        try
        {
            var cancelled = false;
            try
            {
                if (previous is not null)
                {
                    // The previous fill's settle task only ever completes successfully.
                    await previous;
                }

                entry.Source.Token.ThrowIfCancellationRequested();
                await fill(entry.Source.Token);
            }
            catch (OperationCanceledException) when (entry.Source.IsCancellationRequested)
            {
                // Only a stop this ledger asked for is a cancellation; any other one is the fill's own failure.
                cancelled = true;
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            // Recorded before the settle task completes, so the tab's next fill never runs beside this bookkeeping.
            result = End(key, entry, failure, cancelled);
        }
        finally
        {
            // A source still running is never disposed: ending removes it first, and a reset removes it before it cancels.
            entry.Source.Dispose();
            if (_settling.TryGetValue(key, out var latest) && ReferenceEquals(latest, settled.Task))
            {
                _settling.Remove(key);
            }

            settled.SetResult();
        }

        if (failure is OutOfMemoryException)
        {
            entry.Completion.SetException(failure);
            return;
        }

        entry.Completion.SetResult(result);
    }

    /// <summary>Records a finished fill when it is still the tab's current fill; a stale one is discarded.</summary>
    /// <param name="key">The tab's key.</param>
    /// <param name="entry">The finished fill's entry, which identifies it.</param>
    /// <param name="failure">What the fill threw, or null.</param>
    /// <param name="cancelled">Whether the fill was cancelled through this ledger.</param>
    /// <returns>How the fill ended.</returns>
    private DataTabFillResult End(string key, RunningFill entry, Exception? failure, bool cancelled)
    {
        if (!_running.TryGetValue(key, out var current) || !ReferenceEquals(current, entry))
        {
            return new DataTabFillResult(key, DataTabFillOutcome.Cancelled);
        }

        _running.Remove(key);
        if (failure is not null)
        {
            _failed.Add(key);
            return new DataTabFillResult(key, DataTabFillOutcome.Failed, failure);
        }

        if (cancelled)
        {
            return new DataTabFillResult(key, DataTabFillOutcome.Cancelled);
        }

        _filled.Add(key);
        return new DataTabFillResult(key, DataTabFillOutcome.Filled);
    }

    /// <summary>One running fill: its cancellation, and the result every request for the tab waits on.</summary>
    private sealed class RunningFill
    {
        /// <summary>Cancels the fill; the ledger cancels it, and only the fill's own run disposes it.</summary>
        internal CancellationTokenSource Source { get; } = new();

        /// <summary>Completes with the fill's result, off the caller's stack.</summary>
        internal TaskCompletionSource<DataTabFillResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
