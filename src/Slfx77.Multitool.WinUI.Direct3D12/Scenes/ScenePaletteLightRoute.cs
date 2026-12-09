// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws the primitives whose materials carry palette light programs, on Shared's application route contract.</summary>
/// <remarks>
///     <para>
///         Created resource-free by <see cref="ScenePaletteLightRouteFactory" /> with a plan and a CPU-built arena.
///         <see cref="Initialize" /> uploads the arena once into one committed UPLOAD-heap buffer (preflighted against
///         the 64 MiB limit, immutable afterwards), creates a one-word capture UAV, takes the program's bytecode for
///         each input layout signature from the <c>neutral</c> pack and creates every pipeline for D32 and D24S8 depth
///         at the scene's sample count, in the default color domain. Recording selects the frame's state at the
///         uncorrected eye, packs the constants (the Instance row and post level evaluated by
///         <see cref="ScenePaletteLightEvaluator" /> at the node's uncorrected origin), binds the arena as a root SRV and
///         draws the original indices.
///     </para>
///     <para>
///         Programmed materials are Opaque or Mask, so Shared never sends the split OpaqueOnly or SoftOnly passes; one is
///         refused by name. The display-space color domain is refused (phase 1 runs in the default domain, whose screen
///         backgrounds classic worlds use). <see cref="ProgramRevision" /> and <see cref="EnvironmentDigest" /> identify
///         the program for capture receipts and thumbnail recipes.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightRoute : IDirect3D12NativeSceneDrawRoute
{
    private static readonly Format[] DepthFormats =
    [
        NativeSceneDepthPolicy.TargetFormat(NativeSceneDepthFormat.D32Float),
        NativeSceneDepthPolicy.TargetFormat(NativeSceneDepthFormat.D24UnormS8)
    ];

    private readonly ScenePaletteLightGpuData? _data;
    private readonly ScenePaletteLightEvaluator? _evaluator;
    private readonly ScenePaletteLightLensEvaluation? _lens;
    private readonly ScenePaletteLightRoutePlan _plan;
    private readonly int[] _signatures;
    private ID3D12Resource? _arena;
    private ID3D12Resource? _capture;
    private bool _initialized;
    private ShaderPipelineResources? _pipelines;
    private uint _sampleCount;

    /// <summary>Retains a planned route without native allocation.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="data">The arena, or null for an empty plan.</param>
    /// <param name="lens">The borrowed control for a depth-scaled environment.</param>
    internal ScenePaletteLightRoute(ScenePaletteLightRoutePlan plan, ScenePaletteLightGpuData? data,
        IScenePaletteLightLensControl? lens)
    {
        _plan = plan;
        _data = data;
        if (plan.Environment is { } environment)
        {
            _evaluator = new ScenePaletteLightEvaluator(environment);
            if (environment.DepthScale is not null && lens is not null)
            {
                _lens = new ScenePaletteLightLensEvaluation(environment.Id, lens);
            }
        }
        _signatures = [.. plan.Signatures.Order()];
        Document = plan.Document;
        Primitives = plan.Primitives;
    }

    /// <summary>The program revision capture receipts and thumbnail recipes record.</summary>
    public static string ProgramRevision => ScenePaletteLightProgram.Revision;

    /// <summary>The environment's digest, or null for a document without programs.</summary>
    public string? EnvironmentDigest => _plan.Environment?.Digest;

    /// <inheritdoc />
    public ModelDocument Document { get; }

    /// <inheritdoc />
    public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }

    /// <summary>Evaluates this route's lens after camera normalization; a route without a control and depth scale packs zeroes.</summary>
    internal ScenePaletteLightLensState EvaluateLens(Vector3 eye, Vector3 forward, bool isPerspective) =>
        _lens?.Evaluate(eye, forward, isPerspective) ?? default;

    /// <summary>Initializes the owned palette arena, capture buffer and signature-specific native pipelines once.</summary>
    /// <param name="context">Borrowed device access valid only for the host preparation callback.</param>
    /// <param name="sampleCount">Nonzero color/depth sample count selected by the scene host.</param>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was already attempted, device access is invalid, or the
    ///     arena exceeds its budget.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample count is zero.</exception>
    /// <exception cref="ShaderPackException">
    ///     The <c>neutral</c> pack beside the executable is missing or rejected, or it lacks a program; nothing is
    ///     compiled instead.
    /// </exception>
    /// <remarks>
    ///     An empty plan needs no native resources. For a nonempty plan, native children are retained on this owner as
    ///     they are created; allocation or shader failures propagate for host-managed retirement. Once initialization
    ///     begins it cannot be retried on this owner, even after failure. This synchronous callback has no cancellation
    ///     parameter and neither submits work nor retains the invocation context.
    /// </remarks>
    /// <inheritdoc />
    public void Initialize(in Direct3D12PreparationContext context, uint sampleCount)
    {
        if (_initialized)
        {
            throw new InvalidOperationException("The palette light route initializes once.");
        }

        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        _initialized = true;
        _sampleCount = sampleCount;
        if (_data is null || _plan.IsEmpty)
        {
            return;
        }

        var device = context.Device;
        var description = ResourceDescription.Buffer((ulong)Math.Max(_data.Bytes.Length, 16));
        ScenePaletteLightGpuData.CheckBudget((long)device.GetResourceAllocationInfo(0, description).SizeInBytes);
        _arena = device.CreateCommittedResource<ID3D12Resource>(HeapProperties.UploadHeapProperties, HeapFlags.None,
            description, ResourceStates.GenericRead);
        var mapped = _arena.Map<byte>(0, _data.Bytes.Length);
        try
        {
            _data.Bytes.CopyTo(mapped);
        }
        finally
        {
            _arena.Unmap(0);
        }

        _capture = device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(256, ResourceFlags.AllowUnorderedAccess),
            ResourceStates.UnorderedAccess);
        var packs = context.ShaderPacks;
        var color = SceneShaderCompiler.PaletteLightBytecode(packs, ScenePaletteLightPipelines.ColorEntry,
            ShaderStage.Pixel, 0);
        var inspection = SceneShaderCompiler.PaletteLightBytecode(packs, ScenePaletteLightPipelines.InspectionEntry,
            ShaderStage.Pixel, 0);
        _pipelines = new ShaderPipelineResources(device,
            _signatures.Length * ScenePaletteLightPipelines.VariantsPerSignature * DepthFormats.Length,
            context.PipelineLibrary);
        _pipelines.Initialize(
            new VersionedRootSignatureDescription(ScenePaletteLightPipelines.CreateRootDescription()));
        for (var index = 0; index < _signatures.Length; index++)
        {
            var vertex = SceneShaderCompiler.PaletteLightBytecode(packs, ScenePaletteLightPipelines.VertexEntry,
                ShaderStage.Vertex, _signatures[index]);
            for (var depth = 0; depth < DepthFormats.Length; depth++)
            {
                for (var variant = 0; variant < ScenePaletteLightPipelines.VariantsPerSignature; variant++)
                {
                    var isInspection = (variant & 8) != 0;
                    var slot = Slot(index, depth, variant);
                    _pipelines.CreateGraphics(slot, ScenePaletteLightPipelines.Describe(_pipelines.RootSignature,
                        vertex, isInspection ? inspection : color, _signatures[index], isInspection, (variant & 4) != 0,
                        (variant & 2) != 0, (variant & 1) != 0, sampleCount, Format.B8G8R8A8_UNorm_SRgb,
                        DepthFormats[depth]));
                }
            }
        }
    }

    /// <summary>Records one admitted palette-lit color primitive into the borrowed command list without submitting it.</summary>
    /// <param name="context">Current source instance, sampled pose, pass and invocation-scoped native bindings.</param>
    /// <exception cref="ArgumentException">The pass is inspection or the document or sample count does not match this route.</exception>
    /// <exception cref="NotSupportedException">
    ///     A split alpha pass, nondefault color domain or unsupported depth format is
    ///     requested.
    /// </exception>
    /// <exception cref="InvalidOperationException">The route is not ready or native callback access is invalid.</exception>
    /// <remarks>
    ///     The host retains resources through GPU retirement. This callback neither waits for GPU completion nor owns
    ///     the context; a recording failure propagates instead of replaying the primitive through a stock shader.
    /// </remarks>
    /// <inheritdoc />
    public void RecordColor(in NativeSceneDrawContext context)
    {
        if (context.Pass is NativeSceneDrawPass.OpaqueOnly or NativeSceneDrawPass.SoftOnly)
        {
            throw new NotSupportedException(
                $"The palette light route draws Opaque and Mask materials only; it received the {context.Pass} pass.");
        }

        if (context.Pass == NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("Use the inspection entry for the inspection pass.", nameof(context));
        }

        if (context.ColorDomain != NativeSceneColorDomain.LinearLightSrgb)
        {
            throw new NotSupportedException("The palette light route draws in the default color domain only.");
        }

        Record(in context, false);
    }

    /// <summary>Records the admitted primitive's source identity using its posed geometry and inspection coverage.</summary>
    /// <param name="context">Borrowed inspection pass with the original instance, face restriction and geometry bindings.</param>
    /// <exception cref="ArgumentException">
    ///     The pass is not inspection, the document differs, or inspection is not
    ///     single-sampled.
    /// </exception>
    /// <exception cref="NotSupportedException">The requested depth format has no prepared pipeline.</exception>
    /// <exception cref="InvalidOperationException">The route is not ready or native callback access is invalid.</exception>
    /// <remarks>
    ///     Uses the same recording path as color with inspection enabled. Commands are recorded synchronously without
    ///     submission, presentation or resource release; the host owns completion and retirement.
    /// </remarks>
    /// <inheritdoc />
    public void RecordInspection(in NativeSceneDrawContext context)
    {
        if (context.Pass != NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("The inspection entry needs the inspection pass.", nameof(context));
        }

        Record(in context, true);
    }

    /// <summary>Releases the arena, the capture buffer and the pipelines after Shared's GPU retirement.</summary>
    public void Dispose()
    {
        _pipelines?.Dispose();
        _pipelines = null;
        _arena?.Dispose();
        _arena = null;
        _capture?.Dispose();
        _capture = null;
    }

    /// <summary>The pipeline slot of a signature, depth format and variant.</summary>
    private static int Slot(int signature, int depth, int variant)
    {
        return (signature * DepthFormats.Length + depth) * ScenePaletteLightPipelines.VariantsPerSignature + variant;
    }

    /// <summary>Records one draw.</summary>
    /// <param name="context">The callback context.</param>
    /// <param name="inspection">Whether the pass is inspection.</param>
    private void Record(in NativeSceneDrawContext context, bool inspection)
    {
        if (!_initialized || _pipelines is null || _data is null || _evaluator is null || _arena is null ||
            _capture is null)
        {
            throw new InvalidOperationException("The palette light route is not initialized.");
        }

        if (!ReferenceEquals(context.Pose.Document, Document))
        {
            throw new ArgumentException("The callback does not describe this route's document.", nameof(context));
        }

        if (context.SampleCount != (inspection ? 1u : _sampleCount))
        {
            throw new ArgumentException("The host sample count does not match the route's pipelines.",
                nameof(context));
        }

        var depth = Array.IndexOf(DepthFormats, context.DepthFormat);
        if (depth < 0)
        {
            throw new NotSupportedException($"The palette light route has no {context.DepthFormat} pipelines.");
        }

        var instance = context.Instance;
        var primitive = context.Primitive;
        var materialIndex = primitive.MaterialIndex!.Value;
        var material = Document.Materials[materialIndex];
        var program = material.Source!.PaletteLight!;
        var environment = _evaluator.Environment;
        var layout = _data.Layouts[materialIndex];
        var signature = Array.IndexOf(_signatures, layout.Signature);
        var eye = context.UncorrectedEye;
        var forward = context.UncorrectedForward;
        var length = forward.Length();
        forward = length > 0 ? forward / length : -Vector3.UnitZ;
        var lens = EvaluateLens(eye, forward, context.IsPerspective);
        var state = environment.SelectState(eye);
        ScenePaletteLightPlacement? placement = null;
        var placementFaces = ScenePaletteLightConstants.None;
        var placementLights = ScenePaletteLightConstants.None;
        if (_plan.NodePlacements[instance.NodeIndex] is { } identity)
        {
            placement = environment.FindPlacement(identity.Instance, identity.Ordinal);
            if (_data.PlacementLights.TryGetValue((identity.Instance, identity.Ordinal), out var lights))
            {
                placementLights = lights;
            }

            if (_data.PlacementFaceTables.TryGetValue(
                    (identity.Instance, identity.Ordinal, instance.MeshIndex, instance.PrimitiveIndex), out var faces))
            {
                placementFaces = faces;
            }
        }

        var instanceRow = 0;
        var instanceLevel = 0;
        uint instanceFlags = 0;
        var evaluatesInstance = program.Row.Evaluation == ScenePaletteLightEvaluation.Instance;
        var postsInstance = program.Post?.Evaluation == ScenePaletteLightEvaluation.Instance;
        if (!inspection && (evaluatesInstance || postsInstance))
        {
            var world = context.Pose.WorldMatrices.Span[instance.NodeIndex];
            var point = ScenePaletteLightPoint.ForInstance(environment, world, program.Row.InstanceOffset, eye,
                forward, placement);
            if (evaluatesInstance)
            {
                instanceRow = (int)Math.Clamp(_evaluator.RowOf(program.Row,
                    _evaluator.Light(program.Row, point, state), point, state), int.MinValue, int.MaxValue);
                instanceFlags |= ScenePaletteLightConstants.InstanceRowPresent;
            }

            if (postsInstance && _evaluator.PostLevel(program, point.ViewDepth, state) is { } level)
            {
                instanceLevel = (int)Math.Clamp(level, int.MinValue, int.MaxValue);
                instanceFlags |= ScenePaletteLightConstants.InstanceLevelPresent;
            }
        }

        var drawFlags = (inspection ? ScenePaletteLightConstants.Inspection : 0u) |
                        ((uint)context.InspectionFaces << ScenePaletteLightConstants.InspectionFacesShift) |
                        (context.IsPerspective ? ScenePaletteLightConstants.Perspective : 0u);
        var faceTable = _data.FaceTables.TryGetValue((instance.MeshIndex, instance.PrimitiveIndex), out var table)
            ? table
            : ScenePaletteLightConstants.None;
        var words = ScenePaletteLightConstants.Pack(context.ViewProjection, environment.EngineFromWorld, eye, forward,
            environment.ToEngine(eye), drawFlags, (uint)state, _data.MaterialOffsets[materialIndex], faceTable,
            placementFaces, placementLights, checked((uint)context.InstanceIndex + 1), instanceRow, instanceLevel,
            instanceFlags, 0, lens.Fade, lens.Ahead, lens.ArtFade, context.ViewportTranslation);
        var variant = (inspection ? 8 : 0) | (context.WindingClockwise ? 4 : 0) | (material.DoubleSided ? 2 : 0) |
                      (context.Wireframe ? 1 : 0);
        var commands = context.Commands;
        commands.SetGraphicsRootSignature(_pipelines.RootSignature);
        commands.SetPipelineState(_pipelines.GetPipeline(Slot(signature, depth, variant)));
        for (var index = 0; index < words.Length; index++)
        {
            commands.SetGraphicsRoot32BitConstant(ScenePaletteLightPipelines.ConstantsRootParameter, words[index],
                (uint)index);
        }

        commands.SetGraphicsRootShaderResourceView(ScenePaletteLightPipelines.ArenaRootParameter,
            _arena.GPUVirtualAddress);
        commands.SetGraphicsRootUnorderedAccessView(ScenePaletteLightPipelines.CaptureRootParameter,
            _capture.GPUVirtualAddress);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.BindGeometry();
        commands.DrawIndexedInstanced(checked((uint)primitive.Indices.Count), 1, 0, 0, 0);
    }
}
