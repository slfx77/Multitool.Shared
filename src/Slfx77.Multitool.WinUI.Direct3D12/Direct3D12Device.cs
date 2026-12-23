using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Owns one hardware D3D12 device, two-slot direct recorder and completion fence.</summary>
internal sealed class Direct3D12Device : IDisposable
{
    /// <summary>Gets the fixed bounded number of native recordings allowed in flight.</summary>
    internal const int FrameSlotCount = NativeFrameRecorder.FramesInFlight;

    private readonly RetiredResourceDisposal _resources = new();
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Direct3D12Trace _trace;
    private long _callbackGeneration;
    private bool _externalCallback;
    private ID3D12Fence? _fence;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _notifyingSubmission;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Initialize registers the library in _resources at stage 1, after the recorder's pending releases and before the device at stage 2. Dispose drains _resources only after EstablishRetirement proves GPU retirement, and retains a failed release for retry.")]
    private ShaderPipelineLibrary? _pipelineLibrary;

    private NativeFrameRecorder? _recorder;
    private IDirect3D12RenderTarget? _recordingSurface;
    private bool _releasingResources;
    private bool _retirementProven;
    private bool _stopping;

    /// <summary>Publishes the device owner before its fallible native initialization.</summary>
    /// <param name="trace">Borrowed optional diagnostic sink retained through device cleanup.</param>
    internal Direct3D12Device(Direct3D12Trace trace)
    {
        _trace = trace;
        _resources.Add(ReleaseRecorder, "native frame recorder");
    }

    /// <summary>Gets the initialized native factory retained through all surfaces.</summary>
    internal IDXGIFactory4 Factory { get; private set; } = null!;

    /// <summary>Gets the actual selected hardware device.</summary>
    internal ID3D12Device Device { get; private set; } = null!;

    /// <summary>Gets the shared direct queue used by the window's presentation surfaces.</summary>
    internal ID3D12CommandQueue Queue { get; private set; } = null!;

    /// <summary>Gets whether all native prerequisites were initialized successfully.</summary>
    internal bool IsInitialized => _initialized && !_stopping && _recorder?.IsSubmissionPoisoned != true;

    /// <summary>Gets an identity tied to the actual native device object.</summary>
    internal long Identity => Device?.NativePointer.ToInt64() ?? 0;

    /// <summary>Gets the real adapter label captured at device creation.</summary>
    internal string Adapter { get; private set; } = string.Empty;

    /// <summary>Gets the last fence target accepted by the actual shared direct queue.</summary>
    internal ulong LastSignaledFence => _recorder?.LastSignaledFenceValue ?? 0;

    /// <summary>Gets the last successfully fenced command submission, excluding retirement-only queue signals.</summary>
    internal ulong LastSubmittedFence => _recorder?.LastSubmittedFenceValue ?? 0;

    /// <summary>Gets the last actual fence completion value which proved the submitted work drained.</summary>
    internal ulong LastCompletedFence => _recorder?.LastCompletedFenceValue ?? 0;

    /// <summary>Gets the current native fence value, including the device-terminal sentinel.</summary>
    internal ulong CompletedFenceValue => _fence?.CompletedValue ?? 0;

    /// <summary>Gets the conservative number of transferred resource registrations awaiting release.</summary>
    internal int PendingSubmissionResources => _recorder?.PendingResourceCount ?? 0;

    /// <summary>Gets the allocator/upload slot retired before the current recording began.</summary>
    internal int FrameSlotIndex => _recorder?.FrameIndex ?? 0;

    /// <summary>Gets the duration of the last successful native swap-chain Present call, in milliseconds.</summary>
    /// <remarks>Diagnostic only; written and read on the device thread.</remarks>
    internal double LastPresentMilliseconds { get; private set; }

    /// <summary>Gets the last recording's wait for its reused frame slot, in milliseconds.</summary>
    /// <remarks>Diagnostic only; an offscreen recording replaces the value of the preceding presented frame.</remarks>
    internal double LastFrameFenceWaitMilliseconds => _recorder?.LastFrameFenceWaitMilliseconds ?? 0;

    /// <summary>Gets the device-lifetime library of root signatures and pipelines, or null before the device exists.</summary>
    /// <remarks>
    ///     Owners on this device that pass it to <see cref="ShaderPipelineResources" /> reuse what an earlier owner,
    ///     such as the renderer of an earlier scene adoption, already created. The library is released with the device,
    ///     after GPU retirement is proven and before the device itself.
    /// </remarks>
    internal ShaderPipelineLibrary? PipelineLibrary => _pipelineLibrary;

    /// <summary>Retains all native objects if GPU retirement is uncertain, then releases recorder prerequisites by stage.</summary>
    public void Dispose()
    {
        VerifyNoExternalCallback();
        _stopping = true;
        if (!_retirementProven)
        {
            if (EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
            {
                throw new InvalidOperationException("Native graphics device retirement remains uncertain.", failure);
            }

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
        {
            throw new InvalidOperationException("The native device is unavailable for an application callback.");
        }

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
        {
            throw new InvalidOperationException(
                "The borrowed native context is valid only during its exact application callback.");
        }
    }

    /// <summary>Protects every shared device owner against mutation or retirement from inside an application callback.</summary>
    /// <exception cref="InvalidOperationException">An application callback is active or access is on another thread.</exception>
    internal void VerifyNoExternalCallback()
    {
        VerifyAccess();
        if (_externalCallback || _releasingResources || _notifyingSubmission)
        {
            throw new InvalidOperationException(
                "Native ownership and frame operations cannot reenter application, submission or resource-release callbacks.");
        }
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
        {
            throw new InvalidOperationException(
                "The native device is unavailable or another frame is already being recorded.");
        }
    }

    /// <summary>Creates one supported hardware device and registers each allocation before the next fallible operation.</summary>
    internal void Initialize()
    {
        VerifyAccess();
        if (_initializationAttempted || _stopping)
        {
            throw new InvalidOperationException("Device initialization is one-shot.");
        }

        _initializationAttempted = true;
        Direct3D12Runtime.UseShipped();
        Factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        _resources.Add(Factory, "DXGI factory", 3);
        for (uint index = 0; Factory.EnumAdapters1(index, out var adapter).Success && adapter is not null; index++)
        {
            using (adapter)
            {
                var description = adapter.Description1;
                if ((description.Flags & AdapterFlags.Software) != 0)
                {
                    continue;
                }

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
        {
            throw new InvalidOperationException("Native rendering requires a supported hardware D3D12 adapter.");
        }

        _pipelineLibrary = new ShaderPipelineLibrary(Device);
        _resources.Add(_pipelineLibrary, "shader pipeline library", 1);
        Queue = Device.CreateCommandQueue<ID3D12CommandQueue>(new CommandQueueDescription(CommandListType.Direct));
        _resources.Add(Queue, "direct queue", 1);
        _fence = Device.CreateFence<ID3D12Fence>();
        _resources.Add(_fence, "direct fence", 1);
        _recorder = new NativeFrameRecorder(Device, Queue, _fence);
        _recorder.Initialize();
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
        VerifyResourceUpdateAccess();
        WaitForCompletion(false);
    }

    /// <summary>Admits CPU writes after the exact last recorded use, without draining unrelated later work.</summary>
    /// <param name="lastUseFence">
    ///     Last successful submission using the storage; zero for unused storage, MaxValue for
    ///     uncertain use.
    /// </param>
    /// <remarks>The caller owns the complete use history. Unknown history requires the parameterless full-drain overload.</remarks>
    internal void PrepareResourceUpdates(ulong lastUseFence)
    {
        VerifyResourceUpdateAccess();
        if (lastUseFence == ulong.MaxValue)
        {
            WaitForCompletion(false);
        }
        else
        {
            _recorder!.WaitForFence(lastUseFence);
            ReleaseRetiredResources(false, false);
        }
    }

    /// <summary>Admits new independent allocations or same-queue reuse without authorizing CPU writes to in-flight storage.</summary>
    internal void VerifyResourceUpdateAccess()
    {
        VerifyAccess();
        if (!IsInitialized || _recordingSurface is not null || _releasingResources || _notifyingSubmission)
        {
            throw new InvalidOperationException("Scene resources can change only between native frames.");
        }

        Device.DeviceRemovedReason.CheckError();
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
            !ReferenceEquals(commands, _recorder?.CommandList))
        {
            throw new InvalidOperationException("Scene commands require this device's exact current frame recorder.");
        }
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
        {
            throw new InvalidOperationException("Deferred resource ownership requires the current native recording.");
        }

        _recorder!.RetireAfterCurrentFrame(resource, label, stage);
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
        {
            throw new InvalidOperationException("Submission participants require the current native recording.");
        }

        _recorder!.EnlistCurrentFrame(participant);
    }

    /// <summary>Waits only for the reused allocation slot and begins a recording for the exact render target.</summary>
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
        {
            throw new InvalidOperationException("The native device cannot begin another frame.");
        }

        if (!ReferenceEquals(surface.Device, this))
        {
            throw new ArgumentException("The surface belongs to a different graphics device.", nameof(surface));
        }

        Device.DeviceRemovedReason.CheckError();
        _recorder!.WaitForFrameSlot();
        ReleaseRetiredResources(false, false);
        if (reportCompletion)
        {
            ReportCompletion();
        }

        var (buffer, _) = surface.CurrentTarget();
        _recorder.BeginFrame();
        _recordingSurface = surface;
        var commands = _recorder.CommandList;
        commands.ResourceBarrierTransition(buffer, surface.RestingState, ResourceStates.RenderTarget);
        return commands;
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
        {
            throw new InvalidOperationException("No matching native frame is being recorded.");
        }

        var (buffer, _) = surface.CurrentTarget();
        _recorder!.CommandList.ResourceBarrierTransition(buffer, ResourceStates.RenderTarget, surface.RestingState);
        NativeFrameSubmissionResult result;
        _notifyingSubmission = true;
        try
        {
            result = _recorder.EndFrame();
        }
        finally
        {
            _notifyingSubmission = false;
            if (!_recorder.IsFrameOpen)
            {
                _recordingSurface = null;
            }
        }

        ThrowRecordingFailures(result.SubmissionFailure, result.NotificationFailure, result.CleanupFailure);
    }

    /// <summary>Preserves native and independent callback failures without changing the proven execution outcome.</summary>
    /// <param name="primary">Original native recording/submission failure, if any.</param>
    /// <param name="notification">Independent publication callback failure.</param>
    /// <param name="cleanup">Independent retained cleanup failure.</param>
    private static void ThrowRecordingFailures(Exception? primary, Exception? notification, Exception? cleanup)
    {
        if (primary is null && notification is null && cleanup is null)
        {
            return;
        }

        var failures = new List<Exception>(3);
        if (primary is not null)
        {
            failures.Add(primary);
        }

        if (notification is not null)
        {
            failures.Add(notification);
        }

        if (cleanup is not null)
        {
            failures.Add(cleanup);
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        throw new AggregateException("Native recording or independent lifetime callbacks failed.", failures);
    }

    /// <summary>Closes and submits the exact recorded swap-chain surface, then performs its actual native presentation.</summary>
    /// <param name="surface">The same live surface passed to BeginFrame.</param>
    internal void Present(Direct3D12Surface surface)
    {
        EndFrame(surface);
        var started = Stopwatch.GetTimestamp();
        surface.Present();
        LastPresentMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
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
                {
                    _trace.Write("device-terminal-retirement", new JsonObject
                    {
                        ["device"] = Identity, ["reason"] = Device.DeviceRemovedReason.Code,
                        ["fence"] = CompletedFenceValue, ["terminal"] = true
                    });
                }

                return NativeViewportRetirement.DeviceTerminal;
            }

            WaitForCompletion(reportCompletion, false);
            var notificationFailure = DiscardRecording();
            ReleaseRetiredResources(true, false);
            failure = notificationFailure;
            if (reportCompletion)
            {
                _trace.Write("retirement-proven", new JsonObject
                {
                    ["device"] = Identity, ["target"] = LastSignaledFence,
                    ["completed"] = LastCompletedFence, ["submitted"] = _recorder?.HasSubmittedWork ?? false
                });
            }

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
        if (_recorder is not { IsInitialized: true })
        {
            return;
        }

        // Present may queue work after the frame's signal. A frame-only completion value
        // cannot prove full retirement for resize, readback or shutdown.
        var started = Stopwatch.GetTimestamp();
        if (reportCompletion)
        {
            _trace.WriteVerbose("fence-wait-begin", new JsonObject
                { ["device"] = Identity, ["target"] = LastSignaledFence, ["completed"] = CompletedFenceValue });
        }

        _recorder.WaitForGpuIdle();
        if (reportCompletion)
        {
            _trace.WriteVerbose("fence-wait-end", new JsonObject
            {
                ["device"] = Identity, ["target"] = LastSignaledFence,
                ["elapsedMs"] = Stopwatch.GetElapsedTime(started).TotalMilliseconds
            });
        }

        if (releaseResources)
        {
            ReleaseRetiredResources(false, false);
        }

        if (reportCompletion)
        {
            ReportCompletion();
        }
    }

    /// <summary>Reports observed completion without signaling or inferring a completed present.</summary>
    private void ReportCompletion()
    {
        var target = LastCompletedFence;
        if (_trace.Verbose || target <= 3 || target % 30 == 0)
        {
            _trace.Write("fence-completed", new JsonObject
            {
                ["device"] = Identity, ["target"] = target, ["completed"] = LastCompletedFence,
                ["signaled"] = LastSignaledFence
            });
        }
    }

    /// <summary>Closes an unsubmitted frame after retirement so a sibling host can reuse the recorder.</summary>
    /// <remarks>
    ///     No recorded resource transitions execute. Close failures retain the incomplete recorder
    ///     and its referenced target; callers receive uncertain retirement and cannot reuse it.
    /// </remarks>
    /// <returns>Any independent participant callback failures; these do not undo the definite abandonment proof.</returns>
    private AggregateException? DiscardRecording()
    {
        if (_recorder is not { IsFrameOpen: true })
        {
            _recordingSurface = null;
            return null;
        }

        NativeFrameAbortResult result;
        _notifyingSubmission = true;
        try
        {
            result = _recorder.AbortFrame();
        }
        finally
        {
            _notifyingSubmission = false;
            if (!_recorder.IsFrameOpen)
            {
                _recordingSurface = null;
            }
        }

        if (result.RecordingFailure is not null)
        {
            ExceptionDispatchInfo.Capture(result.RecordingFailure).Throw();
        }

        if (result.NotificationFailure is null && result.CleanupFailure is null)
        {
            return null;
        }

        var failures = new List<Exception>(2);
        if (result.NotificationFailure is not null)
        {
            failures.Add(result.NotificationFailure);
        }

        if (result.CleanupFailure is not null)
        {
            failures.Add(result.CleanupFailure);
        }

        return new AggregateException("Abandoned recording lifetime callbacks failed.", failures);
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
            if (all)
            {
                _recorder?.ReleaseAllAfterRetirement();
            }
            else
            {
                _recorder?.ReleaseCompletedResources();
            }
        }
        catch (Exception failure) when (!propagateFailure)
        {
            _trace.Write("submission-release-pending", new JsonObject
            {
                ["pending"] = PendingSubmissionResources,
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
        {
            throw new InvalidOperationException("Native graphics must remain on its owning UI thread.");
        }
    }

    /// <summary>Releases the caller-retired native recorder before its borrowed queue, fence and device.</summary>
    private void ReleaseRecorder()
    {
        _releasingResources = true;
        try
        {
            _recorder?.DisposeAfterRetirement();
        }
        finally
        {
            _releasingResources = false;
        }
    }
}
