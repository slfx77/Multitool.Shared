using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Owns one hardware D3D12 device, serialized direct recorder and completion fence.</summary>
internal sealed class Direct3D12Device : IDisposable
{
    private readonly AutoResetEvent _fenceEvent = new(false);
    private readonly RetiredResourceDisposal _resources = new();
    private readonly SubmissionResourceRetirement _submissionResources = new(65_536);
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Direct3D12Trace _trace;
    private ID3D12CommandAllocator? _allocator;
    private long _callbackGeneration;
    private ID3D12GraphicsCommandList? _commands;
    private bool _externalCallback;
    private ID3D12Fence? _fence;
    private bool _initializationAttempted;
    private bool _initialized;
    private ulong _nextFence = 1;
    private bool _notifyingSubmission;
    private IDirect3D12RenderTarget? _recordingSurface;
    private bool _releasingResources;
    private bool _retirementProven;
    private bool _stopping;
    private bool _submitted;

    /// <summary>Publishes the device owner before its fallible native initialization.</summary>
    /// <param name="trace">Borrowed optional diagnostic sink retained through device cleanup.</param>
    internal Direct3D12Device(Direct3D12Trace trace)
    {
        _trace = trace;
        _resources.Add(() => ReleaseRetiredResources(true, true), "submission-owned resources");
        _resources.Add(_fenceEvent, "completion event", 1);
    }

    /// <summary>Gets the initialized native factory retained through all surfaces.</summary>
    internal IDXGIFactory4 Factory { get; private set; } = null!;

    /// <summary>Gets the actual selected hardware device.</summary>
    internal ID3D12Device Device { get; private set; } = null!;

    /// <summary>Gets the shared direct queue used by the window's presentation surfaces.</summary>
    internal ID3D12CommandQueue Queue { get; private set; } = null!;

    /// <summary>Gets whether all native prerequisites were initialized successfully.</summary>
    internal bool IsInitialized => _initialized && !_stopping;

    /// <summary>Gets an identity tied to the actual native device object.</summary>
    internal long Identity => Device?.NativePointer.ToInt64() ?? 0;

    /// <summary>Gets the real adapter label captured at device creation.</summary>
    internal string Adapter { get; private set; } = string.Empty;

    /// <summary>Gets the last fence target accepted by the actual shared direct queue.</summary>
    internal ulong LastSignaledFence { get; private set; }

    /// <summary>Gets the last actual fence completion value which proved the submitted work drained.</summary>
    internal ulong LastCompletedFence { get; private set; }

    /// <summary>Gets the current native fence value, including the device-terminal sentinel.</summary>
    internal ulong CompletedFenceValue => _fence?.CompletedValue ?? 0;

    /// <summary>Gets the conservative number of transferred resource registrations awaiting release.</summary>
    internal int PendingSubmissionResources => _submissionResources.PendingResourceCount;

    /// <summary>Retains all native objects if GPU retirement is uncertain, then releases recorder prerequisites by stage.</summary>
    public void Dispose()
    {
        VerifyNoExternalCallback();
        _stopping = true;
        if (!_retirementProven)
        {
            if (EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Native graphics device retirement remains uncertain.", failure);
            _retirementProven = true;
        }

        _resources.Dispose();
    }

    /// <summary>
    ///     Begins one synchronous application callback after the enclosing adapter has prepared its resources or
    ///     recorder.
    /// </summary>
    /// <returns>A unique identity checked by every borrowed-context accessor.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The device is unavailable, another callback is active or access is on
    ///     another thread.
    /// </exception>
    internal long BeginExternalCallback()
    {
        VerifyNoExternalCallback();
        if (!IsInitialized)
            throw new InvalidOperationException("The native device is unavailable for an application callback.");
        _callbackGeneration = checked(_callbackGeneration + 1);
        _externalCallback = true;
        return _callbackGeneration;
    }

    /// <summary>Expires the exact callback before submission, abort or retirement can run.</summary>
    /// <param name="generation">Identity returned by the matching callback admission.</param>
    /// <exception cref="InvalidOperationException">The callback is stale, absent or accessed on another thread.</exception>
    internal void EndExternalCallback(long generation)
    {
        VerifyExternalCallback(generation);
        _externalCallback = false;
    }

    /// <summary>Rejects stale or cross-thread access to a borrowed callback context.</summary>
    /// <param name="generation">Immutable invocation identity held by the borrowed context.</param>
    /// <exception cref="InvalidOperationException">The device, active callback or creating thread no longer matches.</exception>
    internal void VerifyExternalCallback(long generation)
    {
        VerifyAccess();
        if (!IsInitialized || !_externalCallback || generation != _callbackGeneration)
            throw new InvalidOperationException(
                "The borrowed native context is valid only during its exact application callback.");
    }

    /// <summary>Protects every shared device owner against mutation or retirement from inside an application callback.</summary>
    /// <exception cref="InvalidOperationException">An application callback is active or access is on another thread.</exception>
    internal void VerifyNoExternalCallback()
    {
        VerifyAccess();
        if (_externalCallback || _releasingResources || _notifyingSubmission)
            throw new InvalidOperationException(
                "Native ownership and frame operations cannot reenter application, submission or resource-release callbacks.");
    }

    /// <summary>Rejects new adapter work before it could fault or discard another owner's current recording.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The device is unavailable, already recording, in a callback or on another
    ///     thread.
    /// </exception>
    internal void VerifyFrameAvailable()
    {
        VerifyNoExternalCallback();
        if (!IsInitialized || _recordingSurface is not null)
            throw new InvalidOperationException(
                "The native device is unavailable or another frame is already being recorded.");
    }

    /// <summary>Creates one supported hardware device and registers each allocation before the next fallible operation.</summary>
    internal void Initialize()
    {
        VerifyAccess();
        if (_initializationAttempted || _stopping)
            throw new InvalidOperationException("Device initialization is one-shot.");
        _initializationAttempted = true;
        Factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        _resources.Add(Factory, "DXGI factory", 3);
        for (uint index = 0; Factory.EnumAdapters1(index, out var adapter).Success && adapter is not null; index++)
        {
            using (adapter)
            {
                var description = adapter.Description1;
                if ((description.Flags & AdapterFlags.Software) != 0) continue;
                var result = D3D12.D3D12CreateDevice(adapter, FeatureLevel.Level_11_0, out ID3D12Device? device);
                if (result.Failure || device is null)
                {
                    device?.Dispose();
                    continue;
                }

                Device = device;
                _resources.Add(Device, "D3D12 device", 2);
                Adapter = description.Description;
                break;
            }
        }

        if (Device is null)
            throw new InvalidOperationException("Native rendering requires a supported hardware D3D12 adapter.");
        Queue = Device.CreateCommandQueue<ID3D12CommandQueue>(new CommandQueueDescription(CommandListType.Direct));
        _resources.Add(Queue, "direct queue", 1);
        _fence = Device.CreateFence<ID3D12Fence>();
        _resources.Add(_fence, "direct fence", 1);
        _allocator = Device.CreateCommandAllocator<ID3D12CommandAllocator>(CommandListType.Direct);
        _resources.Add(_allocator, "command allocator");
        _commands = Device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _allocator);
        _resources.Add(_commands, "command list");
        _commands.Close();
        _initialized = true;
        _trace.Write("device-created",
            new JsonObject { ["device"] = Identity, ["adapter"] = Adapter, ["software"] = false });
    }

    /// <summary>Proves that previously submitted reads have finished before changing mapped scene resources.</summary>
    /// <remarks>
    ///     Updates are admitted only between recordings on the device's owning thread.
    ///     A failed wait leaves all buffers owned and rejects the write; it does not authorize reuse.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The device is uninitialized, retiring, or recording a frame.</exception>
    internal void PrepareResourceUpdates()
    {
        VerifyAccess();
        if (!IsInitialized || _recordingSurface is not null || _releasingResources || _notifyingSubmission)
            throw new InvalidOperationException("Scene resources can change only between native frames.");
        Device.DeviceRemovedReason.CheckError();
        WaitForCompletion(false);
    }

    /// <summary>Admits only this device's exact current shared recorder without callbacks or a new submission.</summary>
    /// <param name="commands">Borrowed recorder returned by the current successful BeginFrame call.</param>
    /// <exception cref="ArgumentNullException">The recorder is null.</exception>
    /// <exception cref="InvalidOperationException">The device is unavailable, no frame is active, or the recorder is foreign.</exception>
    internal void VerifyRecording(ID3D12GraphicsCommandList commands)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(commands);
        if (!IsInitialized || _recordingSurface is null || _releasingResources || _notifyingSubmission ||
            !ReferenceEquals(commands, _commands))
            throw new InvalidOperationException("Scene commands require this device's exact current frame recorder.");
    }

    /// <summary>Transfers resources whose last GPU use belongs exclusively to the currently open recording.</summary>
    /// <param name="resource">Owned resource or retryable release group; ownership transfers only on success.</param>
    /// <param name="label">Stable diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage within this recording's release group.</param>
    /// <exception cref="InvalidOperationException">
    ///     No live frame exists, release is reentrant, or the pending registration cap
    ///     is reached.
    /// </exception>
    /// <exception cref="ArgumentNullException">The resource or label is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The stage is negative.</exception>
    /// <remarks>
    ///     No release runs here. Definitely abandoned commands or proven GPU completion permit later
    ///     release. Successful presentation alone does not. Rejecting transfer leaves ownership with the caller.
    /// </remarks>
    internal void RetireAfterCurrentFrame(IDisposable resource, string label, int stage = 0)
    {
        VerifyAccess();
        if (!IsInitialized || _recordingSurface is null || _releasingResources || _notifyingSubmission)
            throw new InvalidOperationException("Deferred resource ownership requires the current native recording.");
        _submissionResources.Retain(resource, label, stage);
    }

    /// <summary>Enlists one provisional publication owner in the exact current recording.</summary>
    /// <param name="participant">Borrowed participant, deduplicated by reference identity for this recording.</param>
    /// <exception cref="ArgumentNullException">The participant is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     There is no live recording, access is reentrant or the participant cap is
    ///     reached.
    /// </exception>
    /// <remarks>
    ///     The callback reports submission facts only. Resource ownership still requires explicit retention
    ///     until completion, and participants must not alter the device or reuse callback-scoped native handles.
    /// </remarks>
    internal void EnlistCurrentFrame(ISubmissionParticipant participant)
    {
        VerifyAccess();
        if (!IsInitialized || _recordingSurface is null || _releasingResources || _notifyingSubmission)
            throw new InvalidOperationException("Submission participants require the current native recording.");
        _submissionResources.Enlist(participant);
    }

    /// <summary>Drains the previous submission and begins one direct command list for the exact render target.</summary>
    /// <param name="surface">Borrowed live target created by this device and retained through queue retirement.</param>
    /// <param name="reportCompletion">Whether a preceding completion may invoke the diagnostic sink.</param>
    /// <returns>
    ///     Borrowed recorder valid only until EndFrame, Present or final retirement; callers must not submit it
    ///     independently.
    /// </returns>
    internal ID3D12GraphicsCommandList BeginFrame(IDirect3D12RenderTarget surface, bool reportCompletion = true)
    {
        VerifyNoExternalCallback();
        ArgumentNullException.ThrowIfNull(surface);
        if (!IsInitialized || _recordingSurface is not null)
            throw new InvalidOperationException("The native device cannot begin another frame.");
        if (!ReferenceEquals(surface.Device, this))
            throw new ArgumentException("The surface belongs to a different graphics device.", nameof(surface));
        Device.DeviceRemovedReason.CheckError();
        WaitForCompletion(reportCompletion);
        var (buffer, _) = surface.CurrentTarget();
        _allocator!.Reset();
        _commands!.Reset(_allocator);
        _submissionResources.BeginRecording();
        _recordingSurface = surface;
        _commands.ResourceBarrierTransition(buffer, surface.RestingState, ResourceStates.RenderTarget);
        return _commands;
    }

    /// <summary>Restores the exact target's resting state, closes and submits its one recording without presenting a window.</summary>
    /// <param name="surface">The same live target passed to BeginFrame, still owning its unchanged current buffer.</param>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="InvalidOperationException">The owner thread, device or current recording does not match.</exception>
    /// <remarks>
    ///     Submission is tracked before the native queue call so a failed call cannot authorize premature
    ///     resource disposal. Repeated submission is rejected; the existing fence remains the retirement authority.
    /// </remarks>
    internal void EndFrame(IDirect3D12RenderTarget surface)
    {
        VerifyNoExternalCallback();
        ArgumentNullException.ThrowIfNull(surface);
        if (!IsInitialized || !ReferenceEquals(_recordingSurface, surface))
            throw new InvalidOperationException("No matching native frame is being recorded.");
        var (buffer, _) = surface.CurrentTarget();
        _commands!.ResourceBarrierTransition(buffer, ResourceStates.RenderTarget, surface.RestingState);
        _commands.Close();
        _submissionResources.MarkSubmissionPossible();
        _recordingSurface = null;
        _submitted = true;
        try
        {
            Queue.ExecuteCommandList(_commands);
        }
        catch (Exception executeFailure)
        {
            try
            {
                ReportSubmission(SubmissionOutcome.SubmissionUncertain);
            }
            catch (Exception notificationFailure)
            {
                throw new AggregateException("Native execution and submission notification failed.", executeFailure,
                    notificationFailure);
            }

            throw;
        }

        // Keep notifications outside the execute catch: callback failure cannot erase a known submission.
        ReportSubmission(SubmissionOutcome.Submitted);
    }

    /// <summary>Dispatches a known execute outcome while preventing native ownership reentry.</summary>
    /// <param name="outcome">Submitted after a normal Execute return, or uncertain after an ambiguous native failure.</param>
    /// <exception cref="AggregateException">Independent publication callbacks failed after all participants were notified.</exception>
    private void ReportSubmission(SubmissionOutcome outcome)
    {
        _notifyingSubmission = true;
        try
        {
            _submissionResources.ReportSubmission(outcome);
        }
        finally
        {
            _notifyingSubmission = false;
        }
    }

    /// <summary>Closes and submits the exact recorded swap-chain surface, then performs its actual native presentation.</summary>
    /// <param name="surface">The same live surface passed to BeginFrame.</param>
    internal void Present(Direct3D12Surface surface)
    {
        EndFrame(surface);
        surface.Present();
    }

    /// <summary>Returns retirement proof only from a completed native fence or an observed device removal.</summary>
    /// <param name="failure">
    ///     Actual native wait error, or independent abandonment-notification errors even when retirement is
    ///     Drained.
    /// </param>
    /// <param name="reportCompletion">Whether completion and retirement may invoke diagnostic callbacks.</param>
    /// <returns>Drained, actually terminal, or explicitly uncertain ownership.</returns>
    internal NativeViewportRetirement EstablishRetirement(out Exception? failure, bool reportCompletion = true)
    {
        VerifyNoExternalCallback();
        try
        {
            if (Device is not null && Device.DeviceRemovedReason.Failure)
            {
                ReleaseRetiredResources(true, false);
                failure = null;
                if (reportCompletion)
                    _trace.Write("device-terminal-retirement", new JsonObject
                    {
                        ["device"] = Identity, ["reason"] = Device.DeviceRemovedReason.Code,
                        ["fence"] = CompletedFenceValue, ["terminal"] = true
                    });
                return NativeViewportRetirement.DeviceTerminal;
            }

            WaitForCompletion(reportCompletion, false);
            var notificationFailure = DiscardRecording();
            ReleaseRetiredResources(true, false);
            failure = notificationFailure;
            if (reportCompletion)
                _trace.Write("retirement-proven", new JsonObject
                {
                    ["device"] = Identity, ["target"] = LastSignaledFence,
                    ["completed"] = LastCompletedFence, ["submitted"] = _submitted
                });
            return NativeViewportRetirement.Drained;
        }
        catch (Exception exception)
        {
            failure = exception;
            try
            {
                if (Device is not null && Device.DeviceRemovedReason.Failure)
                {
                    ReleaseRetiredResources(true, false);
                    return NativeViewportRetirement.DeviceTerminal;
                }
            }
            catch (Exception readFailure)
            {
                failure = new AggregateException(exception, readFailure);
            }

            return NativeViewportRetirement.Uncertain;
        }
    }

    /// <summary>Performs a bounded, non-pumping native fence wait with explicit completion-value verification.</summary>
    /// <param name="reportCompletion">
    ///     Whether to notify the borrowed trace sink after the wait.
    ///     Resource-update admission disables callbacks so retirement cannot be invalidated by reentry.
    /// </param>
    /// <param name="releaseResources">
    ///     Whether to release eligible groups here; full retirement performs one release pass after
    ///     discarding any open recording.
    /// </param>
    private void WaitForCompletion(bool reportCompletion = true, bool releaseResources = true)
    {
        if (!_submitted)
        {
            if (releaseResources) ReleaseRetiredResources(false, false);
            return;
        }

        var target = _nextFence;
        _nextFence = checked(_nextFence + 1);
        Queue.Signal(_fence!, target).CheckError();
        LastSignaledFence = target;
        _submissionResources.AssociateUnfenced(target);
        if (_fence!.CompletedValue < target)
        {
            // The blocking wait below is the untraced interval in which a layout-driven resize can die.
            if (reportCompletion)
                _trace.WriteVerbose("fence-wait-begin", new JsonObject
                    { ["device"] = Identity, ["target"] = target, ["completed"] = _fence.CompletedValue });
            var waitStarted = Stopwatch.GetTimestamp();
            var handle = _fenceEvent.SafeWaitHandle;
            var retained = false;
            try
            {
                handle.DangerousAddRef(ref retained);
                var raw = handle.DangerousGetHandle();
                _fence.SetEventOnCompletion(target, raw).CheckError();
                var result = WaitForSingleObject(raw, 5000);
                if (result != 0)
                    throw new InvalidOperationException($"Native graphics fence wait failed: 0x{result:X8}.");
            }
            finally
            {
                if (retained) handle.DangerousRelease();
                if (reportCompletion)
                    _trace.WriteVerbose("fence-wait-end", new JsonObject
                    {
                        ["device"] = Identity, ["target"] = target,
                        ["elapsedMs"] = Stopwatch.GetElapsedTime(waitStarted).TotalMilliseconds
                    });
            }
        }

        var completed = _fence.CompletedValue;
        if (completed == ulong.MaxValue || completed < target)
            throw new InvalidOperationException("Native graphics fence completion is not proven.");
        LastCompletedFence = completed;
        _submitted = false;
        if (releaseResources) ReleaseRetiredResources(false, false);
        // Verbose recording reports every completion; the sampled default keeps ordinary traces small.
        if (reportCompletion && (_trace.Verbose || target <= 3 || target % 30 == 0))
            _trace.Write("fence-completed", new JsonObject
                { ["device"] = Identity, ["target"] = target, ["completed"] = completed });
    }

    /// <summary>Closes an unsubmitted frame after retirement so a sibling host can reuse the recorder.</summary>
    /// <remarks>
    ///     No recorded resource transitions execute. Close failures retain the incomplete recorder
    ///     and its referenced target; callers receive uncertain retirement and cannot reuse it.
    /// </remarks>
    /// <returns>Any independent participant callback failures; these do not undo the definite abandonment proof.</returns>
    private AggregateException? DiscardRecording()
    {
        if (_recordingSurface is null) return null;
        _commands!.Close();
        _recordingSurface = null;
        _notifyingSubmission = true;
        try
        {
            _submissionResources.AbandonRecording();
        }
        catch (AggregateException failure)
        {
            _trace.Write("submission-notification-failed", new JsonObject
            {
                ["outcome"] = nameof(SubmissionOutcome.DefinitelyAbandoned), ["failure"] = failure.ToString()
            });
            return failure;
        }
        finally
        {
            _notifyingSubmission = false;
        }

        return null;
    }

    /// <summary>Releases eligible groups while excluding native reentry and retaining every failed cleanup for retry.</summary>
    /// <param name="all">Whether the caller has already proved full retirement or observed device removal.</param>
    /// <param name="propagateFailure">Whether final owner disposal must report unfinished release instead of containing it.</param>
    /// <remarks>
    ///     Cleanup failure never rewrites a GPU completion proof. Final disposal still retains native
    ///     prerequisites until all release actions succeed. No ordinary frame count is used as retirement evidence.
    /// </remarks>
    /// <exception cref="AggregateException">Final disposal still has failed resource release actions.</exception>
    private void ReleaseRetiredResources(bool all, bool propagateFailure)
    {
        _releasingResources = true;
        try
        {
            if (all) _submissionResources.ReleaseAllAfterRetirement();
            else _submissionResources.ReleaseCompleted(LastCompletedFence);
        }
        catch (Exception failure) when (!propagateFailure)
        {
            _trace.Write("submission-release-pending", new JsonObject
            {
                ["pending"] = _submissionResources.PendingResourceCount,
                ["failure"] = failure.ToString()
            });
        }
        finally
        {
            _releasingResources = false;
        }
    }

    /// <summary>Rejects access outside the single UI thread shared by the hosts using this device.</summary>
    internal void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
            throw new InvalidOperationException("Native graphics must remain on its owning UI thread.");
    }

    /// <summary>Calls the non-pumping Win32 wait used by the donor's native render loop.</summary>
    /// <param name="handle">Event handle retained by DangerousAddRef for the complete call.</param>
    /// <param name="milliseconds">Bounded wait duration.</param>
    /// <returns>The actual Win32 wait result.</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
}
