// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns only completed maxima and borrowed immutable evidence for one bounded static measurement.</summary>
/// <param name="plan">The original raw source, output options and retained draw identities.</param>
/// <param name="derived">Final ordinary geometry with placement-specific mesh and compacted skin bindings.</param>
/// <param name="pose">One completed source rest publication retained throughout measurement.</param>
/// <param name="hierarchy">Complete selected destination evidence keyed by original node identity against published source worlds.</param>
/// <param name="output">The identical ideal-source and actual-destination output context.</param>
internal sealed class ModelGltfGranny2StaticMeasurement(ModelGlbPlan plan, ModelDocument derived, ScenePoseWorkspace pose,
    IReadOnlyDictionary<int, SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output)
{
    private double _position;
    private double _normal;
    private double _length;

    /// <summary>Visits every kept primitive in one original placement with its single shared palette phase.</summary>
    internal void VisitNode(int node, SceneSkinPositionPalette? palette, Matrix4x4[] stored,
        ModelGltfSkinInfluenceCache? cache, CancellationToken token)
    {
        var mesh = plan.Document.Nodes[node].MeshIndex!.Value;
        var prepared = derived.Meshes[derived.Nodes[node].MeshIndex!.Value];
        for (var ordinal = 0; ordinal < prepared.Primitives.Count; ordinal++)
        {
            token.ThrowIfCancellationRequested();
            var source = plan.Document.Meshes[mesh].Primitives[plan.Draw.KeptPrimitiveIndices[mesh][ordinal]];
            VisitPrimitive(node, source, prepared.Primitives[ordinal], palette, stored, cache, token);
        }
    }

    /// <summary>Checks actual prepared positions, normals and ordered slots before certifying each complete vertex.</summary>
    private void VisitPrimitive(int node, ScenePrimitive source, ScenePrimitive written, SceneSkinPositionPalette? palette,
        Matrix4x4[] stored, ModelGltfSkinInfluenceCache? cache, CancellationToken token)
    {
        if (source.Vertices.Count != written.Vertices.Count || written.MorphTargets.Count != 0 || written.Tangents is not null ||
            written.NormalMode != SceneNormalMode.Vertex)
            throw new NotSupportedException("Static Granny 2 final geometry changed its vertex or direction domain.");
        var skin = source.SkinInfluences;
        var target = written.SkinInfluences;
        var stride = skin?.InfluencesPerVertex ?? 0;
        if ((skin is null) != (target is null) || target is not null &&
            (target.InfluencesPerVertex != stride || target.Weights.Count != skin!.Weights.Count ||
             target.JointIndices.Count != skin.JointIndices.Count || target.Granny2FourWeightBytes is not null))
            throw new NotSupportedException("Static Granny 2 final geometry changed its influence slots.");
        var indices = new int[stride];
        var originalWeights = new float[stride];
        var writtenWeights = new float[stride];
        var raw = skin?.Granny2FourWeightBytes;
        var bytes = new byte[4];
        var positive = new HashSet<int>();
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            token.ThrowIfCancellationRequested();
            var original = source.Vertices[vertex];
            var prepared = written.Vertices[vertex];
            if (!SameVector(original.Position, prepared.Position) || original.Normal == Vector3.Zero || prepared.Normal == Vector3.Zero)
                throw new NotSupportedException("Static Granny 2 evidence requires unchanged positions and existing nonzero authored/written normals.");
            if (skin is null)
            {
                var point = Vector3.Transform(original.Position, pose.WorldMatrices.Span[node]);
                var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy[node], original.Position, output, token);
                _position = Math.Max(_position, StoredPointDifference(point, proof, output));
                RequireWrittenNormal(original.Normal, prepared.Normal);
                _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(hierarchy[node], source, vertex, output, token));
            }
            else
            {
                positive.Clear();
                for (var slot = 0; slot < stride; slot++)
                {
                    if ((slot & 1023) == 0) token.ThrowIfCancellationRequested();
                    var offset = vertex * stride + slot;
                    indices[slot] = skin.JointIndices[offset];
                    originalWeights[slot] = skin.Weights[offset];
                    writtenWeights[slot] = target!.Weights[offset];
                    if (indices[slot] != target.JointIndices[offset] ||
                        originalWeights[slot] > 0 && (!(writtenWeights[slot] > 0) || !positive.Add(indices[slot])))
                        throw new NotSupportedException("Static Granny 2 output changed a joint slot or lost/merged a positive contribution.");
                }
                if (raw is not null)
                {
                    if (stride != 4) throw new NotSupportedException("Raw Granny 2 source evidence requires exactly four ordered slots.");
                    for (var slot = 0; slot < 4; slot++) bytes[slot] = raw[vertex * 4 + slot];
                    var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(palette!, indices, bytes, writtenWeights, original.Position, token);
                    _position = Math.Max(_position, proof.MaximumEuclideanDisplacement);
                    var actual = SceneGranny2SkinMath.TransformDirection(original.Normal, indices, bytes, stored, token);
                    // Both spans intentionally describe the destination-only reference. The actual raw source
                    // normal is independent evidence; decoded raw weight amplitude is not a target map error.
                    var map = cache!.GetOrPrepare(indices, writtenWeights, writtenWeights, token).LinearMap;
                    var normal = SceneDirectionTransportCertificate.EncloseStoredNormal(actual, map.Reference,
                        map.DestinationErrors, prepared.Normal, output, cancellationToken: token);
                    _normal = Math.Max(_normal, normal.MaximumErrorDegrees);
                    _length = Math.Max(_length, (normal.SourceDocumentLength - Bound.Exact(1)).Magnitude());
                }
                else
                {
                    var influences = cache!.GetOrPrepare(indices, originalWeights, writtenWeights, token);
                    var proof = SceneSkinPositionCertificate.Enclose(influences, original.Position, token);
                    _position = Math.Max(_position, proof.MaximumEuclideanDisplacement);
                    RequireWrittenNormal(original.Normal, prepared.Normal);
                    _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(proof.LinearMap, source, vertex, output, token));
                }
            }
            Require(_position, .0005 * plan.Options.Scale, "output-position displacement");
            Require(_normal, ModelGltfHierarchyDirections.MaximumDegrees, "normal direction (degrees)");
            if (!double.IsFinite(_length)) throw new NotSupportedException("Static Granny 2 source normal length has no finite bound.");
        }
    }

    /// <summary>Publishes three independent completed rows without claiming that bounded angles preserve raw lighting amplitude.</summary>
    internal ReadOnlyCollection<ModelFidelityRow> Rows()
    {
        var target = new SceneElementRef(SceneElementKind.Document);
        return Array.AsReadOnly(new[]
        {
            new ModelFidelityRow(target, "transform/granny2-static-position", ModelFidelityOutcome.Approximated,
                "granny2.static-position", "Every retained static placement uses the actual published source rest worlds/palettes and final written positions/weights. Raw four-byte skinning retains its qualified paired Float32 source arithmetic; ordinary skinning retains its ordered binary64 source arithmetic. Destination hierarchy, inverse binds and point arithmetic use the declared binary32 profile, including fused subsets and FTZ/DAZ. No animation, morph or arbitrary engine claim is made.",
                new ModelFidelityBounds("complete static output-position displacement", "output-coordinate units", .0005 * plan.Options.Scale, _position)),
            new ModelFidelityRow(target, "transform/granny2-static-normal", ModelFidelityOutcome.Approximated,
                "granny2.static-normal", $"Every retained authored normal is compared with its actual prepared local normal. Raw skin source normals are completed forward Float32 stores before ideal output conversion. Destination normals use {SceneDirectionTransportCertificate.DestinationRuntimeProfile}; singular, ill-conditioned and undefined destination directions are refused. No tangent, arbitrary inverse/rsqrt, lighting or pixel equivalence is claimed.",
                new ModelFidelityBounds("complete static normal direction", "degrees", ModelGltfHierarchyDirections.MaximumDegrees, _normal)),
            new ModelFidelityRow(target, "transform/granny2-static-normal-length",
                _length > 0 ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Converted,
                "granny2.static-normal-length", "Ordinary destination normal evaluation normalizes direction. The bound separately records the largest original raw forward document-space normal length-to-unit change, including outward enclosure slack; ideal output conversion does not rewrite that source amplitude. Raw amplitude has no equivalent standard runtime carrier, and this row establishes no lighting or pixel equivalence.",
                new ModelFidelityBounds("raw source document-space normal length versus unit length", "length", 0, _length))
        });
    }

    /// <summary>Compares an actual completed rigid source point with destination-only reference/error evidence.</summary>
    private static double StoredPointDifference(Vector3 source, SceneHierarchyPositionError destination, SceneHierarchyOutputTransform output)
    {
        if (!float.IsFinite(source.X) || !float.IsFinite(source.Y) || !float.IsFinite(source.Z))
            throw new NotSupportedException("Static Granny 2 rigid source point is not finite.");
        Span<double> errors = stackalloc double[3];
        double maximum = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var actual = output.IdealSourceTransform.Components[12 + axis];
            for (var component = 0; component < 3; component++)
                actual += Bound.Exact(source[component]) * output.IdealSourceTransform.Components[component * 4 + axis];
            var difference = (actual - destination.ReferencePosition[axis]).Magnitude();
            errors[axis] = (Bound.Exact(difference) + Bound.Exact(destination.DestinationErrors[axis])).High;
            maximum = Math.Max(maximum, errors[axis]);
        }
        if (!double.IsFinite(maximum)) throw new NotSupportedException("Static Granny 2 rigid displacement is not finite.");
        if (!(maximum > 0)) return 0;
        var sum = Bound.Exact(0);
        foreach (var error in errors) sum += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        return (sum.Sqrt() * Bound.Exact(maximum)).High;
    }

    /// <summary>Requires the exact normal storage profile used by the existing ordinary direction certificate.</summary>
    private static void RequireWrittenNormal(Vector3 original, Vector3 written)
    {
        if (!SameVector(ModelGltfDirectionStorage.Normal(original), written))
            throw new NotSupportedException("An ordinary final normal differs from its certified written normalization.");
    }

    /// <summary>Checks unchanged Float32 vector storage without introducing an equality tolerance or losing signed zero.</summary>
    private static bool SameVector(Vector3 first, Vector3 last) =>
        BitConverter.SingleToInt32Bits(first.X) == BitConverter.SingleToInt32Bits(last.X) &&
        BitConverter.SingleToInt32Bits(first.Y) == BitConverter.SingleToInt32Bits(last.Y) &&
        BitConverter.SingleToInt32Bits(first.Z) == BitConverter.SingleToInt32Bits(last.Z);

    /// <summary>Rejects nonfinite or excessive complete maxima without weakening the writer's fixed allowances.</summary>
    private static void Require(double error, double limit, string domain)
    {
        if (!double.IsFinite(error) || error > limit)
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Static Granny 2 {domain} exceeds its complete allowance: {error:R} > {limit:R}."));
    }
}
