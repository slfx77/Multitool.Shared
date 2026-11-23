// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reuses one original primitive's prepared package weights for synchronized position and normal comparisons.</summary>
/// <remarks>
///     Source vertices, original normal slots and emitted position groups retain their independent identities.
///     Preparation visits the influence buffers once; accepted queries visit all original vertices with fixed stack
///     scratch.
///     The caller retains this owner under its complete-scene storage allowance and supplies the same persistent work
///     counter used by the armature binding. This owner borrows immutable buffers and retains at most 512 additional
///     bytes, including one rejected-vertex scheduling hint; it never stores palettes, windows or accepted evidence.
///     Bounded queries try that original vertex first and recompute every visited result against their current owners.
///     Whole-scene selection and covering all clips remain caller obligations.
/// </remarks>
internal sealed class BlendNativeSkinGeometry
{
    private const string NonfiniteBoundsMessage =
        "Native primitive geometry has no finite complete displacement or normal bound.";

    /// <summary>Additional constant-size owner storage for complete-scene retained-memory accounting.</summary>
    internal const long RetainedBytes = 512;

    private readonly BlendArmatureSceneBinding _binding;
    private readonly Action<int>? _chargeWork;
    private readonly int _node;
    private readonly ScenePrimitive _primitive;
    private readonly int _primitiveIndex;
    private readonly BlendNativeSkinWeights _weights;
    private int _rejectedVertex = -1;

    /// <summary>Retains validated original identities and immutable prepared group inputs without copying geometry.</summary>
    private BlendNativeSkinGeometry(BlendArmatureSceneBinding binding, ScenePrimitive primitive,
        BlendNativeSkinWeights weights, int node, int primitiveIndex, Action<int>? chargeWork)
    {
        _binding = binding;
        _primitive = primitive;
        _weights = weights;
        _node = node;
        _primitiveIndex = primitiveIndex;
        _chargeWork = chargeWork;
    }

    /// <summary>Validates original placement and actual package lanes before preparing reusable stored groups.</summary>
    /// <param name="binding">Exact source/layout and native measured static armature owner.</param>
    /// <param name="nodeIndex">Original mesh placement bound to this armature.</param>
    /// <param name="primitiveIndex">Original primitive index within the placement's mesh.</param>
    /// <param name="lanes">The original and emitted influence buffers selected by package lane lowering.</param>
    /// <param name="token">Cancels validation and weight preparation before publication.</param>
    /// <param name="chargeWork">The existing complete-export work owner, charged before proportional traversal.</param>
    /// <returns>A source-bound query owner with immutable geometry inputs; no geometry error is accepted during preparation.</returns>
    /// <exception cref="ArgumentException">The placement or lane buffers belong to another original source.</exception>
    /// <exception cref="NotSupportedException">The primitive requires unsupported morph, point-remapping or normal behavior.</exception>
    internal static BlendNativeSkinGeometry Prepare(BlendArmatureSceneBinding binding, int nodeIndex,
        int primitiveIndex, BlendSkinPrimitiveLanes lanes, CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(lanes);
        token.ThrowIfCancellationRequested();
        var source = binding.Layout.Source;
        if ((uint)nodeIndex >= (uint)source.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        var node = source.Nodes[nodeIndex];
        if (node.SkinIndex != binding.StaticBounds.SkinIndex || node.MeshIndex is not { } mesh)
        {
            throw new ArgumentException("The original placement must use this prepared skin.", nameof(nodeIndex));
        }

        var primitives = source.Meshes[mesh].Primitives;
        if ((uint)primitiveIndex >= (uint)primitives.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(primitiveIndex));
        }

        var primitive = primitives[primitiveIndex];
        if (!ReferenceEquals(primitive.SkinInfluences, lanes.Source))
        {
            throw new ArgumentException("Geometry comparison requires the original primitive's exact source lanes.",
                nameof(lanes));
        }

        if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.MorphTargets.Count != 0 ||
            primitive.PointIndices is not null)
        {
            throw new NotSupportedException(
                "Native skin geometry comparison requires original Vertex normals and unchanged positions without morphs or point remapping.");
        }

        var weights = BlendNativeSkinWeights.Prepare(lanes.Source, lanes.Emitted, primitive.Vertices.Count,
            binding.StaticBounds.JointNodeIndices.Count, token, chargeWork);
        token.ThrowIfCancellationRequested();
        return new BlendNativeSkinGeometry(binding, primitive, weights, nodeIndex, primitiveIndex, chargeWork);
    }

    /// <summary>Measures all original vertices against actual position groups and original-slot native normal transport.</summary>
    /// <param name="window">The current original source and destination hierarchy interval.</param>
    /// <param name="palette">The palette prepared by this binding for exactly that window.</param>
    /// <param name="token">Cancels admission and every vertex before any result is returned.</param>
    /// <returns>Complete primitive maxima, which may exceed admission limits and require subdivision or refusal.</returns>
    /// <exception cref="ArgumentException">The palette belongs to another binding or window.</exception>
    /// <exception cref="NotSupportedException">A stored execution or comparison has no finite supported bound.</exception>
    /// <exception cref="ArithmeticException">Original source execution cannot be enclosed as defined finite values.</exception>
    internal BlendNativeSkinGeometryWindow Enclose(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, CancellationToken token)
    {
        return EncloseCore(window, palette, null, double.PositiveInfinity, double.PositiveInfinity, out _, token)!;
    }

    /// <summary>Measures every vertex and normal, tightening positions only when their coarse bound exceeds the allowance.</summary>
    /// <remarks>
    ///     All excessive positions retain the original full contraction and maximum context. Unlike a bounded
    ///     rejection query, this complete query also measures every later vertex when a position or normal fails.
    /// </remarks>
    internal BlendNativeSkinGeometryWindow EncloseForAdmission(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, double positionLimit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(positionLimit) || positionLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(positionLimit));
        }

        return EncloseCore(window, palette, positionLimit, double.PositiveInfinity, double.PositiveInfinity, out _,
            token)!;
    }

    /// <summary>Visits the preferred vertex first, then every other vertex in source order.</summary>
    /// <param name="visit">Zero-based visit in the primitive.</param>
    /// <param name="preferredVertex">A valid original vertex index or -1 for source order.</param>
    /// <returns>The original vertex index for this visit.</returns>
    internal static int VertexAtVisit(int visit, int preferredVertex)
    {
        if (visit > preferredVertex)
        {
            return visit;
        }
        return visit == 0 ? preferredVertex : visit - 1;
    }

    /// <summary>Tries the last rejected original vertex first; accepted results still cover every original vertex.</summary>
    /// <param name="window">The current original source and destination hierarchy interval.</param>
    /// <param name="palette">The palette prepared by this binding for exactly that window.</param>
    /// <param name="positionLimit">Finite nonnegative output-position allowance.</param>
    /// <param name="angleLimit">Finite normal-direction allowance from zero through 180 degrees.</param>
    /// <param name="token">Cancels admission and every vertex before any result is returned.</param>
    /// <returns>Complete primitive maxima within both limits, or null with no partial evidence on rejection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An allowance is outside its finite domain.</exception>
    internal BlendNativeSkinGeometryWindow? EncloseWithinBounds(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, double positionLimit, double angleLimit, CancellationToken token)
    {
        return EncloseWithinBounds(window, palette, positionLimit, angleLimit, out _, token);
    }

    /// <summary>
    ///     Retains the measured refusal's operands and vertex index while preserving bounded traversal and null
    ///     rejection.
    /// </summary>
    /// <param name="window">The exact source/destination window.</param>
    /// <param name="palette">Its prepared palette.</param>
    /// <param name="positionLimit">The unchanged position allowance.</param>
    /// <param name="angleLimit">The unchanged normal allowance.</param>
    /// <param name="rejection">Already measured finite refusal, or null on acceptance; never complete primitive evidence.</param>
    /// <param name="token">Cancels the same query work before publication.</param>
    /// <returns>Complete accepted maxima or null.</returns>
    internal BlendNativeSkinGeometryWindow? EncloseWithinBounds(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, double positionLimit, double angleLimit,
        out BlendNativeGeometryRejection? rejection, CancellationToken token)
    {
        rejection = null;
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(positionLimit) || positionLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(positionLimit));
        }

        if (!double.IsFinite(angleLimit) || angleLimit < 0 || angleLimit > 180)
        {
            throw new ArgumentOutOfRangeException(nameof(angleLimit));
        }

        return EncloseCore(window, palette, positionLimit, positionLimit, angleLimit, out rejection, token);
    }

    /// <summary>Shares exact ownership, arithmetic and work accounting between complete and bounded queries.</summary>
    private BlendNativeSkinGeometryWindow? EncloseCore(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, double? contractionLimit, double positionLimit, double angleLimit,
        out BlendNativeGeometryRejection? rejection, CancellationToken token)
    {
        rejection = null;
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        palette.RequireWindow(_binding, window);
        var position = 0d;
        var angle = 0d;
        var length = 0d;
        var zero = 0;
        BlendNativePositionDiagnostic? positionDiagnostic = null;
        Span<B> differences = stackalloc B[3];
        // Complete queries keep their original order. The atomic snapshot is only a scheduling hint:
        // it remains harmless across windows and revisions because no numerical evidence is reused.
        var preferredVertex = double.IsFinite(positionLimit) ? Volatile.Read(ref _rejectedVertex) : -1;
        if ((uint)preferredVertex >= (uint)_primitive.Vertices.Count)
        {
            preferredVertex = -1;
        }

        for (var visit = 0; visit < _primitive.Vertices.Count; visit++)
        {
            token.ThrowIfCancellationRequested();
            _chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            var vertex = VertexAtVisit(visit, preferredVertex);

            var point = _primitive.Vertices[vertex].Position;
            BlendNativePositionDiagnostic diagnostic;
            var vertexPosition = contractionLimit is { } limit
                ? BlendNativeSkinPositionBounds.EncloseForAdmission(_weights, vertex, point, point,
                    window.SourcePose.SkinMatrices[_binding.StaticBounds.SkinIndex], palette,
                    window.Output.IdealSourceTransform, _binding.MeshWorld, differences, limit, out diagnostic, token,
                    window.SourcePose, _binding.StaticBounds.SkinIndex, _chargeWork)
                : BlendNativeSkinPositionBounds.Enclose(_weights, vertex, point, point,
                    window.SourcePose.SkinMatrices[_binding.StaticBounds.SkinIndex], palette,
                    window.Output.IdealSourceTransform, _binding.MeshWorld, differences, out diagnostic, token,
                    window.SourcePose, _binding.StaticBounds.SkinIndex, _chargeWork);
            if (!double.IsFinite(vertexPosition))
            {
                throw new NotSupportedException(NonfiniteBoundsMessage);
            }

            token.ThrowIfCancellationRequested();
            if (vertexPosition > positionLimit)
            {
                Volatile.Write(ref _rejectedVertex, vertex);
                rejection = new BlendNativeGeometryRejection(false, vertexPosition, positionLimit, diagnostic);
                return null;
            }

            if (positionDiagnostic is not { } maximum || vertexPosition > position ||
                (vertexPosition.Equals(position) && vertex < maximum.Vertex))
            {
                positionDiagnostic = diagnostic;
            }

            position = Math.Max(position, vertexPosition);
            var normal = _binding.EncloseNormal(window, palette, _node, _primitiveIndex, vertex, token);
            var vertexLength = (normal.SourceDocumentLength - B.Exact(1)).Magnitude();
            if (!double.IsFinite(normal.MaximumErrorDegrees) || !double.IsFinite(vertexLength))
            {
                throw new NotSupportedException(NonfiniteBoundsMessage);
            }

            token.ThrowIfCancellationRequested();
            if (normal.MaximumErrorDegrees > angleLimit)
            {
                Volatile.Write(ref _rejectedVertex, vertex);
                rejection = new BlendNativeGeometryRejection(true, normal.MaximumErrorDegrees, angleLimit, diagnostic);
                return null;
            }

            angle = Math.Max(angle, normal.MaximumErrorDegrees);
            length = Math.Max(length, vertexLength);
            if (normal.BothZero)
            {
                zero++;
            }
        }

        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(position) || !double.IsFinite(angle) || !double.IsFinite(length))
        {
            throw new NotSupportedException(NonfiniteBoundsMessage);
        }

        return new BlendNativeSkinGeometryWindow(_primitive.Vertices.Count, position, angle, length, zero)
        {
            PositionDiagnostic = positionDiagnostic
        };
    }
}
