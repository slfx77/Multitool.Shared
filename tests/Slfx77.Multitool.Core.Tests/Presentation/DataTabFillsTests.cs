// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation.DataTabs;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins the Data tab fill bookkeeping: a tab fills once per source on request, a request joins a running fill, a
///     reset source cancels, unfills and can be waited on, and a fill that fails or is cancelled leaves its tab
///     fillable, each against the near miss it rules out.
/// </summary>
/// <remarks>
///     Fills are held open by gates the test releases, so every state is read while the fill is known to be running or
///     known to have ended; nothing waits on a clock except the bound on each await. The ledger is single-threaded and
///     these tests have no single-threaded context, so gates are released one at a time and each fill is awaited
///     before the next gate opens.
/// </remarks>
public sealed class DataTabFillsTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>No tab fills before the source is marked ready, and the request leaves the tab unfilled.</summary>
    /// <remarks>Near miss: filling during a load would read a half-loaded source, as BMT guards with its pipeline phase.</remarks>
    [Fact]
    public async Task NothingFillsBeforeTheSourceIsReady()
    {
        var fills = new DataTabFills();
        var calls = 0;

        var early = await fills.FillAsync(DataTabKeys.Records, _ => Count(ref calls));

        Assert.False(fills.IsSourceReady);
        Assert.Equal(DataTabFillOutcome.NotStarted, early.Outcome);
        Assert.Equal(0, calls);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Records));
        Assert.False(fills.CanBegin(DataTabKeys.Records));

        fills.MarkSourceReady();
        var filled = await fills.FillAsync(DataTabKeys.Records, _ => Count(ref calls));

        Assert.Equal(DataTabFillOutcome.Filled, filled.Outcome);
        Assert.Equal(DataTabKeys.Records, filled.Key);
        Assert.Null(filled.Failure);
        Assert.Equal(1, calls);
        Assert.Equal(DataTabFillState.Filled, fills.StateOf(DataTabKeys.Records));
    }

    /// <summary>
    ///     A filled tab does not fill again for the same source, a request for it ends at once as filled, and it fills
    ///     again once the source is replaced.
    /// </summary>
    /// <remarks>Near misses: filling on every selection (two calls before the reset) and never again (one call after it).</remarks>
    [Fact]
    public async Task ATabFillsOncePerSource()
    {
        var fills = Ready();
        var calls = 0;

        Assert.Equal(DataTabFillOutcome.Filled, (await fills.FillAsync("Overview", _ => Count(ref calls))).Outcome);
        var again = fills.FillAsync("Overview", _ => Count(ref calls));
        Assert.True(again.IsCompletedSuccessfully);
        Assert.Equal(DataTabFillOutcome.Filled, (await again).Outcome);
        Assert.Equal(1, calls);
        Assert.False(fills.CanBegin("Overview"));

        fills.ResetSource();
        fills.MarkSourceReady();

        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf("Overview"));
        Assert.Equal(DataTabFillOutcome.Filled, (await fills.FillAsync("Overview", _ => Count(ref calls))).Outcome);
        Assert.Equal(2, calls);
    }

    /// <summary>
    ///     While a fill runs its tab is filling, and a second request for it joins that fill instead of starting another,
    ///     so a link into the tab can wait for its content.
    /// </summary>
    /// <remarks>
    ///     Near misses: a selection made twice during a slow fill would run the fill twice, and ending the second request
    ///     at once would let a link look for a record the tab has not loaded yet.
    /// </remarks>
    [Fact]
    public async Task ARequestForAFillingTabJoinsItsFill()
    {
        var fills = Ready();
        var gate = NewGate();
        var calls = 0;

        var run = fills.FillAsync("Dialogue", _ =>
        {
            calls++;
            return gate.Task;
        });

        Assert.Equal(DataTabFillState.Filling, fills.StateOf("Dialogue"));
        Assert.False(fills.CanBegin("Dialogue"));
        var second = fills.FillAsync("Dialogue", _ => Count(ref calls));
        Assert.Same(run, second);
        Assert.False(second.IsCompleted);
        Assert.Equal(1, calls);

        gate.SetResult();
        var result = await second.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Filled, result.Outcome);
        Assert.Equal(1, calls);
        Assert.Equal(DataTabFillState.Filled, fills.StateOf("Dialogue"));
    }

    /// <summary>
    ///     Resetting the source cancels a running fill, unfills the tab and closes the source; a fill that ignores its
    ///     token and finishes later is discarded.
    /// </summary>
    /// <remarks>Near miss: recording the late finish would show the old source's data as the new source's tab.</remarks>
    [Fact]
    public async Task ResettingTheSourceCancelsARunningFill()
    {
        var fills = Ready();
        var gate = NewGate();
        var token = CancellationToken.None;

        var run = fills.FillAsync("Actors", given =>
        {
            token = given;
            return gate.Task;
        });
        fills.ResetSource();

        Assert.True(token.IsCancellationRequested);
        Assert.False(fills.IsSourceReady);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf("Actors"));

        gate.SetResult();
        var result = await run.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, result.Outcome);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf("Actors"));
        Assert.False(fills.CanBegin("Actors"));
        fills.MarkSourceReady();
        Assert.True(fills.CanBegin("Actors"));
    }

    /// <summary>A new fill of a tab waits until the tab's cancelled fill has finished, then runs and is recorded.</summary>
    /// <remarks>Near miss: starting at once would let the old fill, which ignores its token, write over the new one.</remarks>
    [Fact]
    public async Task ANewFillWaitsForTheCancelledOne()
    {
        var fills = Ready();
        var oldGate = NewGate();
        var newStarted = false;

        var old = fills.FillAsync(DataTabKeys.Records, _ => oldGate.Task);
        fills.ResetSource();
        fills.MarkSourceReady();
        var current = fills.FillAsync(DataTabKeys.Records, _ =>
        {
            newStarted = true;
            return Task.CompletedTask;
        });

        Assert.False(newStarted);
        Assert.False(current.IsCompleted);
        Assert.Equal(DataTabFillState.Filling, fills.StateOf(DataTabKeys.Records));

        oldGate.SetResult();
        var oldResult = await old.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        var currentResult = await current.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, oldResult.Outcome);
        Assert.Equal(DataTabFillOutcome.Filled, currentResult.Outcome);
        Assert.True(newStarted);
        Assert.Equal(DataTabFillState.Filled, fills.StateOf(DataTabKeys.Records));
    }

    /// <summary>A new fill cancelled while it waits for the old one never runs.</summary>
    /// <remarks>Near miss: checking the token only before waiting would run a fill for a source already left.</remarks>
    [Fact]
    public async Task AFillCancelledWhileWaitingNeverRuns()
    {
        var fills = Ready();
        var oldGate = NewGate();
        var newStarted = false;

        var old = fills.FillAsync("Reports", _ => oldGate.Task);
        Assert.True(fills.Cancel("Reports"));
        var waiting = fills.FillAsync("Reports", _ =>
        {
            newStarted = true;
            return Task.CompletedTask;
        });
        fills.ResetSource();

        oldGate.SetResult();
        await old.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        var result = await waiting.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, result.Outcome);
        Assert.False(newStarted);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf("Reports"));
    }

    /// <summary>A fill that throws is reported with its exception, leaves the tab failed, and runs again on request.</summary>
    /// <param name="faultAsynchronously">Whether the fill returns a faulted task rather than throwing at once.</param>
    /// <remarks>Near miss: keeping a failed tab marked as filled would leave it empty until the source is replaced.</remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailedFillIsReportedAndRunsAgain(bool faultAsynchronously)
    {
        var fills = Ready();
        var failure = new InvalidOperationException("The records could not be read.");

        var result = await fills.FillAsync("Reports", _ =>
            faultAsynchronously ? Task.FromException(failure) : throw failure);

        Assert.Equal(DataTabFillOutcome.Failed, result.Outcome);
        Assert.Same(failure, result.Failure);
        Assert.Equal(DataTabFillState.Failed, fills.StateOf("Reports"));
        Assert.True(fills.CanBegin("Reports"));

        var retry = await fills.FillAsync("Reports", _ => Task.CompletedTask);

        Assert.Equal(DataTabFillOutcome.Filled, retry.Outcome);
        Assert.Equal(DataTabFillState.Filled, fills.StateOf("Reports"));
    }

    /// <summary>
    ///     A fill that stops with a cancellation the ledger did not ask for, such as its own timeout, is a failure: it is
    ///     reported, and the tab stays fillable.
    /// </summary>
    /// <remarks>
    ///     Near miss: recording it as cancelled would leave the selected tab of a ready source unfilled, showing the
    ///     no-source text, with nothing to fill it again.
    /// </remarks>
    [Fact]
    public async Task ACancellationTheLedgerDidNotAskForIsAFailure()
    {
        var fills = Ready();

        var result = await fills.FillAsync("Layouts", static _ => Task.FromCanceled(new CancellationToken(true)));

        Assert.Equal(DataTabFillOutcome.Failed, result.Outcome);
        Assert.IsAssignableFrom<OperationCanceledException>(result.Failure);
        Assert.Equal(DataTabFillState.Failed, fills.StateOf("Layouts"));
        Assert.True(fills.CanBegin("Layouts"));
    }

    /// <summary>A fill that ends with the cancellation the ledger asked for is cancelled, not failed.</summary>
    /// <remarks>Near miss: reporting it as a failure would show the failed text and an error for a tab the person left.</remarks>
    [Fact]
    public async Task AFillStoppedThroughTheLedgerIsCancelled()
    {
        var fills = Ready();
        var gate = NewGate();

        var run = fills.FillAsync("Layouts", async token =>
        {
            await gate.Task;
            token.ThrowIfCancellationRequested();
        });
        Assert.True(fills.Cancel("Layouts"));
        gate.SetResult();
        var result = await run.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, result.Outcome);
        Assert.Null(result.Failure);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf("Layouts"));
        Assert.True(fills.CanBegin("Layouts"));
    }

    /// <summary>Cancelling one tab's fill stops only that fill, and leaves a filled tab filled.</summary>
    /// <remarks>Near miss: cancelling every fill when one tab leaves the strip would stop the selected tab's fill too.</remarks>
    [Fact]
    public async Task CancelStopsOneTabOnly()
    {
        var fills = Ready();
        var recordsGate = NewGate();
        var dialogueGate = NewGate();
        var recordsToken = CancellationToken.None;
        var dialogueToken = CancellationToken.None;

        var records = fills.FillAsync(DataTabKeys.Records, token =>
        {
            recordsToken = token;
            return recordsGate.Task;
        });
        var dialogue = fills.FillAsync(DataTabKeys.Dialogue, token =>
        {
            dialogueToken = token;
            return dialogueGate.Task;
        });

        Assert.True(fills.Cancel(DataTabKeys.Records));
        Assert.False(fills.Cancel(DataTabKeys.Records));
        Assert.False(fills.Cancel(DataTabKeys.Overview));
        Assert.True(recordsToken.IsCancellationRequested);
        Assert.False(dialogueToken.IsCancellationRequested);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Records));
        Assert.Equal(DataTabFillState.Filling, fills.StateOf(DataTabKeys.Dialogue));

        // One gate at a time: the ledger is single-threaded, and the two fills would otherwise end on two threads at once.
        recordsGate.SetResult();
        var recordsResult = await records.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        dialogueGate.SetResult();
        var dialogueResult = await dialogue.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, recordsResult.Outcome);
        Assert.Equal(DataTabFillOutcome.Filled, dialogueResult.Outcome);
        Assert.False(fills.Cancel(DataTabKeys.Dialogue));
        Assert.Equal(DataTabFillState.Filled, fills.StateOf(DataTabKeys.Dialogue));
        Assert.True(fills.IsSourceReady);
    }

    /// <summary>
    ///     Resetting the source and waiting completes only once a fill that ignores its token has ended, while the reset
    ///     itself takes effect at once.
    /// </summary>
    /// <remarks>
    ///     Near miss: completing at once would let the application dispose the source the fill is still reading.
    /// </remarks>
    [Fact]
    public async Task WaitingOnAResetLastsUntilEveryFillHasEnded()
    {
        var fills = Ready();
        var gate = NewGate();
        var token = CancellationToken.None;

        var run = fills.FillAsync(DataTabKeys.Actors, given =>
        {
            token = given;
            return gate.Task;
        });
        var drained = fills.ResetSourceAsync();

        Assert.True(token.IsCancellationRequested);
        Assert.False(fills.IsSourceReady);
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Actors));
        Assert.False(drained.IsCompleted);
        Assert.False(run.IsCompleted);

        gate.SetResult();
        await drained.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        var result = await run.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(DataTabFillOutcome.Cancelled, result.Outcome);
        Assert.True(fills.ResetSourceAsync().IsCompletedSuccessfully);
    }

    /// <summary>Resetting one tab unfills it, and only it, for the current source, which stays ready.</summary>
    /// <remarks>Near miss: resetting the whole source for one tab's changed data would refill every tab.</remarks>
    [Fact]
    public async Task ResetTabUnfillsOneTabOnly()
    {
        var fills = Ready();
        await fills.FillAsync(DataTabKeys.Overview, static _ => Task.CompletedTask);
        await fills.FillAsync(DataTabKeys.Records, static _ => Task.CompletedTask);
        await fills.FillAsync(DataTabKeys.Reports, static _ => throw new InvalidOperationException("No reports."));

        fills.ResetTab(DataTabKeys.Records);
        fills.ResetTab(DataTabKeys.Reports);
        fills.ResetTab(DataTabKeys.Actors);

        Assert.True(fills.IsSourceReady);
        Assert.Equal(DataTabFillState.Filled, fills.StateOf(DataTabKeys.Overview));
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Records));
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Reports));
        Assert.True(fills.CanBegin(DataTabKeys.Records));
        Assert.False(fills.CanBegin(DataTabKeys.Overview));
    }

    /// <summary>Resetting the source forgets filled and failed tabs alike.</summary>
    /// <remarks>Near miss: keeping the failed mark would show the failed text before the new source's first try.</remarks>
    [Fact]
    public async Task ResetSourceForgetsFilledAndFailedTabs()
    {
        var fills = Ready();
        await fills.FillAsync(DataTabKeys.Overview, static _ => Task.CompletedTask);
        await fills.FillAsync(DataTabKeys.Reports, static _ => throw new InvalidOperationException("No reports."));

        fills.ResetSource();

        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Overview));
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Reports));
    }

    /// <summary>Keys and fills that cannot be used are refused at once, before any state changes.</summary>
    /// <remarks>Near miss: accepting a dotted key would make an automation identity no tab has.</remarks>
    [Fact]
    public void InvalidArgumentsAreRefused()
    {
        var fills = Ready();

        Assert.Throws<ArgumentException>(() => fills.StateOf(""));
        Assert.Throws<ArgumentException>(() => fills.CanBegin("Data.Raw"));
        Assert.Throws<ArgumentException>(() => fills.Cancel(null!));
        Assert.Throws<ArgumentException>(() => fills.ResetTab("Raw View"));
        Assert.Throws<ArgumentException>(() =>
        {
            _ = fills.FillAsync("Raw View", static _ => Task.CompletedTask);
        });
        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = fills.FillAsync(DataTabKeys.Records, null!);
        });
        Assert.Equal(DataTabFillState.Unfilled, fills.StateOf(DataTabKeys.Records));
    }

    /// <summary>A ledger whose source is ready.</summary>
    /// <returns>The ledger.</returns>
    private static DataTabFills Ready()
    {
        var fills = new DataTabFills();
        fills.MarkSourceReady();
        return fills;
    }

    /// <summary>A gate that holds a fill open until the test releases it.</summary>
    /// <returns>The gate.</returns>
    private static TaskCompletionSource NewGate()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>A fill that only counts its calls.</summary>
    /// <param name="calls">The count.</param>
    /// <returns>A completed fill.</returns>
    private static Task Count(ref int calls)
    {
        calls++;
        return Task.CompletedTask;
    }
}
