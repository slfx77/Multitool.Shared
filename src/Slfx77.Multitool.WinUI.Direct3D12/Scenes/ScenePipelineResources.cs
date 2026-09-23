using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one root signature and bounded scene, selection and optional surface-inspection pipelines.</summary>
/// <remarks>The containing renderer retains this owner before Initialize. The borrowed device outlives
/// every native pipeline; GPU users must retire before Dispose. All release actions are registered
/// before native creation. Failed pipeline releases retain the root-signature prerequisite for retry.</remarks>
internal sealed class ScenePipelineResources : IDisposable
{
    /// <summary>Root parameter for the exact fifty DWORD values at register b0.</summary>
    internal const uint ConstantsRootParameter = 0;
    /// <summary>Root parameter for the single pixel-shader resource descriptor at t0.</summary>
    internal const uint TextureRootParameter = 1;
    /// <summary>Root parameter for the single pixel-shader sampler descriptor at s0.</summary>
    internal const uint SamplerRootParameter = 2;
    /// <summary>Normal-map resource table at t1.</summary>
    internal const uint NormalTextureRootParameter = 3;
    /// <summary>Normal-map sampler table at s1.</summary>
    internal const uint NormalSamplerRootParameter = 4;
    /// <summary>Occlusion-map resource table at t2.</summary>
    internal const uint OcclusionTextureRootParameter = 5;
    /// <summary>Occlusion-map sampler table at s2.</summary>
    internal const uint OcclusionSamplerRootParameter = 6;
    /// <summary>Linear metallic-roughness resource table at t3.</summary>
    internal const uint MetallicRoughnessTextureRootParameter = 7;
    /// <summary>Metallic-roughness sampler table at s3.</summary>
    internal const uint MetallicRoughnessSamplerRootParameter = 8;
    /// <summary>Linear dielectric specular strength resource table at t4.</summary>
    internal const uint SpecularTextureRootParameter = 9;
    /// <summary>Specular strength sampler table at s4.</summary>
    internal const uint SpecularSamplerRootParameter = 10;
    /// <summary>sRGB emissive resource table at t5.</summary>
    internal const uint EmissiveTextureRootParameter = 11;
    /// <summary>Emissive sampler table at s5.</summary>
    internal const uint EmissiveSamplerRootParameter = 12;
    /// <summary>sRGB specular-color resource table at t6.</summary>
    internal const uint SpecularColorTextureRootParameter = 13;
    /// <summary>Independent specular-color sampler table at s6.</summary>
    internal const uint SpecularColorSamplerRootParameter = 14;
    /// <summary>The complete bounded family, including solid and material-bearing wireframe draws.</summary>
    internal const int PipelineCount = ScenePipelineVariants.Count;
    /// <summary>The bounded inspection family for material sidedness, rigid winding and wireframe rasterization.</summary>
    internal const int InspectionPipelineCount = 8;

    /// <summary>Private immutable input declarations reused by the bounded native creation calls.</summary>
    private static readonly InputElementDescription[] VertexElements =
    [
        new("POSITION", 0, Format.R32G32B32_Float, 0, 0),
        new("NORMAL", 0, Format.R32G32B32_Float, 12, 0),
        new("COLOR", 0, Format.R32G32B32A32_Float, 24, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, 40, 0),
        new("TANGENT", 0, Format.R32G32B32_Float, 48, 0),
        new("BINORMAL", 0, Format.R32G32B32_Float, 60, 0),
        new("TEXCOORD", 1, Format.R32G32_Float, 72, 0),
        new("TEXCOORD", 2, Format.R32G32_Float, 80, 0),
        new("TEXCOORD", 3, Format.R32G32_Float, 88, 0),
        new("TEXCOORD", 4, Format.R32G32_Float, 96, 0),
        new("TEXCOORD", 5, Format.R32G32_Float, 104, 0),
        new("TEXCOORD", 6, Format.R32G32_Float, 112, 0)
    ];
    /// <summary>The one exact sRGB output view expected from the containing frame-target owner.</summary>
    private static readonly Format[] TargetFormats = [Format.B8G8R8A8_UNorm_SRgb];
    /// <summary>Exact instance, triangle and raster-depth bits written by the inspection shader.</summary>
    private static readonly Format[] InspectionTargetFormats = [Format.R32G32B32A32_UInt];

    private readonly Direct3D12Device _device;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly ID3D12PipelineState?[] _pipelines = new ID3D12PipelineState?[PipelineCount];
    private readonly ID3D12PipelineState?[] _inspectionPipelines = new ID3D12PipelineState?[InspectionPipelineCount];
    private ID3D12RootSignature? _rootSignature;
    private ID3D12PipelineState? _selectionPipeline;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _inspectionInitializationAttempted;
    private bool _inspectionInitialized;
    private bool _stopping;

    /// <summary>Publishes managed ownership and registers every future native release before allocating native resources.</summary>
    /// <param name="device">Borrowed native device whose owner thread and lifetime enclose this component.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    internal ScenePipelineResources(Direct3D12Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;
        for (var index = 0; index < PipelineCount; index++)
        {
            var slot = index;
            _resources.Add(() => ReleasePipeline(slot), "native scene pipeline");
        }
        for (var index = 0; index < InspectionPipelineCount; index++)
        {
            var slot = index;
            _resources.Add(() => ReleaseInspectionPipeline(slot), "native surface-inspection pipeline");
        }
        _resources.Add(ReleaseSelectionPipeline, "native selection pipeline");
        _resources.Add(ReleaseRootSignature, "native scene root signature", 1);
    }

    /// <summary>Gets the borrowed root signature only after all pipeline variants initialize.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on the wrong thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal ID3D12RootSignature RootSignature
    {
        get
        {
            VerifyReady();
            return _rootSignature!;
        }
    }

    /// <summary>Gets the borrowed final-pass selection pipeline with depth testing and writing disabled.</summary>
    internal ID3D12PipelineState SelectionPipeline
    {
        get
        {
            VerifyReady();
            return _selectionPipeline!;
        }
    }

    /// <summary>Compiles the embedded shaders and creates the complete bounded native pipeline family.</summary>
    /// <exception cref="InvalidOperationException">Initialization was already attempted, the ABI differs, or shader compilation fails.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted) throw new InvalidOperationException("Native scene pipeline initialization is one-shot.");
        _initializationAttempted = true;
        _device.PrepareResourceUpdates();
        if (Unsafe.SizeOf<SceneShaderConstants>() != SceneShaderConstants.ByteLength ||
            Unsafe.SizeOf<SceneGpuVertex>() != SceneGpuVertex.Stride)
            throw new InvalidOperationException("The native scene input ABI does not match its HLSL layout.");
        var source = SceneShaderCompiler.ReadSource();
        var vertexShader = SceneShaderCompiler.Compile(source, "VSMain", "vs_5_1");
        var pixelShader = SceneShaderCompiler.Compile(source, "PSMain", "ps_5_1");
        InitializeRootSignature();
        for (var alpha = 0; alpha < 4; alpha++)
        {
            for (var sided = 0; sided < 2; sided++)
            {
                for (var winding = 0; winding < 2; winding++)
                {
                    for (var sky = 0; sky < 2; sky++)
                    {
                        for (var wireframe = 0; wireframe < 2; wireframe++)
                        {
                            var index = ScenePipelineVariants.GetIndex((SceneAlphaMode)alpha,
                                sided != 0, winding != 0, sky != 0, wireframe != 0);
                            _pipelines[index] = _device.Device.CreateGraphicsPipelineState(
                                CreateDescription((SceneAlphaMode)alpha, sided != 0, winding != 0,
                                    vertexShader, pixelShader, sky != 0, wireframe != 0));
                        }
                    }
                }
            }
        }
        _selectionPipeline = _device.Device.CreateGraphicsPipelineState(CreateSelectionDescription(
            SceneShaderCompiler.Compile(source, "VSSelection", "vs_5_1"),
            SceneShaderCompiler.Compile(source, "PSSelection", "ps_5_1")));
        _initialized = true;
    }

    /// <summary>Gets a borrowed precreated pipeline with explicit material alpha, sidedness and known outer winding.</summary>
    /// <param name="alphaMode">Exactly Opaque, Mask, Blend or Additive.</param>
    /// <param name="doubleSided">Whether source material permits back-face fragments.</param>
    /// <param name="flipWinding">Known common rigid outer reflection; never inferred from an arbitrary skin joint.</param>
    /// <param name="sky">Disables depth testing and writing for the camera-centered background pass.</param>
    /// <param name="wireframe">Selects precreated triangle-edge rasterization with the same material.</param>
    /// <returns>The native pipeline retained until successful owner retirement.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha mode is undefined.</exception>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on the wrong thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal ID3D12PipelineState GetPipeline(SceneAlphaMode alphaMode, bool doubleSided, bool flipWinding,
        bool sky = false, bool wireframe = false)
    {
        VerifyReady();
        return _pipelines[ScenePipelineVariants.GetIndex(alphaMode, doubleSided, flipWinding, sky, wireframe)]!;
    }

    /// <summary>Gets a depth-writing integer-ID pipeline using the same source rasterization and root layout.</summary>
    /// <param name="doubleSided">Whether the source material permits both sides.</param>
    /// <param name="flipWinding">The same known rigid reflection used by the ordinary scene draw.</param>
    /// <param name="wireframe">Whether to retain material-bearing triangle-edge rasterization.</param>
    /// <returns>A borrowed inspection PSO retained with the containing scene's root signature.</returns>
    /// <exception cref="InvalidOperationException">The scene family is unavailable, lazy allocation is attempted during recording,
    /// an earlier inspection initialization failed, or shader/native creation fails.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <remarks>The first call creates all eight variants while the device is idle, before BeginFrame.
    /// Later calls only select retained handles and are permitted during the existing command recording.</remarks>
    internal ID3D12PipelineState GetInspectionPipeline(bool doubleSided, bool flipWinding, bool wireframe)
    {
        VerifyReady();
        if (!_inspectionInitialized) InitializeInspectionPipelines();
        var index = ((doubleSided ? 1 : 0) * 2 + (flipWinding ? 1 : 0)) * 2 + (wireframe ? 1 : 0);
        return _inspectionPipelines[index]!;
    }

    /// <summary>Compiles one inspection pixel entry and creates every optional variant under pre-registered ownership.</summary>
    /// <exception cref="InvalidOperationException">Recording is active, allocation was already attempted, or compilation/native creation fails.</exception>
    /// <remarks>A failed partial family is never retried or exposed. Its handles stay owned until GPU retirement,
    /// and the common root remains a prerequisite of both the ordinary and inspection pipeline families.</remarks>
    private void InitializeInspectionPipelines()
    {
        if (_inspectionInitializationAttempted)
            throw new InvalidOperationException("Native surface-inspection pipeline initialization previously failed.");
        _device.PrepareResourceUpdates();
        _inspectionInitializationAttempted = true;
        var source = SceneShaderCompiler.ReadSource();
        var vertexShader = SceneShaderCompiler.Compile(source, "VSMain", "vs_5_1");
        var pixelShader = SceneShaderCompiler.Compile(source, "PSInspection", "ps_5_1");
        for (var sided = 0; sided < 2; sided++)
        for (var winding = 0; winding < 2; winding++)
        for (var wireframe = 0; wireframe < 2; wireframe++)
        {
            var description = CreateDescription(SceneAlphaMode.Opaque, sided != 0, winding != 0,
                vertexShader, pixelShader, sky: false, wireframe: wireframe != 0);
            description.RenderTargetFormats = InspectionTargetFormats;
            var index = (sided * 2 + winding) * 2 + wireframe;
            _inspectionPipelines[index] = _device.Device.CreateGraphicsPipelineState(description);
        }
        _inspectionInitialized = true;
    }

    /// <summary>Describes fifty constants and fourteen independent one-entry tables, exactly the 64-DWORD root budget.</summary>
    /// <returns>A root signature without application-owned static samplers or unbounded descriptor ranges.</returns>
    private static RootSignatureDescription1 CreateRootDescription()
    {
        var constants = new RootParameter1(new RootConstants(0, 0, SceneShaderConstants.DwordCount), ShaderVisibility.All);
        var texture = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0)), ShaderVisibility.Pixel);
        var sampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 0)), ShaderVisibility.Pixel);
        var normal = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 1)), ShaderVisibility.Pixel);
        var normalSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 1)), ShaderVisibility.Pixel);
        var occlusion = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 2)), ShaderVisibility.Pixel);
        var occlusionSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 2)), ShaderVisibility.Pixel);
        var metalRough = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 3)), ShaderVisibility.Pixel);
        var metalRoughSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 3)), ShaderVisibility.Pixel);
        var specular = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 4)), ShaderVisibility.Pixel);
        var specularSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 4)), ShaderVisibility.Pixel);
        var emissive = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 5)), ShaderVisibility.Pixel);
        var emissiveSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 5)), ShaderVisibility.Pixel);
        var specularColor = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 6)), ShaderVisibility.Pixel);
        var specularColorSampler = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 1, 6)), ShaderVisibility.Pixel);
        // Fifty constants plus fourteen one-DWORD tables cost exactly sixty-four DWORDs.
        return new RootSignatureDescription1(RootSignatureFlags.AllowInputAssemblerInputLayout,
            [constants, texture, sampler, normal, normalSampler, occlusion, occlusionSampler,
                metalRough, metalRoughSampler, specular, specularSampler, emissive, emissiveSampler,
                specularColor, specularColorSampler]);
    }

    /// <summary>Owns serialization blobs explicitly and publishes the checked native result before blob cleanup.</summary>
    /// <remarks>The pinned description convenience overload has an error-result path that returns success
    /// with a null root signature. This uses its public serializer and the raw checked creation overload.</remarks>
    /// <exception cref="InvalidOperationException">Serialization fails or returns no signature; diagnostics are retained in the exception.</exception>
    private void InitializeRootSignature()
    {
        Blob? signature = null;
        Blob? errors = null;
        try
        {
            var description = new VersionedRootSignatureDescription(CreateRootDescription());
            var result = _device.Device.SerializeRootSignature(description, out signature, out errors);
            if (result.Failure || signature is null)
            {
                var details = errors?.AsString() ?? "No root-signature diagnostic blob was returned.";
                throw new InvalidOperationException($"Native scene root-signature serialization failed ({result}): {details}");
            }
            _rootSignature = _device.Device.CreateRootSignature(0, signature);
        }
        finally
        {
            try { errors?.Dispose(); }
            finally { signature?.Dispose(); }
        }
    }

    /// <summary>Creates one explicit PSO description with full-float inputs, sRGB output and single-sample depth.</summary>
    /// <param name="alphaMode">Controls blending and depth writes; shader constants must select the same alpha mode.</param>
    /// <param name="doubleSided">Disables back-face culling for a double-sided source material.</param>
    /// <param name="flipWinding">Reverses the initial counterclockwise screen front convention.</param>
    /// <param name="vertexShader">Owned managed vertex bytecode retained through this synchronous native creation.</param>
    /// <param name="pixelShader">Owned managed pixel bytecode retained through this synchronous native creation.</param>
    /// <param name="sky">Disables depth testing/writing, retaining BMT's authored-sky depth clipping policy.</param>
    /// <param name="wireframe">Uses the cached triangle-edge rasterizer without replacing material shaders.</param>
    /// <returns>The complete fixed-function descriptor for one bounded variant.</returns>
    private GraphicsPipelineStateDescription CreateDescription(SceneAlphaMode alphaMode, bool doubleSided,
        bool flipWinding, byte[] vertexShader, byte[] pixelShader, bool sky, bool wireframe = false)
    {
        return new GraphicsPipelineStateDescription
        {
            RootSignature = _rootSignature,
            VertexShader = vertexShader,
            PixelShader = pixelShader,
            BlendState = CreateBlendDescription(alphaMode),
            RasterizerState = new RasterizerDescription
            {
                FillMode = wireframe ? FillMode.Wireframe : FillMode.Solid,
                // Material wireframes expose all triangle edges, including back-facing geometry.
                // The solid presentation continues to honor authored material sidedness.
                CullMode = ScenePipelineVariants.ShouldCullBackFaces(doubleSided, wireframe) ? CullMode.Back : CullMode.None,
                FrontCounterClockwise = !flipWinding,
                DepthClipEnable = true,
                MultisampleEnable = false,
                // Matches Bethesda's single-sample native edge rasterizer; no overlay pass is added.
                AntialiasedLineEnable = wireframe
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = !sky,
                DepthWriteMask = sky || alphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive ? DepthWriteMask.Zero : DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(VertexElements),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = TargetFormats,
            DepthStencilFormat = Format.D32_Float,
            SampleDescription = new SampleDescription(1, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>Applies Bethesda's final, depth-independent line policy using the existing root-constant layout.</summary>
    /// <param name="vertexShader">Compiled position-only selection vertex entry.</param>
    /// <param name="pixelShader">Compiled constant-color selection pixel entry.</param>
    /// <returns>A single-sample line pipeline using the scene's sRGB output and depth attachment formats.</returns>
    private GraphicsPipelineStateDescription CreateSelectionDescription(byte[] vertexShader, byte[] pixelShader)
    {
        var description = CreateDescription(SceneAlphaMode.Blend, true, false, vertexShader, pixelShader, true);
        var blend = description.BlendState;
        blend.RenderTarget[0].DestinationBlendAlpha = Blend.Zero;
        description.BlendState = blend;
        var rasterizer = description.RasterizerState;
        rasterizer.AntialiasedLineEnable = true;
        description.RasterizerState = rasterizer;
        description.InputLayout = new InputLayoutDescription(
            new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0));
        description.PrimitiveTopologyType = PrimitiveTopologyType.Line;
        return description;
    }

    /// <summary>Preserves standard transparency and the nonpremultiplied additive effect profile with explicit color and alpha factors.</summary>
    /// <param name="alphaMode">Validated source material alpha behavior.</param>
    /// <returns>One target: Blend attenuates the destination; Additive retains it in both RGB and alpha.</returns>
    private static BlendDescription CreateBlendDescription(SceneAlphaMode alphaMode)
    {
        var result = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        result.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = alphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive,
            SourceBlend = Blend.SourceAlpha,
            DestinationBlend = alphaMode == SceneAlphaMode.Additive ? Blend.One : Blend.InverseSourceAlpha,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = alphaMode == SceneAlphaMode.Additive ? Blend.One : Blend.InverseSourceAlpha,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
        return result;
    }

    /// <summary>Rejects partial initialization, retirement and cross-thread use before exposing native handles.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on the wrong thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    private void VerifyReady()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized) throw new InvalidOperationException("The native scene pipeline family is not initialized.");
    }

    /// <summary>Releases one retired PSO, retaining its exact slot if native release throws.</summary>
    /// <param name="index">Fixed ownership slot registered before initialization.</param>
    private void ReleasePipeline(int index)
    {
        _pipelines[index]?.Dispose();
        _pipelines[index] = null;
    }

    /// <summary>Releases one retired optional inspection PSO without losing its handle when native release fails.</summary>
    /// <param name="index">The bounded ownership slot registered before any lazy allocation.</param>
    private void ReleaseInspectionPipeline(int index)
    {
        _inspectionPipelines[index]?.Dispose();
        _inspectionPipelines[index] = null;
    }

    /// <summary>Releases the retired selection PSO, retaining its handle when native release fails.</summary>
    private void ReleaseSelectionPipeline()
    {
        _selectionPipeline?.Dispose();
        _selectionPipeline = null;
    }

    /// <summary>Releases the root signature only after every dependent pipeline has retired successfully.</summary>
    private void ReleaseRootSignature()
    {
        _rootSignature?.Dispose();
        _rootSignature = null;
    }

    /// <summary>Retires independent PSOs before their root-signature prerequisite after caller-proven GPU completion.</summary>
    /// <exception cref="AggregateException">A release failed; failed resources and dependent prerequisites remain owned for retry.</exception>
    /// <exception cref="InvalidOperationException">Disposal is attempted outside the device's owning thread.</exception>
    public void Dispose()
    {
        _device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
    }
}
