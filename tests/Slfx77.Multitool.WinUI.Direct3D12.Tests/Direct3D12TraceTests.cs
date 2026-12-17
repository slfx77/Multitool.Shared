using System.Text.Json.Nodes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins that a diagnostic sink can never disturb the thing it is observing.</summary>
/// <remarks>
///     This type exists for one reason: a development sink that throws must not propagate into a
///     native ownership transfer. The events it records sit on the boundary between a layout
///     callback and swap-chain reallocation, so an escaping exception unwinds exactly where the GPU
///     objects are being handed over — and the documented reason that window is traced at all is
///     that a native fail-fast there leaves no managed evidence. Losing the containment would turn
///     a diagnostic aid into the crash it was added to diagnose.
/// </remarks>
public sealed class Direct3D12TraceTests
{
    /// <summary>
    ///     Checks that a sink exception does not escape Write, while its exact instance, one failure and one attempted
    ///     call are retained.
    /// </summary>
    [Fact]
    public void AThrowingSinkIsContainedAndCounted()
    {
        var failure = new InvalidOperationException("the sink itself failed");
        var sink = new Sink(failure);
        var trace = new Direct3D12Trace(sink.Write);

        trace.Write("boundary");

        Assert.Equal(1, trace.FailureCount);
        Assert.Same(failure, trace.LastFailure);
        Assert.Single(sink.Calls);
    }

    /// <summary>
    ///     Checks that three throwing writes accumulate three failures and leave an InvalidOperationException in the
    ///     last-failure slot.
    /// </summary>
    [Fact]
    public void RepeatedFailuresAccumulateAndTheLastOneIsKept()
    {
        // The count and the last failure are separate properties, so one is a tally and the other
        // is evidence. Reporting only the first would hide an escalating sink.
        var trace = new Direct3D12Trace((_, _) => throw new InvalidOperationException("no"));

        trace.Write("one");
        trace.Write("two");
        trace.Write("three");

        Assert.Equal(3, trace.FailureCount);
        Assert.IsType<InvalidOperationException>(trace.LastFailure);
    }

    /// <summary>Checks that a successful write on a fresh trace leaves its failure count zero and its last failure null.</summary>
    [Fact]
    public void ASuccessfulWriteLeavesTheFailureStateAlone()
    {
        var sink = new Sink();
        var trace = new Direct3D12Trace(sink.Write);

        trace.Write("fine");

        Assert.Equal(0, trace.FailureCount);
        Assert.Null(trace.LastFailure);
    }

    /// <summary>
    ///     Checks that ordinary and verbose requests with no sink produce neither a failure count nor a retained
    ///     exception.
    /// </summary>
    [Fact]
    public void ANullSinkIsSilentRatherThanAFailure()
    {
        // Recording disabled is the ordinary configuration, not an error condition, so it must not
        // register as one.
        var trace = new Direct3D12Trace(null);

        trace.Write("boundary", new JsonObject());
        trace.WriteVerbose("detail");

        Assert.Equal(0, trace.FailureCount);
        Assert.Null(trace.LastFailure);
    }

    /// <summary>Checks one sink call receives the exact event name and the original details object without cloning.</summary>
    [Fact]
    public void TheNameAndDetailsReachTheSinkUnchanged()
    {
        var sink = new Sink();
        var trace = new Direct3D12Trace(sink.Write);
        var details = new JsonObject { ["width"] = 1920 };

        trace.Write("surface.resize", details);

        var call = Assert.Single(sink.Calls);
        Assert.Equal("surface.resize", call.Name);
        Assert.Same(details, call.Details);
    }

    /// <summary>Checks the default verbose gate suppresses a call and enabling it admits exactly the subsequent event.</summary>
    [Fact]
    public void VerboseEventsAreSuppressedUntilVerboseIsEnabled()
    {
        // Ordinary runs stay quiet, which is what keeps this off the UI thread's hot path. A
        // WriteVerbose that ignored the flag would add a sink call to every frame.
        var sink = new Sink();
        var trace = new Direct3D12Trace(sink.Write);

        trace.WriteVerbose("suppressed");
        Assert.Empty(sink.Calls);

        trace.Verbose = true;
        trace.WriteVerbose("recorded");

        Assert.Equal("recorded", Assert.Single(sink.Calls).Name);
    }

    /// <summary>Checks ordinary writes reach the sink both before and after verbose recording is enabled.</summary>
    [Fact]
    public void OrdinaryEventsAreRecordedWhetherOrNotVerboseIsEnabled()
    {
        // Only the verbose channel is gated; the boundary events themselves are always recorded
        // when a sink exists.
        var sink = new Sink();
        var trace = new Direct3D12Trace(sink.Write);

        trace.Write("always");
        trace.Verbose = true;
        trace.Write("still");

        Assert.Equal(2, sink.Calls.Count);
    }

    /// <summary>Checks an enabled verbose sink's TimeoutException is contained and recorded as one failure.</summary>
    [Fact]
    public void AThrowingSinkIsContainedOnTheVerboseChannelToo()
    {
        var trace = new Direct3D12Trace((_, _) => throw new TimeoutException("slow sink"))
        {
            Verbose = true
        };

        trace.WriteVerbose("detail");

        Assert.Equal(1, trace.FailureCount);
        Assert.IsType<TimeoutException>(trace.LastFailure);
    }

    /// <summary>A sink that records what it was called with and can be made to throw.</summary>
    private sealed class Sink(Exception? failure = null)
    {
        public List<(string Name, JsonObject? Details)> Calls { get; } = [];

        /// <summary>Records the event arguments before throwing any configured sink exception.</summary>
        /// <param name="name">The event name retained in the observed call list.</param>
        /// <param name="details">The original nullable details object retained by reference.</param>
        /// <remarks>The exact configured exception escapes this fixture so the trace wrapper's containment is exercised.</remarks>
        public void Write(string name, JsonObject? details)
        {
            Calls.Add((name, details));
            if (failure is not null)
            {
                throw failure;
            }
        }
    }
}
