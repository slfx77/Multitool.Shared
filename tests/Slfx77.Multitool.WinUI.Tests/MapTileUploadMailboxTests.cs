// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Maps;
using Xunit;
using Mailbox = Slfx77.Multitool.WinUI.Maps.MapTileUploadMailbox<int,
    Slfx77.Multitool.WinUI.Tests.MapTileUploadMailboxTests.Arrival>;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises the actual helper used by every EndFrame dispatch, without a fake ownership model.</summary>
public sealed class MapTileUploadMailboxTests
{
    /// <summary>
    ///     Checks accepted but undelivered completions retain all admission reservations across repeated ticks until
    ///     explicit retirement.
    /// </summary>
    [Fact]
    public void AcceptedButUndeliveredCompletionsKeepAdmissionBoundAcrossRepeatedTicks()
    {
        var box = new Mailbox();
        var context = new object();
        var requests = Enumerable.Range(0, 3).Select(i => Start(box, context, i, 3)).ToArray();
        foreach (var request in requests)
        {
            Assert.True(box.Register(request, new Arrival(), null, false));
            box.WorkerFinished(request);
        }

        Assert.Equal(0, box.Workers);
        Assert.Equal(3, box.Reservations);
        Assert.Equal(3, box.Pending);
        // EndFrame/worker wake-ups use this same admission, even when the dispatcher accepted and never delivers.
        for (var tick = 0; tick < 100; tick++)
        {
            Assert.False(box.TryStart(context, tick + 100, tick + 100, 3, out _));
        }

        box.RetireAll();
        Assert.Equal(0, box.Pending);
        Assert.Equal(0, box.Reservations);
        var replacement = Start(box, context, 0, 3);
        box.Retire(replacement);
        box.WorkerFinished(replacement);
    }

    /// <summary>
    ///     Checks retiring a still-running producer cancels it but retains permits and leaves rejected arrival ownership
    ///     with that producer until it finishes.
    /// </summary>
    [Fact]
    public void RetiredStillPaintingWorkerHoldsBothPermitsAndItsOwnMemory()
    {
        var box = new Mailbox();
        var context = new object();
        var request = Start(box, context, 1, 1);
        var local = new Arrival();
        box.Retire(request);
        Assert.True(request.Token.IsCancellationRequested);
        Assert.Equal(1, box.Workers);
        Assert.Equal(1, box.Reservations);
        Assert.False(box.TryStart(new object(), 2, 2, 1, out _));
        Assert.False(box.Register(request, local, null, true));
        Assert.Equal(0, local.Releases);
        local.Dispose(); // The running producer still owns this until it stops.
        box.WorkerFinished(request);
        Assert.Equal(0, box.Workers);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>Checks early callback completion cannot release a reservation before the corresponding worker finishes.</summary>
    [Fact]
    public void EarlyCallbackHandoffDoesNotReleaseReservationBeforeWorkerFinally()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        var arrival = new Arrival();
        Assert.True(box.Register(request, arrival, null, false));
        Assert.True(box.TryClaim(request, out var result));
        Assert.Same(arrival, result!.Arrival);
        arrival.Dispose();
        box.Complete(request);
        Assert.Equal(1, box.Reservations);
        box.WorkerFinished(request);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>
    ///     Checks either registration/retirement order leaves exactly one arrival release and no reservation after worker
    ///     completion.
    /// </summary>
    /// <param name="registerFirst">Whether the arrival registers before the request is retired.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegisterRetireOrderAlwaysLeavesExactlyOneRelease(bool registerFirst)
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        var arrival = new Arrival();
        if (registerFirst)
        {
            Assert.True(box.Register(request, arrival, null, false));
        }

        box.Retire(request);
        if (!registerFirst)
        {
            Assert.False(box.Register(request, arrival, null, true));
            arrival.Dispose();
        }

        box.WorkerFinished(request);
        Assert.False(box.TryClaim(request, out _));
        Assert.Equal(1, arrival.Releases);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>Checks retiring an old request again cannot release a replacement arrival with the same context and key.</summary>
    [Fact]
    public void SameGenerationReplacementCannotBeReleasedByOldIdentity()
    {
        var box = new Mailbox();
        var context = new object();
        var old = Start(box, context, 7, 2);
        box.Retire(old);
        var current = Start(box, context, 7, 2);
        var pixels = new Arrival();
        Assert.True(box.Register(current, pixels, null, false));
        box.Retire(old);
        box.WorkerFinished(old);
        Assert.Equal(0, pixels.Releases);
        Assert.True(box.TryClaim(current, out _));
        pixels.Dispose();
        box.Complete(current);
        box.WorkerFinished(current);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>
    ///     Checks all tickets are retired before release callbacks run and a throwing reentrant callback cannot prevent
    ///     the other arrival from being released.
    /// </summary>
    [Fact]
    public void ReentrantThrowingReleaseSeesAllRetiredTicketsAndDoesNotStopCleanup()
    {
        var box = new Mailbox();
        var context = new object();
        var first = Start(box, context, 1, 2);
        var second = Start(box, context, 2, 2);
        var a = new Arrival(() =>
        {
            Assert.False(box.Register(second, null, null, false));
            box.RetireAll();
            throw new InvalidOperationException();
        });
        var b = new Arrival();
        Assert.True(box.Register(first, a, null, false));
        Assert.True(box.Register(second, b, null, false));
        box.WorkerFinished(first);
        box.WorkerFinished(second);
        box.RetireAll();
        Assert.Equal(1, a.Releases);
        Assert.Equal(1, b.Releases);
        Assert.Equal(1, box.ReleaseFailures);
        Assert.Equal(0, box.Reservations);
        box.RetireAll();
        Assert.Equal(1, box.ReleaseFailures);
    }

    /// <summary>
    ///     Checks a cancellation callback can reenter worker completion without causing cancellation failure or leaking a
    ///     reservation.
    /// </summary>
    [Fact]
    public void CancellationMayReenterWorkerFinishWithoutDisposingCtsDuringCancel()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        using var callback = request.Token.Register(() => box.WorkerFinished(request));
        box.Retire(request);
        Assert.Equal(0, box.Workers);
        Assert.Equal(0, box.Reservations);
        Assert.Equal(0, box.CancellationFailures);
    }

    /// <summary>
    ///     Holds a cancellation callback open while worker completion verifies its token and reservation remain live
    ///     until cancellation finishes.
    /// </summary>
    /// <returns>Completion after the callback barrier is released and retirement has finished.</returns>
    [Fact]
    public async Task HeldCancellationCallbackDefersCtsDisposalAndReservationRelease()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var callback = request.Token.Register(() =>
        {
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken))
            {
                throw new TimeoutException();
            }
        });
        var retire = Task.Run(() => box.Retire(request), TestContext.Current.CancellationToken);
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            box.WorkerFinished(request);
            Assert.Equal(0, box.Workers);
            Assert.Equal(1, box.Reservations);
            Assert.True(request.Token.IsCancellationRequested); // CTS not disposed during its callback.
        }
        finally
        {
            release.Set();
        }

        await retire;
        Assert.Equal(0, box.Reservations);
        Assert.Equal(0, box.CancellationFailures);
    }

    /// <summary>
    ///     Exercises the refused-dispatch retirement path and checks it releases the registered arrival without waiting
    ///     for a callback.
    /// </summary>
    [Fact]
    public void RefusedDispatcherDropsEnvelopeWithoutWaitingForCallback()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        var arrival = new Arrival();
        Assert.True(box.Register(request, arrival, null, false));
        box.Retire(request); // The streamer's TryEnqueue(false) terminal path.
        box.WorkerFinished(request);
        Assert.Equal(1, arrival.Releases);
        Assert.False(box.TryClaim(request, out _));
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>
    ///     Checks a claimed arrival remains callback-owned across mailbox reset until that callback disposes it and
    ///     completes its reservation.
    /// </summary>
    [Fact]
    public void ClaimedArrivalRemainsCallbackOwnedAcrossReset()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        var arrival = new Arrival();
        Assert.True(box.Register(request, arrival, null, false));
        box.WorkerFinished(request);
        Assert.True(box.TryClaim(request, out _));
        box.RetireAll();
        Assert.Equal(0, arrival.Releases);
        Assert.Equal(1, box.Reservations);
        arrival.Dispose();
        box.Complete(request);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>
    ///     Checks a source failure without pixels preserves the original exception and releases its reservation only
    ///     after worker and callback completion.
    /// </summary>
    [Fact]
    public void SourceFailureHasNoPixelsAndStillRequiresUiAndWorkerCompletion()
    {
        var box = new Mailbox();
        var request = Start(box, new object(), 1, 1);
        var error = new InvalidDataException("source fault");
        Assert.True(box.Register(request, null, error, false));
        box.WorkerFinished(request);
        Assert.True(box.TryClaim(request, out var result));
        Assert.Same(error, result!.Error);
        Assert.False(result.Canceled);
        box.Complete(request);
        Assert.Equal(0, box.Reservations);
    }

    /// <summary>Starts a mailbox request and asserts that the test setup obtained admission.</summary>
    /// <param name="box">The mailbox under test.</param>
    /// <param name="context">The request source-context identity.</param>
    /// <param name="key">The tile key, also supplied as the fixture ticket number.</param>
    /// <param name="maximum">The worker and reservation admission limit.</param>
    /// <returns>The admitted request ticket.</returns>
    private static Mailbox.Request Start(Mailbox box, object context, int key, int maximum)
    {
        Assert.True(box.TryStart(context, key, key, maximum, out var request));
        return request!;
    }

    /// <summary>A release spy with a real optional reentrant/failing callback.</summary>
    public sealed class Arrival(Action? release = null) : IDisposable
    {
        public int Releases { get; private set; }

        /// <summary>Counts each arrival release before invoking the optional reentrant or failing callback.</summary>
        public void Dispose()
        {
            Releases++;
            release?.Invoke();
        }
    }
}
