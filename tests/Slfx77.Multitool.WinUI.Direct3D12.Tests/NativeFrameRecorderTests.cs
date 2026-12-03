// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises the shared recorder against WARP queues with independently controlled fence progress.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class NativeFrameRecorderTests
{
    private const string WindowsReason = "Native frame recording requires Windows D3D12.";

    /// <summary>Gets whether native calls are available; WARP initialization failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>A successful submission leaves the optional capture lifetime with its original caller.</summary>
    [Fact]
    public void ConditionalHolderKeepsSuccessfulLifetimeWithCaller()
    {
        using var child = new TrackedResource();
        using var holder = new NativeFrameConditionalLifetime(child);
        holder.KeepCallerOwnership();
        holder.Dispose();
        Assert.Equal(0, child.ReleaseCount);
        child.Dispose();
        Assert.Equal(1, child.ReleaseCount);
    }

    /// <summary>Uncertain submission keeps its optional lifetime reachable when disposal needs an explicit retry.</summary>
    [Fact]
    public void ConditionalHolderRetainsFailedUncertainRelease()
    {
        using var child = new TrackedResource(failures: 1);
        using var holder = new NativeFrameConditionalLifetime(child);
        holder.TakeOwnership();
        Assert.Throws<InvalidOperationException>(holder.Dispose);
        Assert.Equal(0, child.ReleaseCount);
        holder.Dispose();
        holder.Dispose();
        Assert.Equal(1, child.ReleaseCount);
        Assert.Equal(2, child.Attempts);
    }

    /// <summary>Submits two slots without a drain and reuses slot zero while slot one's queue gate remains closed.</summary>
    /// <param name="waitTimeoutMilliseconds">Shared's default deadline or Bethesda's explicit unlimited-wait policy.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(NativeFenceWaiter.DefaultTimeoutMilliseconds)]
    [InlineData(uint.MaxValue)]
    public void TwoPendingSubmissionsReuseOnlyTheirOwnCompletedSlot(uint waitTimeoutMilliseconds)
    {
        using var fixture = new RecorderFixture(waitTimeoutMilliseconds);
        var recorder = fixture.Recorder;
        var first = fixture.CreateCopy(0x12345678U);
        var second = fixture.CreateCopy(0x87654321U);
        var third = fixture.CreateCopy(0xAABBCCDDU);
        var firstGate = fixture.BlockQueue();

        recorder.BeginFrame();
        Assert.Equal(0, recorder.FrameIndex);
        Assert.Equal(1UL, recorder.RecordingGeneration);
        Assert.False(recorder.LastFrameWaitedOnFence);
        RecordCopy(recorder, first);
        var firstResult = recorder.EndFrame();
        AssertSubmitted(firstResult);
        Assert.Equal(0UL, fixture.Fence.CompletedValue);
        Assert.False(firstGate.ForcedOpen);

        var secondGate = fixture.BlockQueue();
        recorder.BeginFrame();
        Assert.Equal(1, recorder.FrameIndex);
        Assert.Equal(2UL, recorder.RecordingGeneration);
        Assert.False(recorder.LastFrameWaitedOnFence);
        RecordCopy(recorder, second);
        var secondResult = recorder.EndFrame();
        AssertSubmitted(secondResult);
        Assert.True(secondResult.FenceValue > firstResult.FenceValue);
        Assert.Equal(0UL, fixture.Fence.CompletedValue);
        Assert.Equal(2, recorder.PendingResourceCount);
        Assert.Equal(0, first.Upload.ReleaseCount);
        Assert.Equal(0, second.Upload.ReleaseCount);
        Assert.False(firstGate.ForcedOpen);
        Assert.False(secondGate.ForcedOpen);

        firstGate.OpenAfterDelay();
        recorder.BeginFrame();
        Assert.Equal(0, recorder.FrameIndex);
        Assert.Equal(3UL, recorder.RecordingGeneration);
        Assert.True(recorder.LastFrameWaitedOnFence);
        Assert.True(recorder.LastFrameFenceWaitMilliseconds > 0);
        Assert.True(fixture.Fence.CompletedValue >= firstResult.FenceValue);
        Assert.True(fixture.Fence.CompletedValue < secondResult.FenceValue);
        Assert.False(secondGate.IsOpen);
        Assert.False(secondGate.ForcedOpen);
        Assert.Equal(0, first.Upload.ReleaseCount);
        recorder.ReleaseCompletedResources();
        Assert.Equal(1, first.Upload.ReleaseCount);
        Assert.Equal(0, second.Upload.ReleaseCount);
        Assert.Equal(1, recorder.PendingResourceCount);
        Assert.Equal(0x12345678U, Read(first.Readback));

        RecordCopy(recorder, third);
        var thirdResult = recorder.EndFrame();
        AssertSubmitted(thirdResult);
        Assert.True(thirdResult.FenceValue > secondResult.FenceValue);
        Assert.Equal(thirdResult.FenceValue, recorder.LastSubmittedFenceValue);
        secondGate.Open();
        recorder.WaitForFence(thirdResult.FenceValue);
        Assert.Equal(thirdResult.FenceValue, recorder.LastSignaledFenceValue);
        Assert.Equal(0, second.Upload.ReleaseCount);
        recorder.ReleaseCompletedResources();
        Assert.Equal(1, second.Upload.ReleaseCount);
        Assert.Equal(1, third.Upload.ReleaseCount);
        Assert.Equal(0, recorder.PendingResourceCount);
        Assert.Equal(0x87654321U, Read(second.Readback));
        Assert.Equal(0xAABBCCDDU, Read(third.Readback));

        recorder.WaitForGpuIdle();
        Assert.True(recorder.LastSignaledFenceValue > thirdResult.FenceValue);
        Assert.Equal(thirdResult.FenceValue, recorder.LastSubmittedFenceValue);
        Assert.False(firstGate.ForcedOpen);
        Assert.False(secondGate.ForcedOpen);
    }

    /// <summary>Abandonment retires its uploads without executing the recorded copy or assigning a submission fence.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void AbortDoesNotExecuteCopyAndReportsAbandonmentOnce()
    {
        using var fixture = new RecorderFixture();
        var recorder = fixture.Recorder;
        var initial = fixture.CreateCopy(0x10203040U);
        recorder.BeginFrame();
        RecordCopy(recorder, initial);
        var submitted = recorder.EndFrame();
        AssertSubmitted(submitted);
        recorder.WaitForFence(submitted.FenceValue);
        recorder.ReleaseCompletedResources();
        var replacement = fixture.CreateCopy(0xDEADBEEFU);
        var participant = new Participant();
        recorder.BeginFrame();
        recorder.EnlistCurrentFrame(participant);
        recorder.EnlistCurrentFrame(participant);
        recorder.RetireAfterCurrentFrame(replacement.Upload, "abandoned upload");
        recorder.CommandList.CopyBufferRegion(initial.Readback, 0, replacement.Upload.Resource!, 0, sizeof(uint));

        var abort = recorder.AbortFrame();
        Assert.True(abort.Aborted);
        Assert.Null(abort.RecordingFailure);
        Assert.Null(abort.NotificationFailure);
        Assert.Null(abort.CleanupFailure);
        Assert.Equal([SubmissionOutcome.DefinitelyAbandoned], participant.Outcomes);
        Assert.Equal(1, replacement.Upload.ReleaseCount);
        Assert.Equal(submitted.FenceValue, recorder.LastSubmittedFenceValue);
        Assert.Equal(submitted.FenceValue, recorder.LastSignaledFenceValue);
        Assert.False(recorder.IsFrameOpen);
        Assert.False(recorder.AbortFrame().Aborted);
        Assert.Equal(0x10203040U, Read(initial.Readback));

        recorder.BeginFrame();
        var resumed = recorder.EndFrame();
        AssertSubmitted(resumed);
        Assert.True(resumed.FenceValue > submitted.FenceValue);
        recorder.WaitForFence(resumed.FenceValue);
        Assert.Equal(0x10203040U, Read(initial.Readback));
    }

    /// <summary>
    ///     Foreign threads and lifetime callbacks cannot reset recording, while published fence diagnostics remain
    ///     readable.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ThreadAndCallbackReentryAreRejectedWithoutLosingSubmission()
    {
        using var fixture = new RecorderFixture();
        var recorder = fixture.Recorder;
        Exception? foreignFailure = null;
        var foreign = new Thread(() => foreignFailure = Record.Exception(recorder.BeginFrame)) { IsBackground = true };
        foreign.Start();
        Assert.True(foreign.Join(TimeSpan.FromSeconds(5)));
        Assert.IsType<InvalidOperationException>(foreignFailure);
        Assert.False(recorder.IsFrameOpen);
        Exception? notificationReentry = null;
        Exception? cleanupReentry = null;
        ulong notifiedFence = 0;
        var participant = new Participant(() =>
        {
            notifiedFence = recorder.LastSubmittedFenceValue;
            notificationReentry = Record.Exception(recorder.BeginFrame);
            throw new InvalidOperationException("Injected participant notification failure.");
        });
        var independentParticipant = new Participant();
        var child = fixture.Own(new TrackedResource(callback: () =>
            cleanupReentry = Record.Exception(recorder.WaitForGpuIdle)));
        recorder.BeginFrame();
        recorder.EnlistCurrentFrame(participant);
        recorder.EnlistCurrentFrame(independentParticipant);
        recorder.RetireAfterCurrentFrame(child, "callback guard");
        var result = recorder.EndFrame();
        Assert.True(result.Succeeded);
        Assert.Null(result.SubmissionFailure);
        Assert.Null(result.CleanupFailure);
        Assert.IsType<AggregateException>(result.NotificationFailure);
        Assert.Equal(result.FenceValue, notifiedFence);
        Assert.Equal([SubmissionOutcome.Submitted], participant.Outcomes);
        Assert.Equal([SubmissionOutcome.Submitted], independentParticipant.Outcomes);
        Assert.IsType<InvalidOperationException>(notificationReentry);
        recorder.WaitForFence(result.FenceValue);
        recorder.ReleaseCompletedResources();
        Assert.IsType<InvalidOperationException>(cleanupReentry);
        Assert.Equal(1, child.ReleaseCount);
        recorder.BeginFrame();
        Assert.True(recorder.AbortFrame().Aborted);
    }

    /// <summary>
    ///     A failed retired child retains its prerequisite stage and retries without changing the completed GPU
    ///     submission.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void FenceRetirementRetainsFailedChildrenAndLaterStagesForRetry()
    {
        using var fixture = new RecorderFixture();
        var recorder = fixture.Recorder;
        var child = fixture.Own(new TrackedResource(failures: 1));
        var prerequisite = fixture.Own(new TrackedResource());
        recorder.BeginFrame();
        recorder.RetireAfterCurrentFrame(child, "retry child");
        recorder.RetireAfterCurrentFrame(prerequisite, "blocked prerequisite", 1);
        var result = recorder.EndFrame();
        AssertSubmitted(result);
        recorder.WaitForFence(result.FenceValue);
        Assert.Throws<AggregateException>(recorder.ReleaseCompletedResources);
        Assert.Equal(1, child.Attempts);
        Assert.Equal(0, child.ReleaseCount);
        Assert.Equal(0, prerequisite.Attempts);
        Assert.Equal(2, recorder.PendingResourceCount);
        Assert.Equal(result.FenceValue, recorder.LastSubmittedFenceValue);
        Assert.False(recorder.IsSubmissionPoisoned);
        recorder.ReleaseCompletedResources();
        Assert.Equal(2, child.Attempts);
        Assert.Equal(1, child.ReleaseCount);
        Assert.Equal(1, prerequisite.ReleaseCount);
        Assert.False(recorder.HasPendingResources);
        recorder.ReleaseCompletedResources();
        Assert.Equal(2, child.Attempts);
    }

    /// <summary>A queue drain while recording cannot authorize releasing a later submission before its new fence completes.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void SubmissionAfterIdleWaitInvalidatesEarlierShutdownProof()
    {
        using var fixture = new RecorderFixture();
        var recorder = fixture.Recorder;
        var copy = fixture.CreateCopy(0x13579BDFU);
        ulong submittedFence = 0;
        var releaseGuard = fixture.Own(new TrackedResource(callback: () =>
            Assert.True(fixture.Fence.CompletedValue >= submittedFence,
                "Shutdown released resources before the submission following the earlier idle wait completed.")));
        recorder.BeginFrame();
        recorder.RetireAfterCurrentFrame(releaseGuard, "shutdown completion guard");
        // Keep native dependencies retained if the guard detects premature release in a regression.
        recorder.RetireAfterCurrentFrame(copy.Upload, "post-idle copy upload", 1);
        recorder.CommandList.CopyBufferRegion(copy.Readback, 0, copy.Upload.Resource!, 0, sizeof(uint));
        recorder.WaitForGpuIdle();
        var earlierIdleFence = recorder.LastSignaledFenceValue;
        Assert.True(recorder.IsFrameOpen);
        Assert.True(fixture.Fence.CompletedValue >= earlierIdleFence);
        Assert.Equal(0, copy.Upload.ReleaseCount);

        var gate = fixture.BlockQueue();
        var result = recorder.EndFrame();
        AssertSubmitted(result);
        submittedFence = result.FenceValue;
        Assert.True(submittedFence > earlierIdleFence);
        Assert.True(fixture.Fence.CompletedValue < submittedFence);
        Assert.False(gate.IsOpen);
        gate.OpenAfterDelay();
        recorder.Dispose();

        Assert.True(recorder.IsDisposed);
        Assert.True(fixture.Fence.CompletedValue >= submittedFence);
        Assert.True(recorder.LastSignaledFenceValue > submittedFence);
        Assert.False(gate.ForcedOpen);
        Assert.Equal(1, releaseGuard.ReleaseCount);
        Assert.Equal(1, copy.Upload.ReleaseCount);
        Assert.Equal(0x13579BDFU, Read(copy.Readback));
    }

    /// <summary>Shutdown proves queue completion and keeps native recording prerequisites until failed child cleanup succeeds.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ShutdownIsRetryableAndDoesNotDisposeBorrowedQueueOrDevice()
    {
        using var fixture = new RecorderFixture();
        var recorder = fixture.Recorder;
        var copy = fixture.CreateCopy(0x55667788U);
        var child = fixture.Own(new TrackedResource(failures: 1));
        var commands = recorder.CommandList;
        recorder.BeginFrame();
        RecordCopy(recorder, copy);
        recorder.RetireAfterCurrentFrame(child, "shutdown retry child");
        var result = recorder.EndFrame();
        AssertSubmitted(result);
        Assert.Throws<AggregateException>(recorder.Dispose);
        Assert.True(fixture.Fence.CompletedValue >= result.FenceValue);
        Assert.NotEqual(IntPtr.Zero, commands.NativePointer);
        Assert.Equal(0, child.ReleaseCount);
        Assert.Equal(0x55667788U, Read(copy.Readback));
        recorder.Dispose();
        Assert.True(recorder.IsDisposed);
        Assert.Equal(IntPtr.Zero, commands.NativePointer);
        Assert.Equal(1, child.ReleaseCount);
        recorder.Dispose();
        Assert.Equal(2, child.Attempts);
        using var borrowedDeviceProbe = fixture.Device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, borrowedDeviceProbe.NativePointer);
        Assert.NotEqual(IntPtr.Zero, fixture.Queue.NativePointer);
        Assert.NotEqual(IntPtr.Zero, fixture.Fence.NativePointer);
    }

    /// <summary>Checks both native success and the separately reported managed ownership boundaries.</summary>
    private static void AssertSubmitted(NativeFrameSubmissionResult result)
    {
        Assert.Equal(SubmissionOutcome.Submitted, result.Outcome);
        Assert.True(result.FenceValue > 0);
        Assert.Null(result.SubmissionFailure);
        Assert.Null(result.NotificationFailure);
        Assert.Null(result.CleanupFailure);
    }

    /// <summary>Retains the actual upload before recording its four-byte GPU copy.</summary>
    private static void RecordCopy(NativeFrameRecorder recorder, CopyResources copy)
    {
        recorder.RetireAfterCurrentFrame(copy.Upload, "copy upload");
        recorder.CommandList.CopyBufferRegion(copy.Readback, 0, copy.Upload.Resource!, 0, sizeof(uint));
    }

    /// <summary>Reads a copy destination only after the caller established the corresponding submission fence.</summary>
    private static uint Read(ID3D12Resource readback)
    {
        var values = readback.Map<uint>(0, 1);
        try
        {
            return values[0];
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Pairs the recorder-owned staging allocation with a fixture-owned readback destination.</summary>
    private sealed record CopyResources(TrackedResource Upload, ID3D12Resource Readback);

    /// <summary>Records exactly-once outcomes and optionally exercises the recorder's callback access guard.</summary>
    private sealed class Participant(Action? callback = null) : ISubmissionParticipant
    {
        internal List<SubmissionOutcome> Outcomes { get; } = [];

        /// <summary>Appends the final outcome before running the test callback.</summary>
        public void OnSubmissionOutcome(SubmissionOutcome outcome)
        {
            Outcomes.Add(outcome);
            callback?.Invoke();
        }
    }

    /// <summary>
    ///     Counts successful native releases and supports a bounded synthetic failure before ownership transfer
    ///     completes.
    /// </summary>
    private sealed class TrackedResource(ID3D12Resource? resource = null, int failures = 0, Action? callback = null)
        : IDisposable
    {
        internal ID3D12Resource? Resource { get; } = resource;
        internal int Attempts { get; private set; }
        internal int ReleaseCount { get; private set; }

        /// <summary>Leaves ownership intact on failure and makes later successful disposal idempotent.</summary>
        public void Dispose()
        {
            if (ReleaseCount != 0)
            {
                return;
            }

            Attempts++;
#pragma warning disable S3877 // Deliberate release failure verifies that the production owner retains resources for retry.
            if (failures-- > 0)
            {
                throw new InvalidOperationException("Injected retained-resource release failure.");
            }
#pragma warning restore S3877
            callback?.Invoke();
            Resource?.Dispose();
            ReleaseCount++;
        }
    }

    /// <summary>Retains the complete test device graph when native completion cannot be proven during teardown.</summary>
    private sealed class RecorderFixture : IDisposable
    {
        private static readonly ConcurrentBag<RecorderFixture> Unretired = new();
        private readonly List<QueueGate> _gates = [];
        private readonly List<IDisposable> _owned = [];
        private bool _disposed;

        /// <summary>Creates an explicit WARP device and a shared recorder borrowing its direct queue and fence.</summary>
        /// <param name="waitTimeoutMilliseconds">
        ///     Selected native wait policy; test queue gates always have an independent
        ///     emergency release.
        /// </param>
        internal RecorderFixture(uint waitTimeoutMilliseconds = NativeFenceWaiter.DefaultTimeoutMilliseconds)
        {
            try
            {
                Device = Own(ShaderPipelineGpuFixture.CreateWarpDevice());
                Queue = Own(
                    Device.CreateCommandQueue<ID3D12CommandQueue>(new CommandQueueDescription(CommandListType.Direct)));
                Fence = Own(Device.CreateFence<ID3D12Fence>());
                Recorder = new NativeFrameRecorder(Device, Queue, Fence, waitTimeoutMilliseconds);
                Recorder.Initialize();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal ID3D12Device Device { get; }
        internal ID3D12CommandQueue Queue { get; }
        internal ID3D12Fence Fence { get; }
        internal NativeFrameRecorder Recorder { get; }

        /// <summary>Opens every gate before recorder teardown and preserves all dependencies if completion remains uncertain.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                foreach (var gate in _gates)
                {
                    gate.Open();
                }

                Recorder?.Dispose();
            }
            catch
            {
                Unretired.Add(this);
                throw;
            }

            for (var index = _owned.Count - 1; index >= 0; index--)
            {
                _owned[index].Dispose();
            }

            _owned.Clear();
        }

        /// <summary>Retains test dependencies until the recorder has proved all queue uses retired.</summary>
        internal T Own<T>(T value) where T : IDisposable
        {
            _owned.Add(value);
            return value;
        }

        /// <summary>Creates one initialized upload and its readback, retaining fallback ownership through test failure.</summary>
        internal CopyResources CreateCopy(uint value)
        {
            var upload = Own(new TrackedResource(Device.CreateCommittedResource<ID3D12Resource>(
                HeapProperties.UploadHeapProperties, HeapFlags.None, ResourceDescription.Buffer(sizeof(uint)),
                ResourceStates.GenericRead)));
            var resource = upload.Resource!;
            var values = resource.Map<uint>(0, 1);
            try
            {
                values[0] = value;
            }
            finally
            {
                resource.Unmap(0, new Range(0, sizeof(uint)));
            }

            var readback = Own(Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
                HeapFlags.None, ResourceDescription.Buffer(sizeof(uint)), ResourceStates.CopyDest));
            return new CopyResources(upload, readback);
        }

        /// <summary>Inserts an unsignaled native wait with an independent bounded emergency release.</summary>
        internal QueueGate BlockQueue()
        {
            var gate = Own(new QueueGate(Device, Queue));
            _gates.Add(gate);
            return gate;
        }
    }

    /// <summary>
    ///     Blocks native queue execution until requested, with a three-second fallback that makes a failed assertion
    ///     safe.
    /// </summary>
    private sealed class QueueGate : IDisposable
    {
        private readonly ID3D12Fence _fence;
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _worker;
        private int _delayMilliseconds;
        private Exception? _failure;
        private int _forced;

        /// <summary>Starts a dedicated gate release worker before inserting the native wait.</summary>
        internal QueueGate(ID3D12Device device, ID3D12CommandQueue queue)
        {
            _fence = device.CreateFence<ID3D12Fence>();
            _worker = new Thread(ReleaseWhenRequested) { IsBackground = true };
            _worker.Start();
            queue.Wait(_fence, 1).CheckError();
        }

        /// <summary>
        ///     Reports whether the release worker recorded its three-second timeout, independently of native fence
        ///     completion.
        /// </summary>
        internal bool ForcedOpen => Volatile.Read(ref _forced) != 0;

        /// <summary>Reports whether the native fence's completed value is at least one without waiting for queue work.</summary>
        internal bool IsOpen => _fence.CompletedValue >= 1;

        /// <summary>Joins the worker after queue retirement before releasing its native fence and wait handle.</summary>
        public void Dispose()
        {
            Open();
#pragma warning disable S3877 // A failed test gate teardown must report failure rather than imply successful GPU retirement.
            if (!_worker.Join(TimeSpan.FromSeconds(5)))
            {
                throw new InvalidOperationException("The bounded native queue gate worker did not stop.");
            }

            _fence.Dispose();
            _release.Dispose();
            if (_failure is not null)
            {
                throw new InvalidOperationException("The native queue gate failed.", _failure);
            }
#pragma warning restore S3877
        }

        /// <summary>Allows the calling thread to enter its native fence wait before opening this gate.</summary>
        internal void OpenAfterDelay()
        {
            Volatile.Write(ref _delayMilliseconds, 150);
            _release.Set();
        }

        /// <summary>Unblocks the native queue immediately, including cleanup after a failed assertion.</summary>
        internal void Open()
        {
            Volatile.Write(ref _delayMilliseconds, 0);
            _release.Set();
            _fence.Signal(1);
        }

        /// <summary>Signals from a separate CPU thread, recording unexpected native errors for the owner to report.</summary>
        private void ReleaseWhenRequested()
        {
            try
            {
                if (!_release.Wait(TimeSpan.FromSeconds(3)))
                {
                    Interlocked.Exchange(ref _forced, 1);
                }

                var delay = Volatile.Read(ref _delayMilliseconds);
                if (delay > 0)
                {
                    Thread.Sleep(delay);
                }

                _fence.Signal(1);
            }
            catch (Exception error)
            {
                _failure = error;
            }
        }
    }
}
