// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>Renders a caller-defined triangle through public device preparation and frame recording contracts.</summary>
/// <remarks>
///     This assembly has no access to Shared internals. The viewport session retains the graphics lease and
///     surface, proves GPU retirement, and only then disposes this renderer. Returned native handles are borrowed
///     within synchronous callbacks. This renderer owns its shader pipelines, constant data and descriptor heap;
///     each frame transfers its descriptor range to Shared for completion-based reuse. This intentionally
///     single-descriptor example drains earlier uses through preparation before recording another frame.
/// </remarks>
public sealed class CustomTriangleRenderer : INativeViewportRenderer
{
    private const string VertexSource = """
                                        float4 main(uint id : SV_VertexID) : SV_Position
                                        {
                                            float2 positions[3] = { float2(-0.75, -0.75), float2(0, 0.75), float2(0.75, -0.75) };
                                            return float4(positions[id], 0.5, 1);
                                        }
                                        """;

    private const string PixelSource = """
                                       cbuffer ApplicationColor : register(b7, space2) { uint Color; };
                                       float4 main() : SV_Target { return Color == 0 ? float4(0, 1, 0, 1) : float4(1, 0, 0, 1); }
                                       """;

    private readonly RetiredResourceDisposal _resources = new();
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private ResourceResidencyCache<int, TriangleColorResource>? _colors;
    private Direct3D12RenderContext? _context;
    private ID3D12DescriptorHeap[] _descriptorHeaps = [];
    private ShaderDescriptorHeap? _descriptors;
    private bool _inCallback;
    private bool _initializationAttempted;
    private ResourceResidencyEntry<int, TriangleColorResource>? _lastColor;
    private ResourceResidencyEntry<int, TriangleColorResource>? _pendingColor;
    private ShaderPipelineResources? _pipelines;
    private bool _stopping;

    /// <summary>Gets the number of frames acknowledged only after successful native presentation.</summary>
    public long PresentedFrames { get; private set; }

    /// <summary>Gets the last successfully presented caller frame generation.</summary>
    public long PresentedGeneration { get; private set; }

    /// <summary>Gets the current descriptor count, including the latest frame until its GPU work retires.</summary>
    public int LiveDescriptorCount => _descriptors?.AllocatedCount ?? 0;

    /// <summary>Gets the generation of the last descriptor recorded, including an eventually abandoned frame.</summary>
    public long LastDescriptorGeneration { get; private set; }

    /// <summary>Gets the last recorded descriptor index; this sample deliberately has a one-slot heap.</summary>
    public int LastDescriptorIndex { get; private set; } = -1;

    /// <summary>Gets the adapter-reported aligned size charged for each native constant buffer.</summary>
    public long ColorAllocationBytes { get; private set; }

    /// <summary>Gets all reserved, resident and retiring native color bytes still owned by this renderer.</summary>
    public long ColorTotalBytes => _colors?.TotalBytes ?? 0;

    /// <summary>Gets bytes belonging to the successfully published color.</summary>
    public long ColorResidentBytes => _colors?.ResidentBytes ?? 0;

    /// <summary>Gets reserved bytes, including attached replacements which are not yet published.</summary>
    public long ColorReservedBytes => _colors?.ReservedBytes ?? 0;

    /// <summary>Gets replaced or abandoned bytes retained until their actual users retire.</summary>
    public long ColorRetiringBytes => _colors?.RetiringBytes ?? 0;

    /// <summary>Gets bytes pinned by recorded uses until their submission retires.</summary>
    public long ColorPinnedBytes => _colors?.PinnedBytes ?? 0;

    /// <summary>Gets the last accepted color, preserving it while replacement preparation is provisional.</summary>
    public uint? PublishedColor
    {
        get
        {
            VerifyAccess();
            if (_stopping || _colors is null || !_colors.TryAcquire(0, out var pin))
            {
                return null;
            }

            using (pin)
            {
                return pin!.Resource.Color;
            }
        }
    }

    /// <summary>Gets content readiness; an admitted callback failure permanently faults this renderer's context.</summary>
    public NativeViewportRenderState State { get; private set; } = NativeViewportRenderState.Empty;

    /// <summary>Gets whether a timer should request further frames; this sample redraws only after invalidation.</summary>
    public bool RequiresContinuousFrames => false;

    /// <summary>Reports initialization, callback failure and completed disposal through the standard viewport contract.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Compiles this application's shaders and creates its custom b7/space2 descriptor-table layout once.</summary>
    /// <param name="graphics">Borrowed graphics lease retained by the containing viewport session.</param>
    public void Initialize(INativeViewportGraphicsLease graphics)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(graphics);
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("The sample renderer initializes once.");
        }

        _initializationAttempted = true;
        SetState(NativeViewportRenderState.Preparing);
        try
        {
            _context = Direct3D12RenderContext.FromLease(graphics);
            _context.Prepare(this, static (in context, renderer) =>
                renderer.CreatePipelines(context.Device));
            SetState(NativeViewportRenderState.Ready);
        }
        catch
        {
            SetState(NativeViewportRenderState.Faulted);
            throw;
        }
    }

    /// <summary>Presents the default green triangle over an opaque blue background.</summary>
    /// <param name="surface">Borrowed native surface owned by the viewport.</param>
    /// <param name="frame">The exact requested generation and clock sample.</param>
    /// <returns>True only after the shared native adapter successfully presents.</returns>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
    {
        return Render(surface, in frame, 0, null);
    }

    /// <summary>
    ///     Releases application pipelines, descriptors and constant data after the containing session proves GPU
    ///     retirement.
    /// </summary>
    /// <remarks>
    ///     Failed release remains registered for a later retry; the borrowed graphics and surface are never disposed
    ///     here.
    /// </remarks>
    public void Dispose()
    {
        VerifyAccess();
        if (_inCallback)
        {
            throw new InvalidOperationException("The sample cannot dispose its pipelines inside a native callback.");
        }

        if (_stopping && !_resources.HasPending)
        {
            return;
        }

        _stopping = true;
        _resources.Dispose();
        _descriptorHeaps = [];
        SetState(NativeViewportRenderState.Empty);
    }

    /// <summary>Presents an application-selected color with an optional synchronous recording extension.</summary>
    /// <param name="surface">Borrowed native surface retained through GPU retirement.</param>
    /// <param name="frame">The exact caller frame identity.</param>
    /// <param name="color">Zero selects green; one selects red.</param>
    /// <param name="afterDraw">Optional application work after drawing and before submission; throwing aborts this context.</param>
    /// <param name="cancellationToken">Cancellation observed by the shared adapter before and after the callback.</param>
    /// <returns>True only when this frame was presented successfully.</returns>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame, uint color,
        Action? afterDraw, CancellationToken cancellationToken = default)
    {
        VerifyReady();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(color, 1u);
        try
        {
            // This sample reuses one descriptor and replaces colors after their earlier uses retire.
            _context!.Prepare(this, static (in context, renderer) => renderer.VerifyReady(), cancellationToken);
            var presented = _context.Render(surface, in frame, (Renderer: this, Color: color, AfterDraw: afterDraw),
                static (in context, state) =>
                    state.Renderer.Record(in context, state.Color, state.AfterDraw), cancellationToken);
            if (presented)
            {
                PresentedFrames++;
                PresentedGeneration = frame.Generation;
            }

            return presented;
        }
        catch
        {
            if (_context!.IsFaulted)
            {
                SetState(NativeViewportRenderState.Faulted);
            }

            throw;
        }
        finally
        {
            // Accepted submission publishes independently of a later presentation or observer failure.
            if (_pendingColor?.State == ResourceResidencyState.Resident)
            {
                _lastColor = _pendingColor;
            }

            _pendingColor = null;
        }
    }

    /// <summary>Demonstrates synchronous application preparation without exposing or independently owning the device.</summary>
    /// <param name="action">Application work performed only after the shared owner admits preparation.</param>
    /// <param name="cancellationToken">Cancellation observed before preparation admission and after the callback.</param>
    public void Prepare(Action action, CancellationToken cancellationToken = default)
    {
        VerifyReady();
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            _context!.Prepare((Renderer: this, Action: action),
                static (in context, state) =>
                {
                    state.Renderer._inCallback = true;
                    try
                    {
                        _ = context.Device;
                        state.Action();
                    }
                    finally
                    {
                        state.Renderer._inCallback = false;
                    }
                }, cancellationToken);
        }
        catch
        {
            if (_context!.IsFaulted)
            {
                SetState(NativeViewportRenderState.Faulted);
            }

            throw;
        }
    }

    /// <summary>Registers pipeline, descriptor and constant-data owners before their fallible native initialization.</summary>
    /// <param name="device">Borrowed device valid within the admitted preparation callback.</param>
    private void CreatePipelines(ID3D12Device device)
    {
        _pipelines = new ShaderPipelineResources(device, 1);
        _resources.Add(_pipelines, "application triangle pipelines");
        _pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [
                new RootParameter1(
                    new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ConstantBufferView, 1, 7, 2)),
                    ShaderVisibility.Pixel)
            ], [])));
        _descriptors = new ShaderDescriptorHeap(device,
            DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1);
        _resources.Add(_descriptors, "application descriptor heap");
        _descriptors.Initialize();
        _descriptorHeaps = [_descriptors.Heap];
        ColorAllocationBytes =
            checked((long)device.GetResourceAllocationInfo(0, ResourceDescription.Buffer(256)).SizeInBytes);
        _colors = new ResourceResidencyCache<int, TriangleColorResource>(checked(ColorAllocationBytes * 2), 2);
        _resources.Add(_colors, "application color cache");
        var vertex = ShaderCompiler.CompileSource(new ShaderSource("application-triangle.vs.hlsl", VertexSource),
            "main", "vs_5_1");
        var pixel = ShaderCompiler.CompileSource(new ShaderSource("application-triangle.ps.hlsl", PixelSource), "main",
            "ps_5_1");
        _pipelines.CreateGraphics(0, new GraphicsPipelineStateDescription
        {
            RootSignature = _pipelines.RootSignature,
            VertexShader = vertex,
            PixelShader = pixel,
            BlendState = BlendDescription.Opaque,
            RasterizerState = new RasterizerDescription
                { FillMode = FillMode.Solid, CullMode = CullMode.None, DepthClipEnable = true },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = false, DepthWriteMask = DepthWriteMask.Zero,
                DepthFunc = ComparisonFunction.Always, StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [Format.B8G8R8A8_UNorm],
            DepthStencilFormat = Format.Unknown,
            SampleDescription = new SampleDescription(1, 0),
            SampleMask = uint.MaxValue
        });
    }

    /// <summary>Binds this application's complete fixed state and records its own HLSL draw on the borrowed recorder.</summary>
    /// <param name="context">Scoped frame access supplied by the shared device owner.</param>
    /// <param name="color">Application constant-data selection, published through a bounded replacement cache.</param>
    /// <param name="afterDraw">Optional synchronous application callback before presentation.</param>
    private void Record(in Direct3D12FrameContext context, uint color, Action? afterDraw)
    {
        _inCallback = true;
        try
        {
            if (context.ColorFormat != Format.B8G8R8A8_UNorm)
            {
                throw new InvalidOperationException(
                    "This example pipeline requires the stock UNorm presentation format.");
            }

            var resource = GetColor(in context, color);
            var descriptor = _descriptors!.Allocate();
            try
            {
                context.RetireAfterFrame(descriptor, "application color descriptor");
            }
            catch
            {
                descriptor.Dispose();
                throw;
            }

            LastDescriptorGeneration = descriptor.Generation;
            LastDescriptorIndex = descriptor.Index;
            var colorView = new ConstantBufferViewDescription
            {
                BufferLocation = resource.Buffer.GPUVirtualAddress, SizeInBytes = 256
            };
            context.Device.CreateConstantBufferView(colorView, descriptor.Cpu());
            var commands = context.CommandList;
            commands.OMSetRenderTargets(context.ColorTarget);
            commands.ClearRenderTargetView(context.ColorTarget, new Color4(0, 0, 1));
            commands.RSSetViewport(new Viewport(0, 0, context.PixelWidth, context.PixelHeight, 0, 1));
            commands.RSSetScissorRect(checked((int)context.PixelWidth), checked((int)context.PixelHeight));
            commands.SetPipelineState(_pipelines!.GetPipeline(0));
            commands.SetGraphicsRootSignature(_pipelines.RootSignature);
            commands.SetDescriptorHeaps(_descriptorHeaps);
            commands.SetGraphicsRootDescriptorTable(0, descriptor.Gpu());
            commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            commands.DrawInstanced(3, 1, 0, 0);
            afterDraw?.Invoke();
        }
        finally
        {
            _inCallback = false;
        }
    }

    /// <summary>Reuses a pinned resident or prepares an exact replacement before recording any GPU reference.</summary>
    /// <param name="context">The stock frame callback, entered after this sample explicitly prepares and drains earlier uses.</param>
    /// <param name="color">Requested literal color, independent of cache identity.</param>
    /// <returns>A borrowed resource owned by the cache through every recorded use.</returns>
    /// <remarks>
    ///     The old entry's earlier uses are already retired by this sample's preparation call. The new entry still needs
    ///     this frame's proof. The retirement wrapper is registered before enlistment or native draw references;
    ///     it retains both charges until publication and retirement are known independently.
    /// </remarks>
    private TriangleColorResource GetColor(in Direct3D12FrameContext context, uint color)
    {
        if (_colors!.TryAcquire(0, out var pin))
        {
            if (pin!.Resource.Color == color)
            {
                try
                {
                    context.RetireAfterFrame(pin, "application resident color pin");
                }
                catch
                {
                    pin.Dispose();
                    throw;
                }

                return pin.Resource;
            }

            pin!.Dispose();
        }

        var candidate = _colors.Reserve(0, ColorAllocationBytes);
        var transferred = false;
        try
        {
            var resource = new TriangleColorResource(color);
            candidate.Attach(resource);
            resource.Initialize(context.Device);
            candidate.MarkPrepared();
            var retirement = new TriangleColorRetirement(candidate, _lastColor);
            context.RetireAfterFrame(retirement, "application color replacement");
            transferred = true;
            context.Enlist(candidate);
            _pendingColor = candidate;
            return resource;
        }
        catch
        {
            candidate.OnSubmissionOutcome(SubmissionOutcome.DefinitelyAbandoned);
            if (!transferred)
            {
                candidate.ReleaseAfterRetirement();
            }

            throw;
        }
    }

    /// <summary>Rejects inactive, disposed or recursively invoked renderer entry.</summary>
    private void VerifyReady()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (State != NativeViewportRenderState.Ready || _inCallback)
        {
            throw new InvalidOperationException("The sample renderer is unavailable or already recording.");
        }
    }

    /// <summary>Rejects access from another thread before changing readiness, callback state or resource ownership.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("The sample renderer belongs to its creating thread.");
        }
    }

    /// <summary>Publishes a readiness change without recreating the borrowed graphics or surface.</summary>
    /// <param name="state">The new renderer readiness.</param>
    private void SetState(NativeViewportRenderState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
