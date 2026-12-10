using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Renders normalized scenes to images without a window, using the shared native scene renderer.</summary>
/// <remarks>
///     <para>
///         One owner holds a dedicated render thread and a lazily created hardware device reused across
///         captures. Requests are serialized. Each capture prepares its source, samples the requested pose,
///         optionally reframes at that pose, renders into an owned offscreen target, proves GPU completion,
///         reads the pixels back and releases the source only after native retirement is proven.
///     </para>
///     <para>
///         The flow follows BMT's headless offscreen renderer; see the renderer NOTICE.md. Materials and
///         effects are limited to what the shared renderer admits; unsupported content fails preparation.
///     </para>
///     <para>
///         An appearance with a screen background draws it at the request's
///         <see cref="NativeSceneCaptureRequest.BackgroundFrame" />, or the source's first frame, for the output's own
///         pixel size and camera frame, on this owner's render thread; the source must tolerate a live view calling it
///         at the same time.
///     </para>
/// </remarks>
public sealed class NativeSceneCapture : IAsyncDisposable
{
    [SuppressMessage("Usage", "CA2213", Justification =
        "This managed-only semaphore never exposes AvailableWaitHandle. Retaining it lets concurrent DisposeAsync callers and failed-retirement retries finish safely; disposing it would invalidate those waiters.")]
    private readonly SemaphoreSlim _gate = new(1, 1);

    private readonly Thread _thread;
    private readonly BlockingCollection<Action> _work = new();

    [SuppressMessage("Usage", "CA2213", Justification =
        "DisposeAsync releases the device through InvokeAsync on its owning render thread and clears this field only after successful disposal. Failed native retirement keeps the device reachable for retry.")]
    private Direct3D12Device? _device;

    private bool _deviceUnusable;
    private bool _disposed;
    private NativeSceneCleanupException? _failedPreparation;
    private NativeSceneCaptureResources? _pending;
    private volatile bool _stopping;

    /// <summary>Starts the owner's render thread; no native device is created until the first capture.</summary>
    public NativeSceneCapture()
    {
        _thread = new Thread(Pump) { IsBackground = true, Name = "Native scene capture" };
        _thread.Start();
    }

    /// <summary>Retires the device on its render thread and stops the thread.</summary>
    /// <returns>Completion after native retirement and render-thread shutdown.</returns>
    /// <remarks>
    ///     Failed native cleanup retains the worker and resources for a later disposal attempt.
    ///     Concurrent calls wait for the entire cleanup, including thread shutdown. Explicit later disposal
    ///     retries a known ordered media input through its claimant; arbitrary source callbacks remain one-shot.
    ///     Failed preparation diagnostics remain retained until their source cleanup succeeds.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        _stopping = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            await RetirePendingAsync().ConfigureAwait(false);
            await InvokeAsync(() =>
            {
                _device?.Dispose();
                _device = null;
                return true;
            }).ConfigureAwait(false);
            if (_failedPreparation is { } failedPreparation)
            {
                if (failedPreparation.SourceOwner is not (MediaInputOwner or MediaInputLease))
                {
                    throw failedPreparation;
                }

                try
                {
                    await failedPreparation.FailedInput.ReleaseAsync().ConfigureAwait(false);
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Offscreen preparation source cleanup remains incomplete.",
                        failedPreparation, cleanupFailure);
                }

                _failedPreparation = null;
            }

            _work.CompleteAdding();
            await Task.Run(_thread.Join).ConfigureAwait(false);
            _work.Dispose();
            _disposed = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Prepares, samples, renders and reads back one scene.</summary>
    /// <param name="acquire">Invoked source factory creating a fresh owned input, as for native viewports.</param>
    /// <param name="request">Output size, camera policy, lighting, time and budgets.</param>
    /// <param name="cancellationToken">Cancellation observed during preparation, sampling, staging and readback.</param>
    /// <returns>A straight-alpha RGBA8 image owned by the caller.</returns>
    /// <exception cref="ObjectDisposedException">The owner has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No hardware device is available, native retirement is uncertain,
    ///     or the source cannot be rendered by the shared profile.
    /// </exception>
    /// <exception cref="OperationCanceledException">The capture was canceled; its resources have been retired.</exception>
    public async Task<DecodedImage> CaptureAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeSceneCaptureRequest request, CancellationToken cancellationToken = default)
    {
        var result = await CaptureCoreAsync(acquire, request, null, cancellationToken).ConfigureAwait(false);
        return result.Image;
    }

    /// <summary>Captures pixels and immutable display-filtering facts from the same serialized attempt.</summary>
    /// <param name="acquire">Creates a fresh owned input.</param>
    /// <param name="request">Output, camera, policy and budgets.</param>
    /// <param name="cancellationToken">Cancellation during preparation, sampling, staging and readback.</param>
    /// <returns>The owned image and its exact admission report after successful retirement.</returns>
    /// <remarks>Queued captures cannot replace this report; a failed or canceled attempt returns neither value.</remarks>
    public Task<NativeSceneCaptureResult> CaptureWithReportAsync(
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken = default)
    {
        return CaptureCoreAsync(acquire, request, null, cancellationToken);
    }

    /// <summary>Captures the color frame as <see cref="CaptureWithReportAsync" /> does, then inspects the same frame.</summary>
    /// <param name="acquire">Creates a fresh owned input.</param>
    /// <param name="request">The unchanged color request; its target and readback limits also bound the inspection.</param>
    /// <param name="cancellationToken">Cancellation during preparation, sampling, staging, recording and readback.</param>
    /// <returns>The color result and the inspection image of the same frame, after successful retirement.</returns>
    /// <exception cref="ObjectDisposedException">The owner has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The inspection target and depth exceed what the color target leaves of
    ///     <see cref="NativeSceneCaptureRequest.MaximumTargetBytes" />, or the inspection readback and arrays exceed what
    ///     the color readback leaves of <see cref="NativeSceneCaptureRequest.MaximumReadbackBytes" />, or the inspection
    ///     copy of 16 bytes a pixel exceeds 2 GiB (beyond about 11,585 by 11,585 pixels).
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     No hardware device is available, native retirement is uncertain,
    ///     or the source cannot be rendered by the shared profile.
    /// </exception>
    /// <exception cref="OperationCanceledException">The capture was canceled; its resources have been retired.</exception>
    /// <remarks>
    ///     <para>
    ///         The color frame is rendered and read back by the same commands as <see cref="CaptureWithReportAsync" />,
    ///         before the inspection pass records. The pass then draws the frame again with the inspection shaders, at one
    ///         sample a pixel, into a full-size integer target with its own depth and readback: one clear, then the color
    ///         pass's draws in its order and framing over one shared depth buffer, without sky, hidden nodes, the screen
    ///         background or the selection outline. <see cref="NativeSceneInspectionImage" /> states what each pixel means.
    ///     </para>
    ///     <para>
    ///         The inspection storage is admitted before the color frame records and before any of it is allocated. It
    ///         takes 16 bytes a pixel in the integer target, 4 in depth, 16 in the readback and 12 in the returned
    ///         arrays, plus alignment, charged to the request's target and readback limits beside the color target and
    ///         readback.
    ///     </para>
    /// </remarks>
    public async Task<NativeSceneInspectionCaptureResult> CaptureWithInspectionAsync(
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken = default)
    {
        var inspection = new StrongBox<NativeSceneInspectionImage?>();
        var color = await CaptureCoreAsync(acquire, request, inspection, cancellationToken).ConfigureAwait(false);
        return new NativeSceneInspectionCaptureResult(color, inspection.Value!);
    }

    /// <summary>Owns one complete capture attempt and its report under the existing serialization gate.</summary>
    /// <param name="acquire">Creates the owned source input.</param>
    /// <param name="request">The exact capture request.</param>
    /// <param name="inspection">Receives the same frame's inspection image, or null for a color capture.</param>
    /// <param name="cancellationToken">The attempt lifetime.</param>
    /// <returns>Pixels and matching report only after successful native and source retirement.</returns>
    [SuppressMessage("Reliability", "CA2000", Justification =
        "The prepared scene transfers to _pending before native work. RetirePendingAsync releases it only after native retirement; failed source or preparation cleanup remains retained by _pending or _failedPreparation.")]
    private async Task<NativeSceneCaptureResult> CaptureCoreAsync(
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeSceneCaptureRequest request,
        StrongBox<NativeSceneInspectionImage?>? inspection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(request);
        NativeSceneColorPolicy.ValidateCapture(request);
        ObjectDisposedException.ThrowIf(_stopping, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_stopping, this);
            if (_pending is not null || _failedPreparation is not null || _deviceUnusable)
            {
                throw new InvalidOperationException(
                    "Capture cleanup is incomplete; dispose this owner before creating another.");
            }

            PreparedScene prepared;
            try
            {
                prepared = await PreparedScene.CreateAsync(acquire, request.Preparation, false,
                    request.LayerVisibility, cancellationToken).ConfigureAwait(false);
            }
            catch (NativeSceneCleanupException exception)
            {
                _failedPreparation = exception;
                throw;
            }

            var resources = new NativeSceneCaptureResources(prepared, true);
            _pending = resources;
            Exception? failure = null;
            DecodedImage? image = null;
            NativeSceneDisplayFilteringReport? filtering = null;
            try
            {
                NativeSceneColorPolicy.ValidateMatch(prepared.ColorDomain, request.ColorDomain);
                NativeSceneDepthPolicy.ValidateMatch(prepared.DepthFormat, request.DepthFormat);
                NativeSceneDrawSchedule.ValidateMatch(prepared.DrawSchedule, request.DrawScheduleDigest);
                NativeSceneTextureDeclarations.ValidateMatch(prepared.ApplicationTextures,
                    request.ApplicationTextureDigest);
                NativeSceneDisplayBlends.ValidateMatch(prepared.DisplayBlends, request.DisplayBlendsDigest);
                var bgra = await InvokeAsync(() =>
                        RenderNative(prepared, request, resources, inspection, cancellationToken))
                    .ConfigureAwait(false);
                image = new DecodedImage(request.Width, request.Height, request.IgnoreOutputAlpha
                    ? NativeSceneCapturePixels.ToOpaqueRgbaInPlace(bgra, request.Width, request.Height,
                        cancellationToken)
                    : NativeSceneCapturePixels.ToStraightRgba(bgra, request.Width, request.Height));
                filtering = prepared.Pixels.DisplayFilteringReport;
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            try
            {
                await RetirePendingAsync().ConfigureAwait(false);
            }
            catch (Exception cleanup)
            {
                if (failure is null)
                {
                    throw;
                }

                throw new AggregateException(failure, cleanup);
            }

            if (failure is not null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            return new NativeSceneCaptureResult(image!, filtering!)
                { DisplayBlendsDigest = request.DisplayBlendsDigest };
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Retires the registered capture before releasing its prepared source.</summary>
    /// <returns>Completion after all readers and the source have been released.</returns>
    /// <remarks>No cancellation token can interrupt cleanup. Failure preserves the complete pending owner.</remarks>
    private async Task RetirePendingAsync()
    {
        if (_pending is not { } pending)
        {
            return;
        }

        await InvokeAsync(() =>
        {
            pending.ReleaseNative(ProveRetirement);
            return true;
        }).ConfigureAwait(false);
        await pending.ReleaseSourceAsync().ConfigureAwait(false);
        _pending = null;
    }

    /// <summary>Requires a completed fence or an observed device removal before releasing capture readers.</summary>
    /// <exception cref="InvalidOperationException">GPU completion remains uncertain; all readers stay owned.</exception>
    private void ProveRetirement()
    {
        var state = _device!.EstablishRetirement(out var failure);
        if (state == NativeViewportRetirement.DeviceTerminal)
        {
            _deviceUnusable = true;
        }

        if (state != NativeViewportRetirement.Uncertain)
        {
            return;
        }

        _deviceUnusable = true;
        throw new InvalidOperationException(
            "Offscreen capture could not prove GPU retirement; its resources remain owned.", failure);
    }

    /// <summary>Samples the requested pose and resolves the camera for the output aspect.</summary>
    /// <param name="prepared">The exact prepared source, borrowed by a renderer that has not yet drawn.</param>
    /// <param name="request">The validated capture request.</param>
    /// <param name="cancellationToken">Sampling and measurement cancellation.</param>
    /// <returns>The camera frame used for rendering.</returns>
    private static CameraFrame SampleAndFrame(PreparedScene prepared, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken)
    {
        var restFrame = request.FrameFromRestPose ? FrameCapture(prepared, request, cancellationToken) : null;
        if (request.AnimationLayers is { } layers)
        {
            prepared.Evaluator.EvaluateLayers(prepared.Samples, layers, request.TimeSeconds, cancellationToken);
        }
        else if (request.ClipIndex is { } clip)
        {
            if (clip >= prepared.Document.Animations.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(request),
                    "The capture clip index is outside the scene's animations.");
            }

            var seconds = request.ClipSeconds(prepared.Document.Animations[clip].DurationSeconds);
            prepared.Evaluator.EvaluateClip(prepared.Samples, clip, seconds, request.TimeSeconds, cancellationToken);
        }

        return restFrame ?? FrameCapture(prepared, request, cancellationToken);
    }

    /// <summary>Applies capture-specific bounds and camera policies to the currently published sample.</summary>
    /// <param name="prepared">Source sampled at rest or at the requested animation time.</param>
    /// <param name="request">Optional measurement and framing callbacks.</param>
    /// <param name="cancellationToken">Cancellation for bounds measurement.</param>
    /// <returns>The camera with the requested output aspect.</returns>
    private static CameraFrame FrameCapture(PreparedScene prepared, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken)
    {
        var aspect = request.AspectRatio;
        if (request.FrameCamera is not { } frameCamera)
        {
            return request.Appearance.CreateFrame((uint)request.Width, (uint)request.Height);
        }

        var bounds = request.MeasureBounds is { } measureBounds
            ? measureBounds(prepared.Samples.Pose, cancellationToken)
            : ScenePresentationWorkspace.CreateForPose(prepared.Samples.Pose, prepared.Layers, cancellationToken)
                .MeasurePreviewBounds(prepared.Samples.Pose, cancellationToken);
        var framed = frameCamera(bounds, aspect) ??
                     throw new InvalidOperationException("The capture camera policy returned no frame.");
        return new CameraFrame(framed.Pose, framed.Lens, aspect);
    }

    /// <summary>Registers native owners before initialization, renders one frame and reads it back.</summary>
    /// <param name="prepared">The borrowed prepared source.</param>
    /// <param name="request">The validated capture request.</param>
    /// <param name="resources">Retains every owner until the caller completes native and source cleanup.</param>
    /// <param name="inspection">Receives the same frame's inspection image, recorded after the color readback, or null.</param>
    /// <param name="cancellationToken">Sampling, staging, recording and readback cancellation.</param>
    /// <returns>Tightly packed top-down display-encoded BGRA8; display-domain output must use opaque conversion.</returns>
    [SuppressMessage("Reliability", "CA2000", Justification =
        "The resource-free renderer, target, readback and inspection targets transfer to NativeSceneCaptureResources.Own before native initialization. The caller retains that collection until GPU retirement and ordered native/source cleanup succeed, including failed-release retries.")]
    private byte[] RenderNative(PreparedScene prepared, NativeSceneCaptureRequest request,
        NativeSceneCaptureResources resources, StrongBox<NativeSceneInspectionImage?>? inspection,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var collisionOverlay = request.ShowCollisionOverlay
            ? prepared.CollisionOverlay ?? throw new ArgumentException(
                "The capture requested a collision overlay but its source supplied no collision lines.", nameof(request))
            : null;
        var device = AcquireDevice();
        // Image bindings belong to the prepared rest sample; construct before publishing another pose.
        var renderer = resources.Own(new SceneRenderer(prepared.Samples, prepared.Pixels, request.Limits.Budget,
            request.Appearance.CreateParameters(
                request.Appearance.CreateFrame((uint)request.Width, (uint)request.Height),
                request.BackgroundAlpha), 4, prepared.DrawRouteFactory,
            prepared.ColorDomain, prepared.DrawSchedule, prepared.DepthFormat, prepared.DisplayBlends,
            prepared.Layers, collisionOverlay), 2);
        if (request.Appearance.ScreenBackground is { } background)
        {
            // A capture is a pure function of its request: the background draws its explicit or first frame.
            ScreenBackgroundClock.Validate(background);
            renderer.SetBackgroundFrame(request.BackgroundFrame ?? background.FirstFrame);
        }

        var camera = SampleAndFrame(prepared, request, cancellationToken);
        renderer.SetParameters(request.Appearance.CreateParameters(camera, request.BackgroundAlpha));
        var target = resources.Own(new Direct3D12OffscreenTarget(device), 1);
        var readback = resources.Own(new Direct3D12TargetReadback(device), 0);
        renderer.InitializeOffscreen(device);
        if (collisionOverlay is not null)
        {
            renderer.SetCollisionOverlayVisible(true);
        }
        target.Initialize((uint)request.Width, (uint)request.Height, request.MaximumTargetBytes, prepared.ColorDomain,
            prepared.DisplayBlends is not null);
        readback.Initialize(target.CurrentTarget().Buffer, request.MaximumReadbackBytes);
        // Inspection storage is admitted beside the color target and readback before the color frame records.
        var frame = inspection is null
            ? null
            : resources.Own(new SceneInspectionFrameTargets(device, prepared.DepthFormat), 0);
        frame?.Prepare((uint)request.Width, (uint)request.Height,
            (ulong)request.MaximumTargetBytes - target.AllocationBytes,
            (ulong)request.MaximumReadbackBytes - readback.AllocationBytes);
        renderer.RenderOffscreen(target, readback, cancellationToken);
        var bgra = readback.Read(cancellationToken);
        if (frame is not null)
        {
            // The color bytes are already read, so the inspection pass cannot change them.
            renderer.RenderOffscreenInspection(frame, cancellationToken);
            inspection!.Value = frame.Read(prepared.Samples.Pose.Instances, cancellationToken);
        }

        return bgra;
    }

    /// <summary>Returns the retained device, creating and initializing it on first use.</summary>
    /// <returns>An initialized device owned by this capture owner.</returns>
    /// <exception cref="InvalidOperationException">A previous device failed or could not be retired.</exception>
    private Direct3D12Device AcquireDevice()
    {
        if (_deviceUnusable)
        {
            throw new InvalidOperationException("This capture owner's native device is unusable; create a new owner.");
        }

        if (_device is { IsInitialized: true } existing)
        {
            return existing;
        }

        var device = new Direct3D12Device(new Direct3D12Trace(null));
        _device = device;
        try
        {
            device.Initialize();
        }
        catch
        {
            // The partially initialized device remains owned for final disposal.
            _deviceUnusable = true;
            throw;
        }

        return device;
    }

    /// <summary>Runs work on the render thread and observes its result.</summary>
    /// <typeparam name="T">Result type.</typeparam>
    /// <param name="work">Synchronous native work.</param>
    /// <returns>The work's result or exception.</returns>
    private Task<T> InvokeAsync<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Add(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        return completion.Task;
    }

    /// <summary>Executes queued native work in order on the dedicated thread until disposal.</summary>
    private void Pump()
    {
        foreach (var work in _work.GetConsumingEnumerable())
        {
            work();
        }
    }
}
