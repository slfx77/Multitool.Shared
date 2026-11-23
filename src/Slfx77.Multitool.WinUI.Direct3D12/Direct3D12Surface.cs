using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using SharpGen.Runtime;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;
using Vortice.DXGI;
using ISwapChainPanelNative = Vortice.WinUI.ISwapChainPanelNative;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Two-buffer composition swap chain owned by one real NativeViewport panel.</summary>
/// <param name="device">Borrowed native device, retained through surface retirement.</param>
/// <param name="panel">Exact native presentation panel on the graphics thread.</param>
/// <param name="host">Stable diagnostic host identity.</param>
/// <param name="trace">Borrowed failure-contained diagnostic sink.</param>
internal sealed class Direct3D12Surface(
    Direct3D12Device device,
    SwapChainPanel panel,
    string host,
    Direct3D12Trace trace) : INativeViewportSurface, IDirect3D12RenderTarget
{
    private readonly RetiredResourceDisposal _nativeCleanup = new();
    private readonly RetiredResourceDisposal _readbacks = new();
    private bool _bindAttempted;
    private RetiredResourceDisposal _bufferCleanup = new();
    private ID3D12Resource[] _buffers = [];
    private bool _capturing;
    private uint _descriptorSize;
    private uint? _presentedIndex;
    private RetiredResourceDisposal? _retirement;
    private IDXGISwapChain3? _swapChain;
    private ID3D12DescriptorHeap? _targets;

    /// <summary>Gets the exact native swap-chain identity for lifecycle evidence.</summary>
    internal long Identity { get; private set; }

    /// <summary>Whether a successfully presented buffer remains available without pending capture cleanup.</summary>
    internal bool CanCapture =>
        _retirement is null && !_capturing && !_readbacks.HasPending && _presentedIndex.HasValue;

    /// <summary>Gets the borrowed device whose lifetime encloses this surface.</summary>
    public Direct3D12Device Device => device;

    /// <summary>Gets the swap-chain buffer state restored before the actual native Present call.</summary>
    public ResourceStates RestingState => ResourceStates.Present;

    /// <summary>Returns the current swap-chain buffer and its matching real descriptor.</summary>
    /// <returns>The borrowed current buffer and descriptor handle.</returns>
    public (ID3D12Resource Buffer, CpuDescriptorHandle Target) CurrentTarget()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_retirement is not null, this);
        var index = _swapChain!.CurrentBackBufferIndex;
        return (_buffers[index],
            new CpuDescriptorHandle(_targets!.GetCPUDescriptorHandleForHeapStart(), (int)index, _descriptorSize));
    }

    /// <summary>Gets the successfully allocated physical width.</summary>
    public uint PixelWidth { get; private set; }

    /// <summary>Gets the successfully allocated physical height.</summary>
    public uint PixelHeight { get; private set; }

    /// <summary>Reallocates buffers only after the shared session has proved the common queue drained.</summary>
    /// <param name="width">New positive physical width.</param>
    /// <param name="height">New positive physical height.</param>
    public void Resize(uint width, uint height)
    {
        device.VerifyNoExternalCallback();
        ObjectDisposedException.ThrowIf(_retirement is not null, this);
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        if (_capturing)
        {
            throw new InvalidOperationException("A surface cannot resize during frame capture.");
        }

        // The containing viewport proved retirement before resize. Captures borrow the old buffers.
        _readbacks.Dispose();
        _presentedIndex = null;
        trace.WriteVerbose("resize-buffers-begin", new JsonObject
        {
            ["device"] = device.Identity, ["fromWidth"] = PixelWidth, ["fromHeight"] = PixelHeight,
            ["toWidth"] = width, ["toHeight"] = height
        });
        _bufferCleanup.Dispose();
        _buffers = [];
        _swapChain!.ResizeBuffers(2, width, height, Format.B8G8R8A8_UNorm, SwapChainFlags.None).CheckError();
        trace.WriteVerbose("resize-buffers-end");
        _bufferCleanup = new RetiredResourceDisposal();
        trace.WriteVerbose("acquire-buffers-begin");
        AcquireBuffers();
        trace.WriteVerbose("acquire-buffers-end");
        PixelWidth = width;
        PixelHeight = height;
        trace.Write("surface-resized", State());
    }

    /// <summary>Retains failed detachment ahead of buffers, descriptors and the native swap chain.</summary>
    public void Dispose()
    {
        device.VerifyNoExternalCallback();
        if (_capturing)
        {
            throw new InvalidOperationException("A surface cannot retire during frame capture.");
        }

        if (_retirement is null)
        {
            var cleanup = new RetiredResourceDisposal();
            if (_bindAttempted)
            {
                cleanup.Add(() => Bind(null), "native panel binding");
            }

            cleanup.Add(_readbacks, "presented frame readbacks");
            cleanup.Add(_bufferCleanup, "back buffers", 1);
            cleanup.Add(_nativeCleanup, "swap-chain native objects", 2);
            _retirement = cleanup;
        }

        var pending = _retirement.HasPending;
        _retirement.Dispose();
        if (pending)
        {
            trace.Write("surface-disposed", State());
        }
    }

    /// <summary>Allocates and registers the real swap chain before binding it to the already-owned panel.</summary>
    /// <param name="width">Positive physical width.</param>
    /// <param name="height">Positive physical height.</param>
    internal void Initialize(uint width, uint height)
    {
        device.VerifyNoExternalCallback();
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        if (_capturing)
        {
            throw new InvalidOperationException("A surface cannot resize during frame capture.");
        }

        var description = new SwapChainDescription1
        {
            Width = width, Height = height, Format = Format.B8G8R8A8_UNorm,
            BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.FlipSequential, Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore
        };
        using (var initial = device.Factory.CreateSwapChainForComposition(device.Queue, description))
        {
            _swapChain = initial.QueryInterface<IDXGISwapChain3>();
            _nativeCleanup.Add(_swapChain, "composition swap chain", 1);
            Identity = _swapChain.NativePointer.ToInt64();
        }

        _targets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 2 });
        _nativeCleanup.Add(_targets, "render target heap");
        _descriptorSize = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        AcquireBuffers();
        _bindAttempted = true;
        Bind(_swapChain);
        PixelWidth = width;
        PixelHeight = height;
        trace.Write("surface-created", State());
    }

    /// <summary>Registers each native buffer before creating the corresponding render-target descriptor.</summary>
    private void AcquireBuffers()
    {
        _buffers = new ID3D12Resource[2];
        for (uint index = 0; index < 2; index++)
        {
            var buffer = _swapChain!.GetBuffer<ID3D12Resource>(index);
            _buffers[index] = buffer;
            _bufferCleanup.Add(buffer, "swap-chain back buffer");
            device.Device.CreateRenderTargetView(buffer, null,
                new CpuDescriptorHandle(_targets!.GetCPUDescriptorHandleForHeapStart(), (int)index, _descriptorSize));
        }
    }

    /// <summary>Returns only after the actual native Present call succeeds.</summary>
    internal void Present()
    {
        device.VerifyNoExternalCallback();
        if (_capturing)
        {
            throw new InvalidOperationException("A surface cannot present during frame capture.");
        }

        var index = _swapChain!.CurrentBackBufferIndex;
        _swapChain.Present(1, PresentFlags.None).CheckError();
        _presentedIndex = index;
    }

    /// <summary>Copies the exact last presented buffer without rendering, swapping buffers or changing the playback clock.</summary>
    /// <param name="maximumReadbackBytes">Positive combined limit for the aligned native readback and returned CPU pixels.</param>
    /// <param name="cancellationToken">Cancellation checked before submission and after mandatory GPU retirement.</param>
    /// <returns>Tightly packed top-down BGRA8 bytes at the current physical surface size.</returns>
    /// <remarks>
    ///     The surface owns each readback before initialization. Failed recording, retirement or disposal
    ///     retains the owner ahead of the borrowed swap-chain buffers. No diagnostic callbacks or message-pumping
    ///     waits run inside capture. A completed capture leaves the current presentation unchanged.
    /// </remarks>
    internal byte[] CapturePresentedFrame(long maximumReadbackBytes, CancellationToken cancellationToken)
    {
        device.VerifyNoExternalCallback();
        ObjectDisposedException.ThrowIf(_retirement is not null, this);
        if (!CanCapture)
        {
            throw new InvalidOperationException(
                "The surface has no available presented frame or retains incomplete capture cleanup.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var source = _buffers[_presentedIndex!.Value];
        var current = CurrentTarget().Buffer;
        var readback = new Direct3D12TargetReadback(device);
        _readbacks.Add(readback, "presented frame readback");
        _capturing = true;
        try
        {
            Exception? failure = null;
            byte[]? pixels = null;
            try
            {
                readback.Initialize(source, maximumReadbackBytes);
                cancellationToken.ThrowIfCancellationRequested();
                var commands = device.BeginFrame(this, false);
                readback.Record(commands, source,
                    ReferenceEquals(source, current) ? ResourceStates.RenderTarget : ResourceStates.Present);
                device.EndFrame(this);
                pixels = readback.Read(cancellationToken);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            try
            {
                if (device.EstablishRetirement(out var retirementFailure, false) == NativeViewportRetirement.Uncertain)
                {
                    throw new InvalidOperationException(
                        "Presented-frame capture retirement is uncertain; the surface retains its readback.",
                        retirementFailure);
                }

                _readbacks.Dispose();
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

            return pixels!;
        }
        finally
        {
            _capturing = false;
        }
    }

    /// <summary>Binds or detaches on the exact panel's owning UI thread using the public native interface.</summary>
    /// <param name="swapChain">Actual chain, or null for detachment.</param>
    private void Bind(IDXGISwapChain3? swapChain)
    {
        if (!panel.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Native panel binding requires its UI thread.");
        }

        using var peer = new ComObject(panel);
        using var native = peer.QueryInterface<ISwapChainPanelNative>();
        native.SetSwapChain(swapChain).CheckError();
    }

    /// <summary>Captures source-independent native identities and actual allocated dimensions.</summary>
    /// <returns>Owned diagnostic JSON fields.</returns>
    private JsonObject State()
    {
        return new JsonObject
        {
            ["host"] = host, ["device"] = device.Identity, ["surface"] = Identity,
            ["width"] = PixelWidth, ["height"] = PixelHeight
        };
    }
}
