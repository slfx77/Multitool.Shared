// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one root signature and bounded scene, selection and optional surface-inspection pipelines.</summary>
/// <remarks>
///     The containing renderer retains this owner before Initialize. The borrowed device outlives
///     every native pipeline; GPU users must retire before Dispose. All release actions are registered
///     before native creation. Failed pipeline releases retain the root-signature prerequisite for retry.
/// </remarks>
internal sealed class ScenePipelineResources : IDisposable
{
    /// <summary>Root parameter for the exact material and camera DWORD values at register b0.</summary>
    internal const uint ConstantsRootParameter = 0;

    /// <summary>Contiguous material texture table at t0 through t10.</summary>
    internal const uint MaterialTexturesRootParameter = 1;

    /// <summary>Contiguous material sampler table at s0 through s10.</summary>
    internal const uint MaterialSamplersRootParameter = 2;

    /// <summary>One opaque-scene color or mip resource at t11.</summary>
    internal const uint OpaqueTextureRootParameter = 3;

    /// <summary>One retained four-sample opaque-scene texture at t12 for sample-matched transmission.</summary>
    internal const uint OpaqueSamplesRootParameter = 4;

    /// <summary>The complete bounded family, including solid and material-bearing wireframe draws.</summary>
    internal const int PipelineCount = ScenePipelineVariants.Count;

    /// <summary>The bounded inspection family for material sidedness, rigid winding and wireframe rasterization.</summary>
    internal const int InspectionPipelineCount = 8;

    private const int DisplayBlendFirstSlot = 2 * PipelineCount + 2 * InspectionPipelineCount +
                                              ScenePipelineVariants.ViewDepthOffsetCount + 2;
    private const int CollisionSlot = DisplayBlendFirstSlot + PipelineCount;

    /// <summary>Private immutable input declarations reused by the bounded native creation calls.</summary>
    private static readonly InputElementDescription[] VertexElements =
    [
        new("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
        new("NORMAL", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.NormalOffset, 0),
        new("COLOR", 0, Format.R32G32B32A32_Float, NativeSceneVertexLayout.ColorOffset, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0),
        new("TANGENT", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.TangentOffset, 0),
        new("BINORMAL", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.BitangentOffset, 0),
        new("TEXCOORD", 1, Format.R32G32_Float, NativeSceneVertexLayout.NormalTexCoordOffset, 0),
        new("TEXCOORD", 2, Format.R32G32_Float, NativeSceneVertexLayout.OcclusionTexCoordOffset, 0),
        new("TEXCOORD", 3, Format.R32G32_Float, NativeSceneVertexLayout.MetallicRoughnessTexCoordOffset, 0),
        new("TEXCOORD", 4, Format.R32G32_Float, NativeSceneVertexLayout.SpecularTexCoordOffset, 0),
        new("TEXCOORD", 5, Format.R32G32_Float, NativeSceneVertexLayout.EmissiveTexCoordOffset, 0),
        new("TEXCOORD", 6, Format.R32G32_Float, NativeSceneVertexLayout.SpecularColorTexCoordOffset, 0),
        new("TEXCOORD", 7, Format.R32G32_Float, NativeSceneVertexLayout.TransmissionTexCoordOffset, 0),
        new("TEXCOORD", 8, Format.R32G32_Float, NativeSceneVertexLayout.ClearcoatTexCoordOffset, 0),
        new("TEXCOORD", 9, Format.R32G32_Float, NativeSceneVertexLayout.ClearcoatRoughnessTexCoordOffset, 0),
        new("TEXCOORD", 10, Format.R32G32_Float, NativeSceneVertexLayout.ClearcoatNormalTexCoordOffset, 0)
    ];

    /// <summary>Exact instance, triangle and raster-depth bits written by the inspection shader.</summary>
    private static readonly Format[] InspectionTargetFormats = [Format.R32G32B32A32_UInt];

    private static readonly Format[] DisplayBlendTargetFormats = [Format.B8G8R8A8_UNorm];

    private readonly Format _depthFormat;

    private readonly Direct3D12Device _device;
    private readonly ID3D12PipelineState?[] _displayBlendPipelines = new ID3D12PipelineState?[PipelineCount];
    private readonly ID3D12PipelineState?[] _inspectionPipelines = new ID3D12PipelineState?[InspectionPipelineCount];
    private readonly ID3D12PipelineState?[] _pipelines = new ID3D12PipelineState?[PipelineCount];
    private readonly RetiredResourceDisposal _resources = new();
    private readonly uint _sampleCount;
    private ID3D12PipelineState? _collisionPipeline;

    /// <summary>The exact immutable output view expected from the containing frame-target owner.</summary>
    private readonly Format[] _targetFormats;

    private readonly ID3D12PipelineState?[] _transmissionPipelines = new ID3D12PipelineState?[PipelineCount];

    private readonly ID3D12PipelineState?[] _viewDepthInspectionPipelines =
        new ID3D12PipelineState?[InspectionPipelineCount];

    private readonly ID3D12PipelineState?[] _viewDepthPipelines =
        new ID3D12PipelineState?[ScenePipelineVariants.ViewDepthOffsetCount];

    private bool _displayBlendInitializationAttempted;
    private bool _displayBlendInitialized;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This is a borrowed PSO from a retained ShaderPipelineResources slot. ReleasePipelineResources disposes that family after caller-proven GPU retirement; failed slot releases retain the root prerequisite and this alias for retry.")]
    private ID3D12PipelineState? _downsamplePipeline;

    private bool _initializationAttempted;
    private bool _initialized;
    private bool _inspectionInitializationAttempted;
    private bool _inspectionInitialized;

    [SuppressMessage("Usage", "CA2213", Justification =
        "The constructor registers ReleasePipelineResources in _resources before initialization. That callback disposes the complete family and clears this field only on success, retaining failed pipelines and their root prerequisite for retry.")]
    private ShaderPipelineResources? _pipelineResources;

    private ID3D12RootSignature? _rootSignature;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This is a borrowed PSO from a retained ShaderPipelineResources slot. ReleasePipelineResources disposes that family after caller-proven GPU retirement; failed slot releases retain the root prerequisite and this alias for retry.")]
    private ID3D12PipelineState? _selectionPipeline;

    private bool _stopping;
    private bool _transmissionInitializationAttempted;
    private bool _transmissionInitialized;
    private bool _viewDepthInitializationAttempted;
    private bool _viewDepthInitialized;
    private bool _viewDepthInspectionInitializationAttempted;
    private bool _viewDepthInspectionInitialized;

    /// <summary>Publishes managed ownership and registers every future native release before allocating native resources.</summary>
    /// <param name="device">Borrowed native device whose owner thread and lifetime enclose this component.</param>
    /// <param name="sampleCount">One or four visible color/depth samples; inspection and mip generation remain single-sampled.</param>
    /// <param name="colorDomain">The immutable scene color arithmetic, including the final selection pass.</param>
    /// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample count is neither one nor four.</exception>
    internal ScenePipelineResources(Direct3D12Device device, uint sampleCount = 1,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (sampleCount is not (1 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        _device = device;
        _targetFormats = [NativeSceneColorPolicy.TargetFormat(colorDomain)];
        _depthFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        _sampleCount = sampleCount;
        _resources.Add(ReleasePipelineResources, "native scene pipeline family");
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

    /// <summary>Gets the prepared depth-tested collision line pipeline when the scene requested one.</summary>
    internal ID3D12PipelineState CollisionPipeline
    {
        get
        {
            VerifyReady();
            return _collisionPipeline ?? throw new InvalidOperationException("The scene has no collision line pipeline.");
        }
    }

    /// <summary>Gets the depth-free fullscreen opaque-color mip pipeline using the same root signature and descriptor heaps.</summary>
    internal ID3D12PipelineState DownsamplePipeline
    {
        get
        {
            VerifyReady();
            return _downsamplePipeline!;
        }
    }

    /// <summary>Retires independent PSOs before their root-signature prerequisite after caller-proven GPU completion.</summary>
    /// <exception cref="AggregateException">
    ///     A release failed; failed resources and dependent prerequisites remain owned for
    ///     retry.
    /// </exception>
    /// <exception cref="InvalidOperationException">Disposal is attempted outside the device's owning thread.</exception>
    public void Dispose()
    {
        _device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
    }

    /// <summary>Takes the scene programs from the <c>neutral</c> pack and creates the complete bounded native pipeline family.</summary>
    /// <param name="collisionLines">Whether the source needs the depth-tested collision overlay pipeline.</param>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was already attempted, the ABI differs, or native creation fails.
    /// </exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks a program.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize(bool collisionLines = false)
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Native scene pipeline initialization is one-shot.");
        }

        _initializationAttempted = true;
        _device.PrepareResourceUpdates();
        if (Unsafe.SizeOf<SceneShaderConstants>() != SceneShaderConstants.ByteLength ||
            Unsafe.SizeOf<SceneGpuVertex>() != SceneGpuVertex.Stride)
        {
            throw new InvalidOperationException("The native scene input ABI does not match its HLSL layout.");
        }

        var packs = ShaderPackFolder.Application;
        var vertexShader = SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex);
        var pixelShader = SceneShaderCompiler.SceneBytecode(packs, "PSMain", ShaderStage.Pixel,
            ("SCENE_SAMPLE_COUNT", SceneShaderCompiler.SampleCountDefinition(_sampleCount)));
        var selectionVertex = SceneShaderCompiler.SceneBytecode(packs, "VSSelection", ShaderStage.Vertex);
        var selectionPixel = SceneShaderCompiler.SceneBytecode(packs, "PSSelection", ShaderStage.Pixel);
        var downsampleVertex = SceneShaderCompiler.SceneBytecode(packs, "VSFullscreen", ShaderStage.Vertex);
        var downsamplePixel = SceneShaderCompiler.SceneBytecode(packs, "PSDownsample", ShaderStage.Pixel);
        InitializeRootSignature(collisionLines);
        CreateScenePipelineFamily(_pipelines, 0, vertexShader, pixelShader);
        _selectionPipeline = _pipelineResources!.CreateGraphics(PipelineCount,
            CreateLineDescription(selectionVertex, selectionPixel, depthTest: false));
        _downsamplePipeline = _pipelineResources.CreateGraphics(PipelineCount + 1,
            CreateDownsampleDescription(downsampleVertex, downsamplePixel));
        if (collisionLines)
        {
            _collisionPipeline = _pipelineResources.CreateGraphics(CollisionSlot,
                CreateLineDescription(selectionVertex, selectionPixel, depthTest: true));
        }
        _initialized = true;
    }

    /// <summary>Prepares the stock encoded-output family before any command recording.</summary>
    /// <remarks>Every PSO is owned by the existing retryable pipeline bank and shares its retained root signature.</remarks>
    internal void PrepareDisplayBlendPipelines()
    {
        VerifyReady();
        if (_displayBlendInitialized)
        {
            return;
        }

        if (_displayBlendInitializationAttempted)
        {
            throw new InvalidOperationException("Display-blend pipeline preparation previously failed.");
        }

        _displayBlendInitializationAttempted = true;
        _device.PrepareResourceUpdates();
        var packs = ShaderPackFolder.Application;
        CreateScenePipelineFamily(_displayBlendPipelines, DisplayBlendFirstSlot,
            SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex),
            SceneShaderCompiler.SceneBytecode(packs, "PSMain", ShaderStage.Pixel, ("SCENE_DISPLAY_BLEND", "1"),
                ("SCENE_SAMPLE_COUNT", SceneShaderCompiler.SampleCountDefinition(_sampleCount))), true);
        _displayBlendInitialized = true;
    }

    /// <summary>Creates one complete material/raster family with caller-selected shader frequency and fixed ownership slots.</summary>
    /// <param name="pipelines">Preallocated borrowed-handle slots published only after native creation succeeds.</param>
    /// <param name="firstSlot">First slot in the common owner, outside every other pipeline family's range.</param>
    /// <param name="vertexShader">Prepared ordinary scene vertex bytecode.</param>
    /// <param name="pixelShader">Prepared pixel-frequency or sample-frequency scene bytecode.</param>
    /// <param name="displayBlend">Binds the matching UNORM target for encoded stock shader output; Opaque is skipped.</param>
    private void CreateScenePipelineFamily(ID3D12PipelineState?[] pipelines, int firstSlot,
        ReadOnlyMemory<byte> vertexShader, ReadOnlyMemory<byte> pixelShader, bool displayBlend = false)
    {
        for (var alpha = 0; alpha <= (int)SceneAlphaMode.Subtractive; alpha++)
        {
            if (displayBlend && alpha == (int)SceneAlphaMode.Opaque)
            {
                continue;
            }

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
                            pipelines[index] = _pipelineResources!.CreateGraphics(firstSlot + index,
                                CreateDescription((SceneAlphaMode)alpha, sided != 0, winding != 0,
                                    vertexShader, pixelShader, sky != 0, wireframe != 0, _sampleCount, displayBlend));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Prepares the bounded sample-frequency transmission family before recording; ordinary materials retain pixel
    ///     frequency.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The owner is unavailable, recording is active, preparation failed before,
    ///     or native creation fails.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <remarks>
    ///     Single-sample rendering requires no extra family. A failed partial family remains owned for retirement and is
    ///     never exposed.
    /// </remarks>
    internal void PrepareTransmissionPipelines()
    {
        VerifyReady();
        if (_sampleCount == 1 || _transmissionInitialized)
        {
            return;
        }

        if (_transmissionInitializationAttempted)
        {
            throw new InvalidOperationException(
                "Native sample-frequency transmission initialization previously failed.");
        }

        _device.PrepareResourceUpdates();
        _transmissionInitializationAttempted = true;
        var packs = ShaderPackFolder.Application;
        var vertexShader = SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex);
        var pixelShader = SceneShaderCompiler.SceneBytecode(packs, "PSMain", ShaderStage.Pixel,
            ("SCENE_SAMPLE_COUNT", "4"), ("SCENE_TRANSMISSION_SAMPLES", "1"));
        CreateScenePipelineFamily(_transmissionPipelines, PipelineCount + InspectionPipelineCount + 2,
            vertexShader, pixelShader);
        _transmissionInitialized = true;
    }

    /// <summary>Prepares the sixteen admitted opaque/masked view-depth pipelines before command recording.</summary>
    /// <exception cref="InvalidOperationException">Initialization failed previously or native recording is active.</exception>
    /// <remarks>Four-sample output uses sample-frequency depth; ordinary surfaces retain their original shaders.</remarks>
    internal void PrepareViewDepthOffsetPipelines()
    {
        VerifyReady();
        if (_viewDepthInitialized)
        {
            return;
        }

        if (_viewDepthInitializationAttempted)
        {
            throw new InvalidOperationException("Native view-depth pipeline initialization previously failed.");
        }

        _device.PrepareResourceUpdates();
        _viewDepthInitializationAttempted = true;
        var packs = ShaderPackFolder.Application;
        var vertex = SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex);
        var pixel = SceneShaderCompiler.SceneBytecode(packs, "PSMain", ShaderStage.Pixel,
            ("SCENE_VIEW_DEPTH_OFFSET", "1"),
            ("SCENE_SAMPLE_COUNT", SceneShaderCompiler.SampleCountDefinition(_sampleCount)));
        var first = 2 * PipelineCount + InspectionPipelineCount + 2;
        for (var alpha = 0; alpha < 2; alpha++)
        {
            for (var sided = 0; sided < 2; sided++)
            {
                for (var winding = 0; winding < 2; winding++)
                {
                    for (var wireframe = 0; wireframe < 2; wireframe++)
                    {
                        var index = ScenePipelineVariants.GetViewDepthOffsetIndex((SceneAlphaMode)alpha,
                            sided != 0, winding != 0, wireframe != 0);
                        _viewDepthPipelines[index] = _pipelineResources!.CreateGraphics(first + index,
                            CreateDescription((SceneAlphaMode)alpha, sided != 0, winding != 0,
                                vertex, pixel, false, wireframe != 0, _sampleCount));
                    }
                }
            }
        }

        _viewDepthInitialized = true;
    }

    /// <summary>Prepares the eight single-sample ID/depth-pair variants with retained partial-failure ownership.</summary>
    /// <exception cref="InvalidOperationException">Preparation failed before or the device is recording.</exception>
    private void InitializeViewDepthInspectionPipelines()
    {
        if (_viewDepthInspectionInitializationAttempted)
        {
            throw new InvalidOperationException("Native view-depth inspection initialization previously failed.");
        }

        _device.PrepareResourceUpdates();
        _viewDepthInspectionInitializationAttempted = true;
        var packs = ShaderPackFolder.Application;
        var vertex = SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex,
            ("SCENE_VIEW_DEPTH_OFFSET", "1"));
        var pixel = SceneShaderCompiler.SceneBytecode(packs, "PSInspection", ShaderStage.Pixel,
            ("SCENE_VIEW_DEPTH_OFFSET", "1"));
        var first = 2 * PipelineCount + InspectionPipelineCount + ScenePipelineVariants.ViewDepthOffsetCount + 2;
        for (var sided = 0; sided < 2; sided++)
        {
            for (var winding = 0; winding < 2; winding++)
            {
                for (var wireframe = 0; wireframe < 2; wireframe++)
                {
                    var description = CreateDescription(SceneAlphaMode.Opaque, sided != 0, winding != 0,
                        vertex, pixel, false, wireframe != 0);
                    description.RenderTargetFormats = InspectionTargetFormats;
                    var index = (sided * 2 + winding) * 2 + wireframe;
                    _viewDepthInspectionPipelines[index] =
                        _pipelineResources!.CreateGraphics(first + index, description);
                }
            }
        }

        _viewDepthInspectionInitialized = true;
    }

    /// <summary>Gets a borrowed precreated pipeline with explicit material alpha, sidedness and known outer winding.</summary>
    /// <param name="alphaMode">Exactly Opaque, Mask, Blend, Additive or Subtractive.</param>
    /// <param name="doubleSided">Whether source material permits back-face fragments.</param>
    /// <param name="flipWinding">Known common rigid outer reflection; never inferred from an arbitrary skin joint.</param>
    /// <param name="sky">Disables depth testing and writing for the camera-centered background pass.</param>
    /// <param name="wireframe">Selects precreated triangle-edge rasterization with the same material.</param>
    /// <param name="sampleTransmission">Selects the separately prepared transmission family when four samples are active.</param>
    /// <param name="viewDepthOffset">Selects the admitted explicit test-depth family; excludes sky/transmission.</param>
    /// <param name="displayBlend">Selects the precreated stock encoded-output program and paired UNORM view format.</param>
    /// <returns>The native pipeline retained until successful owner retirement.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha mode is undefined.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Initialization is incomplete, sample transmission was not prepared, or
    ///     access is on the wrong thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal ID3D12PipelineState GetPipeline(SceneAlphaMode alphaMode, bool doubleSided, bool flipWinding,
        bool sky = false, bool wireframe = false, bool sampleTransmission = false, bool viewDepthOffset = false,
        bool displayBlend = false)
    {
        VerifyReady();
        if (displayBlend)
        {
            if (!_displayBlendInitialized || sampleTransmission || viewDepthOffset ||
                alphaMode is not (SceneAlphaMode.Mask or SceneAlphaMode.Blend or SceneAlphaMode.Additive or
                    SceneAlphaMode.Subtractive))
            {
                throw new InvalidOperationException("The requested stock display-blend pipeline is unavailable.");
            }

            return _displayBlendPipelines[
                ScenePipelineVariants.GetIndex(alphaMode, doubleSided, flipWinding, sky, wireframe)]!;
        }

        if (viewDepthOffset)
        {
            if (sky || sampleTransmission)
            {
                throw new NotSupportedException("View-depth offsets cannot cross sky or transmission passes.");
            }

            var depthIndex =
                ScenePipelineVariants.GetViewDepthOffsetIndex(alphaMode, doubleSided, flipWinding, wireframe);
            if (!_viewDepthInitialized)
            {
                throw new InvalidOperationException("View-depth pipelines must be prepared before recording.");
            }

            return _viewDepthPipelines[depthIndex]!;
        }

        var index = ScenePipelineVariants.GetIndex(alphaMode, doubleSided, flipWinding, sky, wireframe);
        if (_sampleCount == 4 && sampleTransmission)
        {
            if (!_transmissionInitialized)
            {
                throw new InvalidOperationException(
                    "The sample-frequency transmission family must be prepared before recording.");
            }

            return _transmissionPipelines[index]!;
        }

        return _pipelines[index]!;
    }

    /// <summary>Gets a depth-writing integer-ID pipeline using the same source rasterization and root layout.</summary>
    /// <param name="doubleSided">Whether the source material permits both sides.</param>
    /// <param name="flipWinding">The same known rigid reflection used by the ordinary scene draw.</param>
    /// <param name="wireframe">Whether to retain material-bearing triangle-edge rasterization.</param>
    /// <param name="viewDepthOffset">Whether inspection writes separate original and adjusted depth channels.</param>
    /// <returns>A borrowed inspection PSO retained with the containing scene's root signature.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The scene family is unavailable, lazy allocation is attempted during recording,
    ///     an earlier inspection initialization failed, or shader/native creation fails.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <remarks>
    ///     The first call creates all eight variants while the device is idle, before BeginFrame.
    ///     Later calls only select retained handles and are permitted during the existing command recording.
    /// </remarks>
    internal ID3D12PipelineState GetInspectionPipeline(bool doubleSided, bool flipWinding, bool wireframe,
        bool viewDepthOffset = false)
    {
        VerifyReady();
        if (viewDepthOffset)
        {
            if (!_viewDepthInspectionInitialized)
            {
                InitializeViewDepthInspectionPipelines();
            }
        }
        else if (!_inspectionInitialized)
        {
            InitializeInspectionPipelines();
        }

        var index = ((doubleSided ? 1 : 0) * 2 + (flipWinding ? 1 : 0)) * 2 + (wireframe ? 1 : 0);
        return viewDepthOffset ? _viewDepthInspectionPipelines[index]! : _inspectionPipelines[index]!;
    }

    /// <summary>Takes one inspection pixel entry from the pack and creates every optional variant under pre-registered ownership.</summary>
    /// <exception cref="InvalidOperationException">
    ///     Recording is active, allocation was already attempted, or native creation fails.
    /// </exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks a program.</exception>
    /// <remarks>
    ///     A failed partial family is never retried or exposed. Its handles stay owned until GPU retirement,
    ///     and the common root remains a prerequisite of both the ordinary and inspection pipeline families.
    /// </remarks>
    private void InitializeInspectionPipelines()
    {
        if (_inspectionInitializationAttempted)
        {
            throw new InvalidOperationException("Native surface-inspection pipeline initialization previously failed.");
        }

        _device.PrepareResourceUpdates();
        _inspectionInitializationAttempted = true;
        var packs = ShaderPackFolder.Application;
        var vertexShader = SceneShaderCompiler.SceneBytecode(packs, "VSMain", ShaderStage.Vertex);
        var pixelShader = SceneShaderCompiler.SceneBytecode(packs, "PSInspection", ShaderStage.Pixel);
        for (var sided = 0; sided < 2; sided++)
        for (var winding = 0; winding < 2; winding++)
        for (var wireframe = 0; wireframe < 2; wireframe++)
        {
            var description = CreateDescription(SceneAlphaMode.Opaque, sided != 0, winding != 0,
                vertexShader, pixelShader, false, wireframe != 0);
            description.RenderTargetFormats = InspectionTargetFormats;
            var index = (sided * 2 + winding) * 2 + wireframe;
            _inspectionPipelines[index] = _pipelineResources!.CreateGraphics(PipelineCount + 2 + index, description);
        }

        _inspectionInitialized = true;
    }

    /// <summary>Describes material constants, two material tables and separate resolved/sample-matched opaque-scene textures.</summary>
    /// <returns>A bounded root signature with one trilinear clamp sampler for opaque-scene sampling and mip generation.</returns>
    private static RootSignatureDescription1 CreateRootDescription()
    {
        var constants =
            new RootParameter1(new RootConstants(0, 0, SceneShaderConstants.DwordCount), ShaderVisibility.All);
        var textures = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 11, 0)), ShaderVisibility.Pixel);
        var samplers = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.Sampler, 11, 0)), ShaderVisibility.Pixel);
        var opaque = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 11)), ShaderVisibility.Pixel);
        var opaqueSamples = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 12)), ShaderVisibility.Pixel);
        var clamp = new StaticSamplerDescription(11, Filter.MinMagMipLinear,
            TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp,
            0f, 1, ComparisonFunction.Never, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.Pixel);
        return new RootSignatureDescription1(RootSignatureFlags.AllowInputAssemblerInputLayout,
            [constants, textures, samplers, opaque, opaqueSamples], [clamp]);
    }

    /// <summary>Supplies the default scene layout to the common programmable pipeline owner.</summary>
    /// <remarks>
    ///     The owner borrows the device's pipeline library, so the root signature and every pipeline an earlier scene
    ///     adoption on this device created from identical descriptions are reused, not created again.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Serialization fails or returns no signature; diagnostics are retained in
    ///     the exception.
    /// </exception>
    private void InitializeRootSignature(bool collisionLines)
    {
        _pipelineResources =
            new ShaderPipelineResources(_device.Device,
                CollisionSlot + (collisionLines ? 1 : 0), _device.PipelineLibrary);
        _pipelineResources.Initialize(new VersionedRootSignatureDescription(CreateRootDescription()));
        _rootSignature = _pipelineResources.RootSignature;
    }

    /// <summary>Creates one explicit PSO description with full-float inputs and matching color/depth sample counts.</summary>
    /// <param name="alphaMode">Controls blending and depth writes; shader constants must select the same alpha mode.</param>
    /// <param name="doubleSided">Disables back-face culling for a double-sided source material.</param>
    /// <param name="flipWinding">Reverses the initial counterclockwise screen front convention.</param>
    /// <param name="vertexShader">The pack's vertex bytecode, kept for the process, read by this synchronous native creation.</param>
    /// <param name="pixelShader">The pack's pixel bytecode, kept for the process, read by this synchronous native creation.</param>
    /// <param name="sky">Disables depth testing/writing, retaining BMT's authored-sky depth clipping policy.</param>
    /// <param name="wireframe">Uses the cached triangle-edge rasterizer without replacing material shaders.</param>
    /// <param name="sampleCount">One for inspection/downsampling, or the selected visible color/depth sample count.</param>
    /// <param name="displayBlend">Selects the paired UNORM view without changing alpha, coverage or depth policy.</param>
    /// <returns>The complete fixed-function descriptor for one bounded variant.</returns>
    private GraphicsPipelineStateDescription CreateDescription(SceneAlphaMode alphaMode, bool doubleSided,
        bool flipWinding, ReadOnlyMemory<byte> vertexShader, ReadOnlyMemory<byte> pixelShader, bool sky,
        bool wireframe = false,
        uint sampleCount = 1, bool displayBlend = false)
    {
        return new GraphicsPipelineStateDescription
        {
            RootSignature = _rootSignature,
            VertexShader = vertexShader,
            PixelShader = pixelShader,
            BlendState = SceneBlendStates.Create(alphaMode, true),
            RasterizerState = new RasterizerDescription
            {
                FillMode = wireframe ? FillMode.Wireframe : FillMode.Solid,
                // Material wireframes expose all triangle edges, including back-facing geometry.
                // The solid presentation continues to honor authored material sidedness.
                CullMode = ScenePipelineVariants.ShouldCullBackFaces(doubleSided, wireframe)
                    ? CullMode.Back
                    : CullMode.None,
                FrontCounterClockwise = !flipWinding,
                DepthClipEnable = true,
                MultisampleEnable = sampleCount > 1,
                // Single-sample lines retain Bethesda's alpha-AA policy; multisampled lines use raster coverage.
                AntialiasedLineEnable = wireframe && sampleCount == 1
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = !sky,
                DepthWriteMask = sky || alphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive or
                    SceneAlphaMode.Subtractive
                    ? DepthWriteMask.Zero
                    : DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(VertexElements),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = displayBlend ? DisplayBlendTargetFormats : _targetFormats,
            DepthStencilFormat = _depthFormat,
            SampleDescription = new SampleDescription(sampleCount, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>Describes a fullscreen triangle that filters opaque-scene color into one sRGB mip with no depth attachment.</summary>
    /// <param name="vertexShader">The vertex-ID fullscreen entry with no vertex buffer input.</param>
    /// <param name="pixelShader">The previous-mip filtering entry using t11 and the static s11 sampler.</param>
    /// <returns>A single-sample color-only triangle pipeline sharing the scene root signature.</returns>
    private GraphicsPipelineStateDescription CreateDownsampleDescription(ReadOnlyMemory<byte> vertexShader,
        ReadOnlyMemory<byte> pixelShader)
    {
        var description = CreateDescription(SceneAlphaMode.Opaque, true, false, vertexShader, pixelShader, true);
        description.InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>());
        description.DepthStencilFormat = Format.Unknown;
        return description;
    }

    /// <summary>Uses the existing root-constant layout for depth-tested or depth-independent lines.</summary>
    /// <param name="vertexShader">Compiled position-only selection vertex entry.</param>
    /// <param name="pixelShader">Compiled constant-color selection pixel entry.</param>
    /// <param name="depthTest">Whether to test the visible scene depth without writing to it.</param>
    /// <returns>A line pipeline matching the visible scene's sample count, declared color view and depth attachment formats.</returns>
    private GraphicsPipelineStateDescription CreateLineDescription(ReadOnlyMemory<byte> vertexShader,
        ReadOnlyMemory<byte> pixelShader, bool depthTest)
    {
        var description = CreateDescription(SceneAlphaMode.Blend, true, false, vertexShader, pixelShader, !depthTest,
            sampleCount: _sampleCount);
        var blend = SceneBlendStates.Create(SceneAlphaMode.Blend);
        blend.RenderTarget[0].DestinationBlendAlpha = Blend.Zero;
        description.BlendState = blend;
        var rasterizer = description.RasterizerState;
        rasterizer.AntialiasedLineEnable = _sampleCount == 1;
        description.RasterizerState = rasterizer;
        description.InputLayout = new InputLayoutDescription(
            new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset,
                0));
        description.PrimitiveTopologyType = PrimitiveTopologyType.Line;
        return description;
    }

    /// <summary>Rejects partial initialization, retirement and cross-thread use before exposing native handles.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on the wrong thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    private void VerifyReady()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The native scene pipeline family is not initialized.");
        }
    }

    /// <summary>Retires the shared pipeline owner before clearing this adapter's borrowed handle references.</summary>
    /// <exception cref="AggregateException">
    ///     Native releases failed; the entire owning prerequisite graph remains available for
    ///     retry.
    /// </exception>
    private void ReleasePipelineResources()
    {
        _pipelineResources?.Dispose();
        _pipelineResources = null;
        Array.Clear(_pipelines);
        Array.Clear(_displayBlendPipelines);
        Array.Clear(_inspectionPipelines);
        Array.Clear(_transmissionPipelines);
        Array.Clear(_viewDepthPipelines);
        Array.Clear(_viewDepthInspectionPipelines);
        _selectionPipeline = null;
        _collisionPipeline = null;
        _downsamplePipeline = null;
        _rootSignature = null;
    }
}
