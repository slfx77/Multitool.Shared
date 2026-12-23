// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws the primitives of a document whose materials carry PS1 GPU programs, on Shared's route contract.</summary>
/// <remarks>
///     <para>
///         Created resource-free by <see cref="ScenePs1GpuRouteFactory" /> with a plan. <see cref="Initialize" /> uploads
///         an ordered document's records once (<see cref="ScenePs1GpuOrderingRecords" />), takes the program's bytecode
///         from the <c>neutral</c> pack and creates the pipelines of <see cref="ScenePs1GpuPipelines" />: for D32 and
///         D24S8 depth, or D32 alone for an ordered document (a D24 target cannot hold the keys), with a sky layer when a
///         sky node places a mesh, and blend pipelines only for the rates the programs use. The colour target is the
///         display-space UNORM target when the programs are display-encoded (the scene declares
///         <see cref="NativeSceneColorDomain.DisplaySrgbOpaque" />, <see cref="ColorDomain" />), otherwise Shared's sRGB
///         target.
///     </para>
///     <para>
///         Recording draws Shared's posed vertices unchanged (rigid and skinned alike) with the context's
///         view-projection, which for a sky node is Shared's sky projection; Shared draws sky instances before the world.
///         A sky node without ordering draws without depth, as the engine draws a background first; with ordering every
///         face writes its key (the placing node's world matrix, the uncorrected eye and forward axis, the primitive's
///         first record and the node's sky flag are the draw's constants) and a strict test paints faces in the
///         console's order, the sky included. The inspection pass writes the original identities with the projected
///         depth and, for an ordered document, the key as the tested depth. Ported from owned NeversoftMultitool code
///         (PsxV6StaticSceneRoute, PsxOrderingDraw).
///     </para>
///     <para>
///         The engine's per-frame corner work (colour pulses, wibbles, sprite corners) stays in the application and
///         arrives through its <see cref="INativeScenePs1CornerSource" />: a primitive the source touches draws through
///         the corner family of pipelines, whose vertex stage takes each replaced channel from the corner stream
///         (<see cref="ScenePs1CornerStreams" />, enlisted in each recording that draws one), and a placement the source
///         leaves out is not drawn. Only touched placements are restaged (<see cref="CornerStatistics" />). The
///         inspection fill (O8) is an option that is off by default (<see cref="ScenePs1GpuRouteOptions.InspectionFill" />).
///     </para>
///     <para>
///         A document of <see cref="ScenePs1GpuSurfaceKind.Display" /> programs takes the display program's entries
///         (ScenePs1GpuDisplay.hlsl) over the same root signature, pipeline state and corner streams, as
///         NeversoftMultitool's PsxV6StaticSceneRoute draws a v6 surface: COLOR_0 (or the corner colour) to display
///         values per corner, perspective-correct interpolation, the texel through the material's own sampler, Shared's
///         sRGB target, one draw per primitive.
///     </para>
/// </remarks>
public sealed class ScenePs1GpuRoute : IDirect3D12NativeSceneDrawRoute
{
    private static readonly Format[] UnorderedDepthFormats =
    [
        NativeSceneDepthPolicy.TargetFormat(NativeSceneDepthFormat.D32Float),
        NativeSceneDepthPolicy.TargetFormat(NativeSceneDepthFormat.D24UnormS8)
    ];

    private static readonly Format[] OrderedDepthFormats =
        [NativeSceneDepthPolicy.TargetFormat(NativeSceneDepthFormat.D32Float)];

    private readonly Format[] _depthFormats;
    private readonly ScenePs1GpuRoutePlan _plan;
    private ScenePs1CornerStreams? _corners;
    private bool _initialized;
    private ShaderPipelineResources? _pipelines;
    private ID3D12Resource? _records;
    private uint _sampleCount;
    private long _viewerRecording;
    private uint _viewerFlags;

    /// <summary>Retains a planned route without native allocation.</summary>
    /// <param name="plan">The plan.</param>
    internal ScenePs1GpuRoute(ScenePs1GpuRoutePlan plan)
    {
        _plan = plan;
        _depthFormats = plan.Ordering is null ? UnorderedDepthFormats : OrderedDepthFormats;
        Document = plan.Document;
        Primitives = plan.Primitives;
    }

    /// <inheritdoc />
    public ModelDocument Document { get; }

    /// <inheritdoc />
    public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }

    /// <summary>The colour domain the scene input must declare: display-space when the programs are display-encoded.</summary>
    public NativeSceneColorDomain ColorDomain => _plan.ColorDomain;

    /// <summary>Whether the document's primitives carry PS1 ordering, so faces paint in the console's order.</summary>
    public bool IsOrdered => _plan.Ordering is not null;

    /// <summary>What the corner streams have restaged: only placements of primitives the corner source touches.</summary>
    public ScenePs1CornerStatistics CornerStatistics => _corners?.Statistics ?? default;

    /// <summary>The colour target's view format.</summary>
    private Format ColorFormat => NativeSceneColorPolicy.TargetFormat(_plan.ColorDomain);

    /// <summary>The pipelines of one family: each layer's variants.</summary>
    private int PipelinesPerFamily => (_plan.HasSky ? 2 : 1) * ScenePs1GpuPipelines.VariantsPerLayer;

    /// <summary>The pipelines of one depth format: the stock family, then the corner family when a source touches a primitive.</summary>
    private int PipelinesPerDepth => (_plan.Corners is null ? 1 : 2) * PipelinesPerFamily;

    /// <summary>Uploads the records and creates the pipelines once.</summary>
    /// <param name="context">Borrowed device access valid only for the host preparation callback.</param>
    /// <param name="sampleCount">Nonzero colour/depth sample count selected by the scene host.</param>
    /// <exception cref="InvalidOperationException">Initialization was already attempted.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample count is zero.</exception>
    /// <exception cref="NotSupportedException">The records exceed their budget.</exception>
    /// <exception cref="ShaderPackException">
    ///     The <c>neutral</c> pack beside the executable is missing or rejected, or it lacks a program; nothing is
    ///     compiled instead.
    /// </exception>
    /// <remarks>
    ///     An empty plan needs no native resources. Native children are retained on this owner as they are created, so a
    ///     partial failure stays reachable for <see cref="Dispose" />; initialization is not retried.
    /// </remarks>
    /// <inheritdoc />
    public void Initialize(in Direct3D12PreparationContext context, uint sampleCount)
    {
        if (_initialized)
        {
            throw new InvalidOperationException("The PS1 GPU route initializes once.");
        }

        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        _initialized = true;
        _sampleCount = sampleCount;
        if (_plan.IsEmpty)
        {
            return;
        }

        var device = context.Device;
        var ordering = _plan.Ordering is not null;
        _records = _plan.Ordering?.Upload(device);
        var packs = context.ShaderPacks;
        // The plan's kind chooses the program and its entries (ScenePs1GpuEntries, which the WARP harness shares); a
        // Display document is never ordered.
        var kind = _plan.Kind;
        var display = kind == ScenePs1GpuSurfaceKind.Display;
        var entries = ScenePs1GpuEntries.For(kind);
        var vertex = ScenePs1GpuEntries.Bytecode(packs, kind, entries.Vertex, ShaderStage.Vertex, false);
        var color = ScenePs1GpuEntries.Bytecode(packs, kind, entries.Color, ShaderStage.Pixel, ordering);
        var inspection = ScenePs1GpuEntries.Bytecode(packs, kind, entries.Inspection, ShaderStage.Pixel, ordering);
        // A primitive a corner source touches draws through the corner family: the same pixel programs behind the
        // vertex stage that reads the corner stream.
        var corner = _plan.Corners is null
            ? ReadOnlyMemory<byte>.Empty
            : ScenePs1GpuEntries.Bytecode(packs, kind, entries.CornerVertex, ShaderStage.Vertex, false);
        if (_plan.Corners is { } source)
        {
            _corners = new ScenePs1CornerStreams(device, Document, source, _plan.CornerTargets,
                NativeFrameRecorder.FramesInFlight);
        }

        _pipelines = new ShaderPipelineResources(device, _depthFormats.Length * PipelinesPerDepth,
            context.PipelineLibrary);
        _pipelines.Initialize(
            new VersionedRootSignatureDescription(ScenePs1GpuPipelines.CreateRootDescription(ordering)));
        var families = _plan.Corners is null ? 1 : 2;
        for (var depth = 0; depth < _depthFormats.Length; depth++)
        {
            for (var family = 0; family < families; family++)
            {
                for (var layer = 0; layer < (_plan.HasSky ? 2 : 1); layer++)
                {
                    for (var variant = 0; variant < ScenePs1GpuPipelines.VariantsPerLayer; variant++)
                    {
                        if (ScenePs1GpuPipelines.RateOf(variant) is { } rate && !_plan.BlendRates.Contains(rate))
                        {
                            continue;
                        }

                        _pipelines.CreateGraphics(Slot(depth, family, layer, variant),
                            ScenePs1GpuPipelines.Describe(_pipelines.RootSignature, family == 0 ? vertex : corner,
                                ScenePs1GpuPipelines.IsInspection(variant) ? inspection : color, variant, ordering,
                                layer != 0, sampleCount, ColorFormat, _depthFormats[depth], family != 0, display));
                    }
                }
            }
        }
    }

    /// <summary>Records one primitive's colour draws into the borrowed command list without submitting them.</summary>
    /// <param name="context">Current source instance, sampled pose, pass and invocation-scoped native bindings.</param>
    /// <exception cref="ArgumentException">The pass is inspection, or the document or sample count does not match.</exception>
    /// <exception cref="NotSupportedException">
    ///     A split pass, another colour domain than the programs' or a depth format without pipelines is requested.
    /// </exception>
    /// <exception cref="InvalidOperationException">The route is not initialized.</exception>
    /// <inheritdoc />
    public void RecordColor(in NativeSceneDrawContext context)
    {
        if (context.Pass is NativeSceneDrawPass.OpaqueOnly or NativeSceneDrawPass.SoftOnly)
        {
            throw new NotSupportedException(
                $"The PS1 GPU route draws Opaque and Mask primitives whole; it received the {context.Pass} pass.");
        }

        if (context.Pass == NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("Use the inspection entry for the inspection pass.", nameof(context));
        }

        if (context.ColorDomain != _plan.ColorDomain)
        {
            throw new NotSupportedException(
                $"The PS1 GPU programs draw in the {_plan.ColorDomain} colour domain; the scene declares {context.ColorDomain}.");
        }

        Record(in context, false);
    }

    /// <summary>Records the primitive's original identities with the colour draw's posed geometry and coverage.</summary>
    /// <param name="context">Borrowed inspection pass with the original instance, face restriction and geometry bindings.</param>
    /// <exception cref="ArgumentException">The pass is not inspection, the document differs, or inspection is not single-sampled.</exception>
    /// <exception cref="NotSupportedException">The depth format has no pipelines.</exception>
    /// <exception cref="InvalidOperationException">The route is not initialized.</exception>
    /// <inheritdoc />
    public void RecordInspection(in NativeSceneDrawContext context)
    {
        if (context.Pass != NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("The inspection entry needs the inspection pass.", nameof(context));
        }

        Record(in context, true);
    }

    /// <summary>Releases the records and the pipelines after Shared's GPU retirement.</summary>
    public void Dispose()
    {
        _pipelines?.Dispose();
        _pipelines = null;
        _records?.Dispose();
        _records = null;
        // Kept after disposal so CornerStatistics stays readable; a repeated disposal is harmless.
        _corners?.Dispose();
    }

    /// <summary>The pipeline slot of a depth format, family (0 stock, 1 corner), layer and variant.</summary>
    private int Slot(int depth, int family, int layer, int variant)
    {
        return depth * PipelinesPerDepth + family * PipelinesPerFamily +
               layer * ScenePs1GpuPipelines.VariantsPerLayer + variant;
    }

    /// <summary>Records the draws of one primitive.</summary>
    /// <param name="context">The callback context.</param>
    /// <param name="inspection">Whether the pass is inspection.</param>
    private void Record(in NativeSceneDrawContext context, bool inspection)
    {
        if (!_initialized || _pipelines is null)
        {
            throw new InvalidOperationException("The PS1 GPU route is not initialized.");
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

        var depth = Array.IndexOf(_depthFormats, context.DepthFormat);
        if (depth < 0)
        {
            throw new NotSupportedException(_plan.Ordering is null
                ? $"The PS1 GPU route has no {context.DepthFormat} pipelines."
                : $"The ordered PS1 GPU route draws on D32 depth only; {context.DepthFormat} cannot hold the ordering keys.");
        }

        var instance = context.Instance;
        var primitive = context.Primitive;
        var material = Document.Materials[primitive.MaterialIndex!.Value];
        var program = material.Source!.Ps1Gpu!;
        var sky = _plan.SkyNodes[instance.NodeIndex];
        // A primitive the corner source touches binds what the source wrote for this placement and view; the source
        // may leave the placement out of the frame.
        ScenePs1CornerChannels? channels = null;
        var cornerView = default(VertexBufferView);
        if (_corners is { } corners && corners.ChannelsOf(instance.MeshIndex, instance.PrimitiveIndex) is { } replaced)
        {
            if (!corners.IsFrameOpen)
            {
                var frame = context.Frame;
                frame.Enlist(corners);
                corners.BeginFrame(frame.FrameSlotIndex);
            }

            // The source borrows the host's pose, so a skinned or morphed placement reads what Shared posed.
            var placement = new ScenePs1CornerPlacement(context.InstanceIndex, instance.NodeIndex,
                instance.MeshIndex, instance.PrimitiveIndex, context.Pose, context.Pose.PresentationTimeSeconds,
                context.Pose.WorldMatrices.Span[instance.NodeIndex], context.ViewProjection, context.IsPerspective,
                context.ViewDirection, context.Framing);
            if (corners.Stage(in placement) is not { } staged)
            {
                return;
            }

            channels = replaced;
            cornerView = staged;
        }

        // A UI change between primitives must not split a scene between two looks.
        if (_plan.ViewerSettings is { } viewer)
        {
            var recording = context.Frame.RecordingId;
            if (recording != _viewerRecording)
            {
                _viewerFlags = viewer.Flags;
                _viewerRecording = recording;
            }
        }

        Span<ScenePs1GpuDrawStep> steps = stackalloc ScenePs1GpuDrawStep[ScenePs1GpuDrawStep.MaximumSteps];
        var count = ScenePs1GpuDrawStep.Plan(material, program, inspection, context.WindingClockwise,
            context.Wireframe, steps, _viewerFlags);
        Span<uint> words = stackalloc uint[ScenePs1GpuConstants.Count];
        words.Clear();
        ScenePs1GpuConstants.WriteDraw(words, context.ViewProjection, checked((uint)context.InstanceIndex + 1),
            (uint)context.InspectionFaces, material.AlphaCutoff);
        ScenePs1GpuConstants.WriteCorners(words, channels ?? ScenePs1CornerChannels.None);
        // O8: the inspection fill joins the colour pass's surface flags only.
        var fill = _plan.InspectionFill && !inspection ? ScenePs1GpuConstants.InspectionFill : 0u;
        if (fill != 0)
        {
            ScenePs1GpuConstants.WriteFill(words, context.ViewDirection);
        }

        var commands = context.Commands;
        commands.SetGraphicsRootSignature(_pipelines.RootSignature);
        if (_plan.Ordering is { } ordering)
        {
            var first = ordering.FirstRecord(instance.MeshIndex, instance.PrimitiveIndex) ??
                        throw new InvalidOperationException(
                            $"Mesh {instance.MeshIndex} primitive {instance.PrimitiveIndex} has no PS1 ordering records.");
            ScenePs1GpuConstants.WriteOrdering(words, ordering.Rule,
                context.Pose.WorldMatrices.Span[instance.NodeIndex], context.UncorrectedEye,
                context.UncorrectedForward, first, sky);
            commands.SetGraphicsRootShaderResourceView(ScenePs1GpuPipelines.RecordsRootParameter,
                _records!.GPUVirtualAddress);
        }

        context.BindBaseColorLevelZeroAndSampler(ScenePs1GpuPipelines.TextureRootParameter,
            ScenePs1GpuPipelines.SamplerRootParameter);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.BindGeometry();
        if (channels is not null)
        {
            commands.IASetVertexBuffers(ScenePs1GpuPipelines.CornerSlot, cornerView);
        }

        var indexCount = checked((uint)primitive.Indices.Count);
        ScenePs1GpuConstants.WriteSurface(words, steps[0].SurfaceFlags | fill);
        for (var index = 0; index < words.Length; index++)
        {
            commands.SetGraphicsRoot32BitConstant(ScenePs1GpuPipelines.ConstantsRootParameter, words[index],
                (uint)index);
        }

        for (var step = 0; step < count; step++)
        {
            if (step != 0)
            {
                // Only the surface flags change between the solid and the blended draw.
                commands.SetGraphicsRoot32BitConstant(ScenePs1GpuPipelines.ConstantsRootParameter,
                    steps[step].SurfaceFlags | fill, ScenePs1GpuConstants.SurfaceFlagsWord);
            }

            commands.SetPipelineState(_pipelines.GetPipeline(Slot(depth, channels is null ? 0 : 1, sky ? 1 : 0,
                steps[step].Variant)));
            commands.DrawIndexedInstanced(indexCount, 1, 0, 0, 0);
        }
    }
}
