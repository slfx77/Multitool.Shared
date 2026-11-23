// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;
using Outcome = Slfx77.Multitool.WinUI.Maps.MapTileRequestTable<Slfx77.Multitool.Core.Maps.MapTileKey, int>.LoadOutcome;
using State = Slfx77.Multitool.WinUI.Maps.MapTileRequestTable<Slfx77.Multitool.Core.Maps.MapTileKey, int>.RequestState;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the map's tile request table: coalesced requests, cancellation of tiles that leave the margin, failures
///     recorded once and not retried within a generation, which exceptions are failures, and deactivation.
/// </summary>
/// <remarks>
///     Arrivals are plain numbers standing in for loaded tiles. Near misses: treating every
///     <see cref="OperationCanceledException" /> as cancellation hides a source's own timeout, treating a canceled
///     request's <see cref="ObjectDisposedException" /> as cancellation hides a disposed source, and accepting a result
///     by key alone lets a canceled load's late tile into the queue.
/// </remarks>
public sealed class MapTileRequestTableTests
{
    private static readonly MapTileKey A = new(0, 0, 0);
    private static readonly MapTileKey B = new(0, 1, 0);
    private static readonly MapTileKey C = new(0, 2, 0);
    private static readonly MapTileKey D = new(0, 3, 0);
    private static readonly MapTileKey E = new(0, 4, 0);

    /// <summary>A key with any entry is not requested again: pending, loading or queued, the request coalesces.</summary>
    [Fact]
    public void DuplicateRequestsCoalesce()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        Assert.True(table.Request(A));
        Assert.False(table.Request(A));
        Assert.Equal(1, table.PendingCount);
        Assert.True(table.TryStart(out var key, out var ticket));
        Assert.Equal(A, key);
        Assert.False(table.Request(A));
        Assert.False(table.TryStart(out _, out _));
        Assert.True(table.Arrive(A, ticket, 7));
        Assert.False(table.Request(A));
        Assert.True(table.TryGetState(A, out var state));
        Assert.Equal(State.Queued, state);
        var uploads = new List<KeyValuePair<MapTileKey, int>>();
        Assert.Equal(1, table.Dequeue(5, uploads));
        Assert.Equal(new KeyValuePair<MapTileKey, int>(A, 7), Assert.Single(uploads));
        Assert.False(table.TryGetState(A, out _));
        Assert.True(table.Request(A));
    }

    /// <summary>
    ///     A loading tile that leaves the frame's wanted set is reported for cancellation and its late result is dropped;
    ///     a pending one simply leaves; the pending keys follow the order the frame wants them in.
    /// </summary>
    [Fact]
    public void ATileLeavingTheMarginIsCanceled()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        table.Request(B);
        table.Request(C);
        Assert.True(table.TryStart(out _, out var ticketA));
        var canceled = new List<MapTileKey>();
        table.Retain([C, B], canceled);
        Assert.Equal(A, Assert.Single(canceled));
        Assert.False(table.TryGetState(A, out _));
        Assert.Equal(0, table.LoadingCount);
        Assert.False(table.Arrive(A, ticketA, 1));
        Assert.Equal(0, table.QueuedCount);
        Assert.True(table.TryStart(out var first, out _));
        Assert.Equal(C, first);
        Assert.True(table.TryStart(out var second, out _));
        Assert.Equal(B, second);
    }

    /// <summary>A queued tile no longer wanted is dropped from the queue; a failure stays when not wanted.</summary>
    [Fact]
    public void RetainDropsUnwantedArrivalsAndKeepsFailures()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        table.Request(B);
        Assert.True(table.TryStart(out _, out var ticketA));
        Assert.True(table.TryStart(out _, out var ticketB));
        Assert.True(table.Arrive(A, ticketA, 1));
        Assert.Equal(Outcome.Failed, table.End(B, ticketB, new InvalidDataException(), false));
        var canceled = new List<MapTileKey>();
        table.Retain([], canceled);
        Assert.Empty(canceled);
        Assert.Equal(0, table.QueuedCount);
        Assert.True(table.TryGetState(B, out var state));
        Assert.Equal(State.Failed, state);
    }

    /// <summary>
    ///     A faulted load is recorded once and its key is not requested again, not even after it left the frame, until
    ///     the generation changes. A second report of the same load is dropped.
    /// </summary>
    [Fact]
    public void AFaultedLoadIsRecordedOnceAndNotRetriedUntilTheGenerationChanges()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        Assert.True(table.TryStart(out _, out var ticket));
        Assert.Equal(Outcome.Failed, table.End(A, ticket, new InvalidDataException("bad tile"), false));
        Assert.Equal(1, table.FailedCount);
        Assert.Equal(Outcome.Dropped, table.End(A, ticket, new InvalidDataException("bad tile"), false));
        Assert.Equal(1, table.FailedCount);
        Assert.False(table.Request(A));
        table.Retain([A], []);
        Assert.False(table.Request(A));
        Assert.False(table.SetGeneration(0, []));
        Assert.False(table.Request(A));
        Assert.True(table.SetGeneration(1, []));
        Assert.Equal(0, table.FailedCount);
        Assert.True(table.Request(A));
    }

    /// <summary>
    ///     The request's own cancellation is not a failure: the key leaves and may be requested again. Near miss: an
    ///     <see cref="OperationCanceledException" /> the request did not ask for, such as a source's own timeout, is one.
    /// </summary>
    [Fact]
    public void TheRequestsOwnCancellationIsNotAFailure()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        table.Request(B);
        Assert.True(table.TryStart(out _, out var ticketA));
        Assert.True(table.TryStart(out _, out var ticketB));
        Assert.Equal(Outcome.Canceled, table.End(A, ticketA, new TaskCanceledException(), true));
        Assert.Equal(0, table.FailedCount);
        Assert.True(table.Request(A));
        Assert.Equal(Outcome.Failed, table.End(B, ticketB, new OperationCanceledException(), false));
        Assert.Equal(1, table.FailedCount);
        Assert.False(MapTileRequestTable<MapTileKey, int>.IsFailure(new OperationCanceledException(), true));
        Assert.True(MapTileRequestTable<MapTileKey, int>.IsFailure(new OperationCanceledException(), false));
    }

    /// <summary>An <see cref="ObjectDisposedException" /> is a failure, even from a canceled request.</summary>
    [Fact]
    public void AnObjectDisposedExceptionIsAFailure()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        Assert.True(table.TryStart(out _, out var ticket));
        Assert.Equal(Outcome.Failed, table.End(A, ticket, new ObjectDisposedException("source"), true));
        Assert.True(MapTileRequestTable<MapTileKey, int>.IsFailure(new ObjectDisposedException("source"), false));
        Assert.Equal(1, table.FailedCount);
    }

    /// <summary>
    ///     Deactivation leaves no pending or loading entry and an empty arrival queue, reports the loading keys for
    ///     cancellation, keeps the failures, and drops every result that arrives afterwards.
    /// </summary>
    [Fact]
    public void CancelAllLeavesNothingRunningAndDropsLaterArrivals()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        foreach (var key in new[] { A, B, C, D, E })
        {
            table.Request(key);
        }

        Assert.True(table.TryStart(out _, out var ticketA));
        Assert.True(table.TryStart(out _, out var ticketB));
        Assert.True(table.TryStart(out _, out var ticketC));
        Assert.True(table.Arrive(B, ticketB, 2));
        Assert.Equal(Outcome.Failed, table.End(C, ticketC, new InvalidDataException(), false));
        var canceled = new List<MapTileKey>();
        table.CancelAll(canceled);
        Assert.Equal(A, Assert.Single(canceled));
        Assert.Equal(0, table.PendingCount);
        Assert.Equal(0, table.LoadingCount);
        Assert.Equal(0, table.QueuedCount);
        Assert.Empty(table.Queued);
        Assert.False(table.TryStart(out _, out _));
        Assert.False(table.Arrive(A, ticketA, 1));
        Assert.Equal(Outcome.Dropped, table.End(A, ticketA, new OperationCanceledException(), true));
        Assert.Equal(0, table.QueuedCount);
        Assert.False(table.Request(C));
        Assert.True(table.Request(A));
    }

    /// <summary>A result is accepted only under its own ticket: a re-requested key ignores its earlier load's tile.</summary>
    [Fact]
    public void AResultNeedsItsOwnTicket()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        Assert.True(table.TryStart(out _, out var first));
        table.Retain([], []);
        table.Request(A);
        Assert.True(table.TryStart(out _, out var second));
        Assert.NotEqual(first, second);
        Assert.False(table.Arrive(A, first, 1));
        Assert.True(table.Arrive(A, second, 2));
        Assert.Equal(2, Assert.Single(table.Queued).Value);
    }

    /// <summary>An upload the device refused marks its key failed once, whatever its state; queued arrivals leave.</summary>
    [Fact]
    public void MarkFailedRecordsAFailureOutsideALoad()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        Assert.True(table.TryStart(out _, out var ticket));
        Assert.True(table.Arrive(A, ticket, 1));
        Assert.True(table.MarkFailed(A));
        Assert.Equal(0, table.QueuedCount);
        Assert.False(table.MarkFailed(A));
        Assert.True(table.MarkFailed(B));
        Assert.Equal(2, table.FailedCount);
        Assert.False(table.Request(B));
    }

    /// <summary>
    ///     Checks every queued-drop route releases the table-owned arrival exactly once even when followed by another
    ///     cancellation.
    /// </summary>
    /// <param name="action">The retain, cancellation, generation-change or failure route to exercise.</param>
    [Theory]
    [InlineData("retain")]
    [InlineData("cancel")]
    [InlineData("generation")]
    [InlineData("failed")]
    public void EveryQueuedDropReleasesOnlyTheTablesOwnedArrival(string action)
    {
        var releases = new List<int>();
        var table = new MapTileRequestTable<MapTileKey, int>(releases.Add);
        table.Request(A);
        Assert.True(table.TryStart(out _, out var ticket));
        Assert.True(table.Arrive(A, ticket, 42));
        switch (action)
        {
            case "retain": table.Retain([], []); break;
            case "cancel": table.CancelAll([]); break;
            case "generation": table.SetGeneration(7, []); break;
            case "failed": table.MarkFailed(A); break;
        }

        table.CancelAll([]);
        Assert.Equal(42, Assert.Single(releases));
        Assert.Equal(0, table.QueuedCount);
    }

    /// <summary>Checks an arrival without a matching request is rejected without invoking the table release callback.</summary>
    [Fact]
    public void RejectedArrivalLeavesOwnershipWithCaller()
    {
        var releases = new List<int>();
        var table = new MapTileRequestTable<MapTileKey, int>(releases.Add);
        Assert.False(table.Arrive(A, 100, 42));
        Assert.Empty(releases);
    }

    /// <summary>
    ///     Checks partial dequeue transfers only the selected arrival and later cancellation releases only the entry
    ///     still owned by the table.
    /// </summary>
    [Fact]
    public void PartialDequeueTransfersExactlyThoseEntriesBeforeLaterQueueCancellation()
    {
        var released = new List<int>();
        var table = new MapTileRequestTable<MapTileKey, int>(released.Add);
        foreach (var key in new[] { A, B })
        {
            table.Request(key);
            Assert.True(table.TryStart(out _, out var ticket));
            Assert.True(table.Arrive(key, ticket, key == A ? 11 : 22));
        }

        var uploads = new List<KeyValuePair<MapTileKey, int>>();
        Assert.Equal(1, table.Dequeue(1, uploads));
        table.CancelAll([]); // Upload of the first item may fail; table must never release it again.
        Assert.Equal(11, Assert.Single(uploads).Value);
        Assert.Equal(22, Assert.Single(released));
        Assert.False(table.TryGetState(A, out _));
    }

    /// <summary>Checks dequeuing into the table's own queue is rejected before any value or queued state changes.</summary>
    [Fact]
    public void DequeueRejectsQueueAliasBeforeAnyTransfer()
    {
        var table = new MapTileRequestTable<MapTileKey, int>();
        table.Request(A);
        Assert.True(table.TryStart(out _, out var ticket));
        Assert.True(table.Arrive(A, ticket, 42));
        var alias = Assert.IsType<List<KeyValuePair<MapTileKey, int>>>(table.Queued);
        Assert.Throws<ArgumentException>(() => table.Dequeue(1, alias));
        Assert.Equal(42, Assert.Single(table.Queued).Value);
        Assert.True(table.TryGetState(A, out var state));
        Assert.Equal(State.Queued, state);
    }

    /// <summary>
    ///     Checks release callbacks observe the committed generation and detached queue, and a reentrant throwing release
    ///     is counted without interrupting remaining cleanup.
    /// </summary>
    [Fact]
    public void ThrowingReentrantReleaseSeesCommittedGenerationAndAllDetachedArrivals()
    {
        MapTileRequestTable<MapTileKey, int>? table = null;
        var released = new List<int>();
        table = new MapTileRequestTable<MapTileKey, int>(value =>
        {
            Assert.Equal(7, table!.Generation);
            Assert.Empty(table.Queued);
            released.Add(value);
            table.CancelAll([]);
            if (value == 22)
            {
                throw new InvalidOperationException("release");
            }
        });
        foreach (var key in new[] { A, B })
        {
            table.Request(key);
            Assert.True(table.TryStart(out _, out var ticket));
            Assert.True(table.Arrive(key, ticket, key == A ? 11 : 22));
        }

        table.SetGeneration(7, []);
        Assert.Equal([11, 22], released.Order());
        Assert.Equal(1, table.ReleaseFailures);
        table.SetGeneration(8, []);
        Assert.Equal(1, table.ReleaseFailures);
    }
}
