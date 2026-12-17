using Slfx77.Multitool.WinUI.Rendering;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Admits caller-owned native rendering through the existing viewport device, recorder and retirement owner.</summary>
/// <remarks>
///     This adapter borrows its graphics lease; it does not own or dispose the device or targets.
///     Keep the lease and all referenced application resources alive through proven GPU retirement.
///     Preparation and recording are synchronous and restricted to the device's creating thread. A failure
///     after native work is admitted permanently faults this adapter; create a replacement only after the
///     surrounding owner has handled the failure and established safe resource retirement. Invalid inputs,
///     reentry and cancellation observed before admission leave the adapter usable.
/// </remarks>
public sealed class Direct3D12RenderContext
{
    private readonly Direct3D12Device _device;
    private readonly Direct3D12GraphicsLease? _lease;
    private bool _faulted;

    /// <summary>Retains the borrowed lifetime boundary without acquiring another native owner.</summary>
    /// <param name="device">Native device managed by the existing viewport graphics owner.</param>
    /// <param name="lease">Borrowed live lease, or null for an internal device-owned offscreen renderer.</param>
    private Direct3D12RenderContext(Direct3D12Device device, Direct3D12GraphicsLease? lease)
    {
        _device = device;
        _lease = lease;
    }

    /// <summary>Gets whether an admitted native operation or callback permanently faulted this adapter.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the device's creating thread.</exception>
    /// <remarks>
    ///     This status remains readable after lease retirement for owner diagnostics. Invalid
    ///     inputs, reentry and cancellation detected before admission do not fault the adapter.
    /// </remarks>
    public bool IsFaulted
    {
        get
        {
            _device.VerifyAccess();
            return _faulted;
        }
    }

    /// <summary>Gets the duration of the native present call of the last frame this adapter's device presented.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the device's creating thread.</exception>
    /// <remarks>
    ///     Diagnostic only, in milliseconds: read it right after Render returns. A renderer reports it to its viewport
    ///     through <see cref="INativeViewportFrameDiagnostics" />; a vsynced present blocks by design.
    /// </remarks>
    public double LastPresentMilliseconds
    {
        get
        {
            _device.VerifyAccess();
            return _device.LastPresentMilliseconds;
        }
    }

    /// <summary>Gets the last recording's wait for its reused frame slot (the GPU fence) on this adapter's device.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the device's creating thread.</exception>
    /// <remarks>
    ///     Diagnostic only, in milliseconds: read it right after Render returns, since a later recording on the same
    ///     device replaces it. A renderer reports it through <see cref="INativeViewportFrameDiagnostics" />.
    /// </remarks>
    public double LastFenceWaitMilliseconds
    {
        get
        {
            _device.VerifyAccess();
            return _device.LastFrameFenceWaitMilliseconds;
        }
    }

    /// <summary>Creates a rendering adapter over an active lease supplied by the shared Direct3D12 graphics owner.</summary>
    /// <param name="graphics">Borrowed lease retained by the caller through rendering and GPU retirement.</param>
    /// <returns>An adapter borrowing the exact native lease and device.</returns>
    /// <exception cref="ArgumentNullException">The lease is null.</exception>
    /// <exception cref="ArgumentException">The lease was not created by the shared Direct3D12 graphics owner.</exception>
    /// <exception cref="ObjectDisposedException">The lease has begun retirement.</exception>
    /// <exception cref="InvalidOperationException">The device is unavailable or accessed on another thread.</exception>
    public static Direct3D12RenderContext FromLease(INativeViewportGraphicsLease graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        if (graphics is not Direct3D12GraphicsLease lease)
        {
            throw new ArgumentException("Rendering requires a lease created by the shared Direct3D12 graphics owner.",
                nameof(graphics));
        }

        lease.VerifyActive();
        return new Direct3D12RenderContext(lease.Device, lease);
    }

    /// <summary>Creates the same recording adapter for an internal renderer with a directly retained device owner.</summary>
    /// <param name="device">Initialized device retained by the surrounding offscreen owner.</param>
    /// <returns>An adapter borrowing that exact device.</returns>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="InvalidOperationException">The device is unavailable, busy or accessed on another thread.</exception>
    internal static Direct3D12RenderContext ForDevice(Direct3D12Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        device.VerifyFrameAvailable();
        return new Direct3D12RenderContext(device, null);
    }

    /// <summary>Drains earlier submissions and synchronously prepares caller resources on the existing native device.</summary>
    /// <typeparam name="TState">Caller-owned preparation state.</typeparam>
    /// <param name="state">State forwarded to the callback without a closure requirement.</param>
    /// <param name="prepare">Synchronous callback which creates or updates caller-owned resources.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and before and after the callback.</param>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The adapter is faulted, another frame or callback is active, or the device
    ///     is unavailable or on another thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The borrowed graphics lease has begun retirement.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation was requested. Cancellation after admission faults the
    ///     adapter.
    /// </exception>
    /// <exception cref="AggregateException">An admitted operation failed and retirement could not be proved.</exception>
    /// <remarks>
    ///     Callback and native failures propagate after an attempt to establish retirement. This
    ///     adapter never releases caller-created resources, including partially prepared resources.
    /// </remarks>
    public void Prepare<TState>(TState state, Direct3D12PreparationAction<TState> prepare,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        VerifyAdmission();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            _device.PrepareResourceUpdates();
            cancellationToken.ThrowIfCancellationRequested();
            var token = _device.BeginExternalCallback();
            try
            {
                var context = new Direct3D12PreparationContext(_device, token);
                prepare(in context, state);
            }
            finally
            {
                _device.EndExternalCallback(token);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception failure)
        {
            RetireFailedOperation(failure);
            throw;
        }
    }

    /// <summary>Records and presents one frame on a shared native surface belonging to this adapter's exact device.</summary>
    /// <typeparam name="TState">Caller-owned rendering state.</typeparam>
    /// <param name="surface">Borrowed initialized surface retained through submission and retirement.</param>
    /// <param name="frame">Host frame identity and timing supplied to the callback.</param>
    /// <param name="state">State forwarded to the callback without a per-frame closure requirement.</param>
    /// <param name="record">Synchronous callback which records caller rendering without submitting the command list.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and before and after recording.</param>
    /// <returns>True after the frame has been submitted and the native presentation call has succeeded.</returns>
    /// <exception cref="ArgumentNullException">The surface or callback is null.</exception>
    /// <exception cref="ArgumentException">The surface is not a shared native surface on this exact device.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The adapter is faulted, another frame or callback is active, or the device
    ///     is unavailable or on another thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The borrowed lease or surface has begun retirement.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation was requested. Cancellation after admission discards the
    ///     recording and faults the adapter.
    /// </exception>
    /// <exception cref="AggregateException">An admitted operation failed and retirement could not be proved.</exception>
    /// <remarks>
    ///     Callback and native failures propagate after an attempt to discard or drain the frame.
    ///     Retain application resources when retirement is uncertain; failure never authorizes their release.
    /// </remarks>
    public bool Render<TState>(INativeViewportSurface surface, in NativeViewportFrame frame, TState state,
        Direct3D12FrameAction<TState> record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(record);
        if (surface is not Direct3D12Surface native)
        {
            throw new ArgumentException("Rendering requires a surface created by the shared Direct3D12 graphics owner.",
                nameof(surface));
        }

        return RecordTarget(native, in frame, state, record, true, cancellationToken);
    }

    /// <summary>Runs the same guarded recorder for a visible surface or the existing internal offscreen target.</summary>
    /// <typeparam name="TState">Caller-owned rendering state.</typeparam>
    /// <param name="target">Exact device-owned target retained through submission and retirement.</param>
    /// <param name="frame">Host frame identity and timing.</param>
    /// <param name="state">Caller state forwarded to the recording callback.</param>
    /// <param name="record">Synchronous callback which leaves the color target in render-target state.</param>
    /// <param name="present">Whether to present the recorded target; valid only for a window surface.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and before and after recording.</param>
    /// <returns>True only when a window surface was presented; false after a successful offscreen submission.</returns>
    /// <exception cref="ArgumentException">The target type, device or requested presentation does not match.</exception>
    /// <exception cref="InvalidOperationException">Admission is unavailable or the target's native resource is no longer live.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <exception cref="AggregateException">An admitted operation failed and retirement could not be proved.</exception>
    internal bool RecordTarget<TState>(IDirect3D12RenderTarget target, in NativeViewportFrame frame,
        TState state, Direct3D12FrameAction<TState> record, bool present, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(record);
        VerifyAdmission();
        if (!ReferenceEquals(target.Device, _device))
        {
            throw new ArgumentException("The render target belongs to a different graphics device.", nameof(target));
        }

        var format = target switch
        {
            Direct3D12Surface => Format.B8G8R8A8_UNorm,
            Direct3D12OffscreenTarget => Format.B8G8R8A8_UNorm_SRgb,
            SceneInspectionTargets => Format.R32G32B32A32_UInt,
            SceneInspectionFrameTargets => Format.R32G32B32A32_UInt,
            _ => throw new ArgumentException("The render target has no supported public color-target contract.",
                nameof(target))
        };
        if (present && target is not Direct3D12Surface)
        {
            throw new ArgumentException("Only a native window surface can be presented.", nameof(target));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var (buffer, colorTarget) = target.CurrentTarget();
        var width = target.PixelWidth;
        var height = target.PixelHeight;
        if (buffer.NativePointer == 0 || width == 0 || height == 0)
        {
            throw new InvalidOperationException("The native render target is unavailable.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var commands = _device.BeginFrame(target, false);
            cancellationToken.ThrowIfCancellationRequested();
            var token = _device.BeginExternalCallback();
            try
            {
                var context = new Direct3D12FrameContext(_device, token, commands, buffer, colorTarget,
                    width, height, format, in frame);
                record(in context, state);
            }
            finally
            {
                _device.EndExternalCallback(token);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (present)
            {
                _device.Present((Direct3D12Surface)target);
            }
            else
            {
                _device.EndFrame(target);
            }

            return present;
        }
        catch (Exception failure)
        {
            RetireFailedOperation(failure);
            throw;
        }
    }

    /// <summary>Rejects unavailable ownership and reentry before any operation can alter native recording state.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The adapter is faulted, another operation is active, or the device or
    ///     thread is unavailable.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The borrowed lease has begun retirement.</exception>
    private void VerifyAdmission()
    {
        if (_faulted)
        {
            throw new InvalidOperationException("The native rendering adapter is faulted and cannot be reused.");
        }

        _lease?.VerifyActive();
        _device.VerifyFrameAvailable();
    }

    /// <summary>Permanently faults this adapter and asks the existing device owner to discard or drain failed work.</summary>
    /// <param name="failure">Original admitted operation failure, retained if retirement also fails.</param>
    /// <exception cref="AggregateException">
    ///     Retirement failed, remained uncertain, or reported independent
    ///     submission-notification failures.
    /// </exception>
    /// <remarks>
    ///     No native resource is released here. A proven retirement leaves the original failure
    ///     to the enclosing catch; uncertain retirement preserves both failures and all existing owners.
    /// </remarks>
    private void RetireFailedOperation(Exception failure)
    {
        _faulted = true;
        NativeViewportRetirement retirement;
        Exception? retirementFailure;
        try
        {
            retirement = _device.EstablishRetirement(out retirementFailure, false);
        }
        catch (Exception cleanupFailure)
        {
            throw new AggregateException(
                "Native rendering failed and retirement could not be established; retain referenced resources.",
                failure, cleanupFailure);
        }

        if (retirement == NativeViewportRetirement.Uncertain)
        {
            throw new AggregateException(
                "Native rendering failed and retirement remains uncertain; retain referenced resources.",
                failure,
                retirementFailure ?? new InvalidOperationException("The device owner did not prove GPU retirement."));
        }

        if (retirementFailure is not null)
        {
            throw new AggregateException(
                "Native rendering failed and submission notification also failed; GPU retirement is proven.",
                failure, retirementFailure);
        }
    }
}
