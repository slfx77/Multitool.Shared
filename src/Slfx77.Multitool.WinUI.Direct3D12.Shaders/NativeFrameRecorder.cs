// SPDX-License-Identifier: 0BSD
// Adapted from owned BethesdaMultitool GpuCommandRecorder12. Presentation and application policy remain caller-owned.

using System.Diagnostics;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Records on two fence-protected allocator slots, allowing CPU work to overlap the preceding GPU frame.</summary>
/// <remarks>
///     The device, direct queue and fence are borrowed and must outlive every successful cleanup. This owner is
///     the exclusive signaler of that fence; other users may observe it but must not change its timeline. It owns
///     no swap chain, present loop, camera clock or resource-update policy. A slot is reusable only after its exact
///     signal completes. Callers must separately protect mapped uploads and descriptor slots from earlier readers.
///     Native operations and lifetime callbacks belong to the creating thread. Read-only scalar diagnostics remain
///     available during notification. Retain this owner before calling Initialize and after any cleanup failure.
/// </remarks>
public sealed class NativeFrameRecorder : IDisposable
{
    /// <summary>Number of independently protected command allocator and dynamic-resource slots.</summary>
    public const int FramesInFlight = 2;

    private readonly ID3D12CommandAllocator?[] _allocators = new ID3D12CommandAllocator?[FramesInFlight];

    private readonly ID3D12Device _device;
    private readonly ID3D12Fence _fence;
    private readonly ID3D12CommandQueue _queue;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly ulong[] _slotFences = new ulong[FramesInFlight];
    private readonly SubmissionResourceRetirement _submissions = new(65_536);
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly uint _waitTimeoutMilliseconds;
    private bool _callbackActive;
    private ID3D12GraphicsCommandList? _commands;
    private bool _frameOpen;
    private bool _initializationAttempted;
    private bool _initialized;
    private ulong _nextFence = 1;
    private bool _retirementProven;
    private bool _waitAccumulating;
    private AutoResetEvent? _waitEvent;

    /// <summary>Creates an empty owner and registers cleanup before any native allocation.</summary>
    /// <param name="device">Borrowed device used to allocate direct command machinery.</param>
    /// <param name="queue">Borrowed direct queue on that exact device, also used by caller-owned presentation.</param>
    /// <param name="fence">Borrowed exclusive recorder fence, with no uncompleted external signals.</param>
    /// <param name="waitTimeoutMilliseconds">
    ///     Positive native wait deadline, defaulting to five seconds; uint.MaxValue
    ///     explicitly preserves an unlimited owner policy.
    /// </param>
    /// <exception cref="ArgumentNullException">A borrowed prerequisite is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The wait deadline is zero.</exception>
    public NativeFrameRecorder(ID3D12Device device, ID3D12CommandQueue queue, ID3D12Fence fence,
        uint waitTimeoutMilliseconds = NativeFenceWaiter.DefaultTimeoutMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(fence);
        ArgumentOutOfRangeException.ThrowIfZero(waitTimeoutMilliseconds);
        _device = device;
        _queue = queue;
        _fence = fence;
        _waitTimeoutMilliseconds = waitTimeoutMilliseconds;
        _resources.Add(ReleaseSubmissionResourcesAfterRetirement, "frame submission resources");
        _resources.Add(ReleaseCommandList, "frame command list", 1);
        for (var index = 0; index < FramesInFlight; index++)
        {
            var slot = index;
            _resources.Add(() => ReleaseAllocator(slot), "frame command allocator", 2);
        }

        _resources.Add(ReleaseWaitEvent, "frame completion event", 3);
    }

    /// <summary>Gets the slot to be recorded next, or the currently open slot.</summary>
    public int FrameIndex { get; private set; }

    /// <summary>Gets the monotonic identity of the most recently opened recording.</summary>
    public ulong RecordingGeneration { get; private set; }

    /// <summary>Gets whether initialization completed and retirement has not begun.</summary>
    public bool IsInitialized => _initialized && !IsDisposed;

    /// <summary>Gets whether retirement has begun, including cleanup retained for retry.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets whether an active list remains available for caller recording.</summary>
    public bool IsFrameOpen => _frameOpen && !IsDisposed;

    /// <summary>Gets whether a native recording/submission failure permanently prevents further frames.</summary>
    public bool IsSubmissionPoisoned { get; private set; }

    /// <summary>Gets the exact last-use signal protecting the current allocator slot.</summary>
    public ulong CurrentSlotFenceValue => _slotFences[FrameIndex];

    /// <summary>Gets the successful signal for the most recently accepted command list, before participant notification.</summary>
    public ulong LastSubmittedFenceValue { get; private set; }

    /// <summary>Gets the latest successful signal, including explicit full-queue retirement signals.</summary>
    public ulong LastSignaledFenceValue { get; private set; }

    /// <summary>Gets the latest verified healthy native completion observation.</summary>
    public ulong LastCompletedFenceValue { get; private set; }

    /// <summary>Gets the borrowed fence's actual value, including its device-removal sentinel, on the owner thread.</summary>
    public ulong CompletedFenceValue
    {
        get
        {
            VerifyThread();
            return _fence.CompletedValue;
        }
    }

    /// <summary>Gets whether possible execution still lacks a successful covering signal.</summary>
    public bool HasUnfencedSubmission { get; private set; }

    /// <summary>Gets whether recorded native work remains conservatively outstanding.</summary>
    public bool HasSubmittedWork => HasUnfencedSubmission || LastSubmittedFenceValue > LastCompletedFenceValue;

    /// <summary>Gets retained recording resource registrations, including failed cleanup, on the owner thread.</summary>
    public int PendingResourceCount
    {
        get
        {
            VerifyThread();
            return _submissions.PendingResourceCount;
        }
    }

    /// <summary>Gets whether recording resources remain retained, independently of completed GPU execution.</summary>
    public bool HasPendingResources => PendingResourceCount != 0;

    /// <summary>Gets accumulated slot-wait time, including a pre-input wait followed by BeginFrame's recheck.</summary>
    public double LastFrameFenceWaitMilliseconds { get; private set; }

    /// <summary>Gets whether the current frame's slot required a native wait.</summary>
    public bool LastFrameWaitedOnFence { get; private set; }

    /// <summary>Gets the borrowed command list; callers may record only while IsFrameOpen is true.</summary>
    /// <remarks>Do not close, reset, execute or dispose this borrowed object independently.</remarks>
    public ID3D12GraphicsCommandList CommandList => GetCommandListForRecovery();

    /// <summary>Establishes queue retirement or observes actual device removal before retryable native cleanup.</summary>
    /// <remarks>
    ///     A failed wait retains the event, allocators, list and submission resources. The borrowed device is never
    ///     removed here.
    /// </remarks>
    public void Dispose()
    {
        VerifyMutation();
        IsDisposed = true;
        if (!_retirementProven)
        {
            if (!_initialized || _device.DeviceRemovedReason.Failure)
            {
                _retirementProven = true;
            }
            else
            {
                try
                {
                    WaitForGpuIdleCore();
                }
                catch
                {
                    if (!_device.DeviceRemovedReason.Failure)
                    {
                        throw;
                    }

                    _retirementProven = true;
                }
            }
        }

        _resources.Dispose();
    }

    /// <summary>Creates both allocators, the reusable list and completion event, retaining partial initialization.</summary>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was already attempted, access is invalid, or the device is
    ///     removed.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    public void Initialize()
    {
        VerifyMutation();
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Native recorder initialization is one-shot.");
        }

        _initializationAttempted = true;
        _device.DeviceRemovedReason.CheckError();
        var completed = ReadHealthyCompletion();
        if (completed == ulong.MaxValue - 1)
        {
            throw new InvalidOperationException("The borrowed fence has exhausted ordinary signal values.");
        }

        _nextFence = completed + 1;
        LastSignaledFenceValue = completed;
        _waitEvent = new AutoResetEvent(false);
        for (var index = 0; index < FramesInFlight; index++)
        {
            _allocators[index] = _device.CreateCommandAllocator<ID3D12CommandAllocator>(CommandListType.Direct);
        }

        _commands = _device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _allocators[0]!);
        _commands.Close();
        _initialized = true;
    }

    /// <summary>Returns the owned list for application recovery without requiring an open recording.</summary>
    /// <returns>A borrowed list retained until successful recorder cleanup.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The list is absent, access is on another thread, or a lifetime callback is
    ///     active.
    /// </exception>
    public ID3D12GraphicsCommandList GetCommandListForRecovery()
    {
        VerifyMutation();
        return _commands ?? throw new InvalidOperationException("The native recorder has no retained command list.");
    }

    /// <summary>Waits for only the current slot before the caller samples input or updates slot-owned data.</summary>
    /// <remarks>No list is reset and no resource callback runs. BeginFrame rechecks the same slot.</remarks>
    public void WaitForFrameSlot()
    {
        VerifyRecordingAdmission();
        if (_frameOpen)
        {
            return;
        }

        WaitForCurrentSlot();
    }

    /// <summary>Waits for the selected slot, resets its allocator/list and opens a new recording.</summary>
    /// <remarks>Cleanup is explicit through ReleaseCompletedResources, so adapters choose their existing failure policy.</remarks>
    /// <exception cref="InvalidOperationException">
    ///     A frame is already open, generation is exhausted, or native admission
    ///     failed.
    /// </exception>
    public void BeginFrame()
    {
        VerifyRecordingAdmission();
        if (_frameOpen)
        {
            throw new InvalidOperationException("A native frame is already being recorded.");
        }

        if (RecordingGeneration == ulong.MaxValue)
        {
            throw new InvalidOperationException("Native recording generations are exhausted.");
        }

        WaitForCurrentSlot();
        try
        {
            _allocators[FrameIndex]!.Reset();
            _commands!.Reset(_allocators[FrameIndex]!);
            _submissions.BeginRecording();
            _frameOpen = true;
            _retirementProven = false;
            RecordingGeneration++;
        }
        catch
        {
            IsSubmissionPoisoned = true;
            throw;
        }
    }

    /// <summary>Retains a recording-exclusive resource before execution, without disposing it on rejected admission.</summary>
    /// <param name="resource">Owned resource or retryable group whose last use belongs to this recording.</param>
    /// <param name="label">Stable diagnostic label.</param>
    /// <param name="stage">Nonnegative release stage within this recording's group.</param>
    public void RetireAfterCurrentFrame(IDisposable resource, string label = "current-frame GPU resource",
        int stage = 0)
    {
        VerifyOpenRecording();
        _submissions.Retain(resource, label, stage);
    }

    /// <summary>Enlists an exact provisional publication owner for one real native submission outcome.</summary>
    /// <param name="participant">Borrowed participant, deduplicated by identity within the current recording.</param>
    public void EnlistCurrentFrame(ISubmissionParticipant participant)
    {
        VerifyOpenRecording();
        _submissions.Enlist(participant);
    }

    /// <summary>Submits and immediately signals the current slot without waiting for GPU execution.</summary>
    /// <param name="retainIfUnfenced">Optional caller lifetime transferred only when execution becomes uncertain.</param>
    /// <returns>Separate native, participant and cleanup results, with slot state finalized before return.</returns>
    /// <remarks>LastSubmittedFenceValue is assigned before successful participant notification; FrameIndex advances afterward.</remarks>
    public NativeFrameSubmissionResult EndFrame(IDisposable? retainIfUnfenced = null)
    {
        VerifyOpenRecording();
        NativeFrameConditionalLifetime? conditional = null;
        ulong signal;
        try
        {
            signal = ReserveSignalValue();
            _commands!.Close();
            if (retainIfUnfenced is not null)
            {
                conditional = new NativeFrameConditionalLifetime(retainIfUnfenced);
                _submissions.Retain(conditional, "conditional unfenced lifetime");
            }

            _submissions.MarkSubmissionPossible();
        }
        catch (Exception failure)
        {
            return FinishFailedSubmission(failure, false, conditional);
        }

        // A caller may have drained earlier queue work while this recording remained open.
        // That earlier proof cannot cover the execution we are about to attempt.
        _retirementProven = false;
        HasUnfencedSubmission = true;
        try
        {
            _queue.ExecuteCommandList(_commands);
            _queue.Signal(_fence, signal).CheckError();
        }
        catch (Exception failure)
        {
            return FinishFailedSubmission(failure, true, conditional);
        }

        conditional?.KeepCallerOwnership();
        _slotFences[FrameIndex] = signal;
        LastSignaledFenceValue = signal;
        LastSubmittedFenceValue = signal;
        var notification = NotifyOutcome(SubmissionOutcome.Submitted);
        Exception? associationFailure = null;
        try
        {
            _submissions.AssociateUnfenced(signal);
            HasUnfencedSubmission = false;
        }
        catch (Exception failure)
        {
            IsSubmissionPoisoned = true;
            associationFailure = failure;
        }
        finally
        {
            AdvanceFrame();
        }

        return new NativeFrameSubmissionResult(SubmissionOutcome.Submitted, signal,
            associationFailure, notification, null);
    }

    /// <summary>Abandons an unsubmitted list, rotates its slot and independently attempts ready resource cleanup.</summary>
    /// <returns>No-op when no frame is open; otherwise the independent Close, notification and cleanup errors.</returns>
    /// <remarks>Abandonment never retires earlier submissions. Failed cleanup stays owned for explicit retry.</remarks>
    public NativeFrameAbortResult AbortFrame()
    {
        VerifyMutation();
        if (!_frameOpen)
        {
            return default;
        }

        Exception? recordingFailure = null;
        try
        {
            _commands!.Close();
        }
        catch (Exception failure)
        {
            IsSubmissionPoisoned = true;
            recordingFailure = failure;
        }

        var notification = NotifyOutcome(SubmissionOutcome.DefinitelyAbandoned);
        Exception? cleanup = null;
        try
        {
            ReleaseCompletedCore(0);
        }
        catch (Exception failure)
        {
            cleanup = failure;
        }
        finally
        {
            AdvanceFrame();
        }

        return new NativeFrameAbortResult(true, recordingFailure, notification, cleanup);
    }

    /// <summary>Waits for an already-signaled target without inserting a new queue signal or releasing resources.</summary>
    /// <param name="target">Exact successful recorder signal, or zero for a no-op.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is terminal or was not signaled by this recorder.</exception>
    public void WaitForFence(ulong target)
    {
        VerifyInitialized();
        if (target == 0)
        {
            return;
        }

        if (target == ulong.MaxValue || target > LastSignaledFenceValue)
        {
            throw new ArgumentOutOfRangeException(nameof(target), "The target has no successful recorder signal.");
        }

        WaitForFenceCore(target);
    }

    /// <summary>Signals complete queue coverage, waits for it, and associates uncertain submissions without running cleanup.</summary>
    /// <remarks>An active unsubmitted list remains open. Failed waits retain every resource and grant no retirement proof.</remarks>
    public void WaitForGpuIdle()
    {
        VerifyInitialized();
        WaitForGpuIdleCore();
    }

    /// <summary>Releases abandoned or fence-completed groups and retains all failed cleanup for retry.</summary>
    /// <exception cref="AggregateException">Independent release failures remain owned.</exception>
    public void ReleaseCompletedResources()
    {
        VerifyInitialized();
        ReleaseCompletedCore(ReadHealthyCompletion());
    }

    /// <summary>Discards active recording and releases all groups after caller-proven queue idle or actual device removal.</summary>
    /// <remarks>This explicit proof boundary never waits or infers retirement from a frame count or presentation.</remarks>
    /// <exception cref="AggregateException">Recording or release errors remain reported; failed resource cleanup stays owned.</exception>
    public void ReleaseAllAfterRetirement()
    {
        VerifyMutation();
        _retirementProven = true;
        Exception? closeFailure = null;
        if (_frameOpen)
        {
            try
            {
                _commands!.Close();
            }
            catch (Exception failure)
            {
                IsSubmissionPoisoned = true;
                closeFailure = failure;
            }
        }

        Exception? releaseFailure = null;
        try
        {
            ReleaseSubmissionResourcesAfterRetirement();
        }
        catch (Exception failure)
        {
            releaseFailure = failure;
        }

        if (closeFailure is not null && releaseFailure is not null)
        {
            throw new AggregateException("Native frame retirement reported independent failures.", closeFailure,
                releaseFailure);
        }

        if (closeFailure is not null)
        {
            throw new AggregateException("Native recording could not close after retirement.", closeFailure);
        }

        if (releaseFailure is not null)
        {
            throw new AggregateException("Native submission cleanup remains pending.", releaseFailure);
        }
    }

    /// <summary>
    ///     Stops and releases this owner after the caller proves all GPU uses retired; partial initialization is
    ///     supported.
    /// </summary>
    /// <remarks>Failed child releases retain their fields and dependent native objects for another disposal attempt.</remarks>
    public void DisposeAfterRetirement()
    {
        VerifyMutation();
        IsDisposed = true;
        _retirementProven = true;
        _resources.Dispose();
    }

    /// <summary>Waits for the chosen slot while preserving one accumulated timing sample across repeated prechecks.</summary>
    private void WaitForCurrentSlot()
    {
        _device.DeviceRemovedReason.CheckError();
        if (!_waitAccumulating)
        {
            LastFrameWaitedOnFence = false;
            LastFrameFenceWaitMilliseconds = 0;
            _waitAccumulating = true;
        }

        var target = CurrentSlotFenceValue;
        if (target == 0 || ReadHealthyCompletion() >= target)
        {
            return;
        }

        LastFrameWaitedOnFence = true;
        var started = Stopwatch.GetTimestamp();
        try
        {
            WaitForFenceCore(target);
        }
        finally
        {
            LastFrameFenceWaitMilliseconds += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }
    }

    /// <summary>Verifies an exact healthy signal completion without signaling or invoking resource callbacks.</summary>
    /// <param name="target">Nonzero known recorder signal.</param>
    private void WaitForFenceCore(ulong target)
    {
        _device.DeviceRemovedReason.CheckError();
        LastCompletedFenceValue = Math.Max(LastCompletedFenceValue,
            NativeFenceWaiter.WaitForFence(_fence, target, _waitEvent!, _waitTimeoutMilliseconds));
        _device.DeviceRemovedReason.CheckError();
    }

    /// <summary>Signals coverage for every preceding queue operation, including uncertain execution, and verifies it.</summary>
    private void WaitForGpuIdleCore()
    {
        _device.DeviceRemovedReason.CheckError();
        var signal = ReserveSignalValue();
        _queue.Signal(_fence, signal).CheckError();
        LastSignaledFenceValue = signal;
        _submissions.AssociateUnfenced(signal);
        HasUnfencedSubmission = false;
        WaitForFenceCore(signal);
        Array.Clear(_slotFences);
        _retirementProven = true;
    }

    /// <summary>Observes completion while rejecting the terminal sentinel and retaining monotonic diagnostics.</summary>
    /// <returns>Actual healthy completion value.</returns>
    private ulong ReadHealthyCompletion()
    {
        var completed = _fence.CompletedValue;
        if (completed == ulong.MaxValue)
        {
            throw new InvalidOperationException(
                "The native frame fence reports device removal, not ordinary completion.");
        }

        LastCompletedFenceValue = Math.Max(LastCompletedFenceValue, completed);
        return completed;
    }

    /// <summary>Finalizes a failed frame without losing the distinction between absent and possible execution.</summary>
    /// <param name="failure">Original admission, recording, execution or signal failure.</param>
    /// <param name="possible">True once Execute may have consumed the command list.</param>
    /// <param name="conditional">Pre-admitted borrowed lifetime, if supplied by the caller.</param>
    /// <returns>Complete independent errors after poisoning and rotating the slot.</returns>
    private NativeFrameSubmissionResult FinishFailedSubmission(Exception failure, bool possible,
        NativeFrameConditionalLifetime? conditional)
    {
        var outcome = possible ? SubmissionOutcome.SubmissionUncertain : SubmissionOutcome.DefinitelyAbandoned;
        if (possible)
        {
            conditional?.TakeOwnership();
        }
        else
        {
            conditional?.KeepCallerOwnership();
        }

        var notification = NotifyOutcome(outcome);
        Exception? cleanup = null;
        try
        {
            if (!possible)
            {
                ReleaseCompletedCore(0);
            }
        }
        catch (Exception cleanupFailure)
        {
            cleanup = cleanupFailure;
        }
        finally
        {
            IsSubmissionPoisoned = true;
            AdvanceFrame();
        }

        return new NativeFrameSubmissionResult(outcome, 0, failure, notification, cleanup);
    }

    /// <summary>Reports one actual submission outcome while blocking mutation reentry but permitting scalar diagnostics.</summary>
    /// <param name="outcome">Outcome already established by the native path.</param>
    /// <returns>Independent notification error, or null after successful notification.</returns>
    private Exception? NotifyOutcome(SubmissionOutcome outcome)
    {
        _callbackActive = true;
        try
        {
            if (outcome == SubmissionOutcome.DefinitelyAbandoned)
            {
                _submissions.AbandonRecording();
            }
            else
            {
                _submissions.ReportSubmission(outcome);
            }

            return null;
        }
        catch (Exception failure)
        {
            return failure;
        }
        finally
        {
            _callbackActive = false;
        }
    }

    /// <summary>Runs only eligible releases under the recorder's callback guard.</summary>
    /// <param name="completed">Observed healthy completion, or zero to release only abandoned recordings.</param>
    private void ReleaseCompletedCore(ulong completed)
    {
        _callbackActive = true;
        try
        {
            _submissions.ReleaseCompleted(completed);
        }
        finally
        {
            _callbackActive = false;
        }
    }

    /// <summary>Drains all submissions after established retirement before native recording objects may release.</summary>
    private void ReleaseSubmissionResourcesAfterRetirement()
    {
        _callbackActive = true;
        try
        {
            _submissions.ReleaseAllAfterRetirement();
        }
        finally
        {
            _callbackActive = false;
            _frameOpen = false;
            HasUnfencedSubmission = false;
        }
    }

    /// <summary>Reserves an ordinary positive signal value before execution becomes possible.</summary>
    /// <returns>A unique value, with zero and the device-removal sentinel excluded.</returns>
    private ulong ReserveSignalValue()
    {
        if (_nextFence == ulong.MaxValue)
        {
            throw new InvalidOperationException("Native frame signals have exhausted the ordinary fence domain.");
        }

        return _nextFence++;
    }

    /// <summary>Ends the recording and advances the next slot after callbacks observe the submitted slot.</summary>
    private void AdvanceFrame()
    {
        FrameIndex = (FrameIndex + 1) % FramesInFlight;
        _frameOpen = false;
        _waitAccumulating = false;
    }

    /// <summary>Releases the owned command list once, keeping its field when native release fails.</summary>
    private void ReleaseCommandList()
    {
        _commands?.Dispose();
        _commands = null;
    }

    /// <summary>Releases one exact allocator only after the command list's cleanup succeeds.</summary>
    /// <param name="slot">Stable owned allocator slot.</param>
    private void ReleaseAllocator(int slot)
    {
        _allocators[slot]?.Dispose();
        _allocators[slot] = null;
    }

    /// <summary>Closes the event only after every native object and GPU wait registration has retired.</summary>
    private void ReleaseWaitEvent()
    {
        _waitEvent?.Dispose();
        _waitEvent = null;
    }

    /// <summary>Rejects absent or stopped native initialization without rejecting recovery after a poisoned submission.</summary>
    private void VerifyInitialized()
    {
        VerifyMutation();
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The native recorder is not initialized.");
        }
    }

    /// <summary>Rejects a failed recorder before its protected allocator can be reset again.</summary>
    private void VerifyRecordingAdmission()
    {
        VerifyInitialized();
        if (IsSubmissionPoisoned)
        {
            throw new InvalidOperationException(
                "A failed native recording or submission requires recorder replacement.");
        }
    }

    /// <summary>Requires an initialized current recording before transferring ownership or submitting commands.</summary>
    private void VerifyOpenRecording()
    {
        VerifyRecordingAdmission();
        if (!_frameOpen)
        {
            throw new InvalidOperationException("No native frame is being recorded.");
        }
    }

    /// <summary>Prevents native and ownership transitions from reentering submission or cleanup callbacks.</summary>
    private void VerifyMutation()
    {
        VerifyThread();
        if (_callbackActive)
        {
            throw new InvalidOperationException("Native frame lifetime callbacks cannot reenter the recorder.");
        }
    }

    /// <summary>Rejects native access from any thread other than the owner that constructed the recorder.</summary>
    private void VerifyThread()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Native frame recording belongs to its creating thread.");
        }
    }
}
