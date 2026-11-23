// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies the exact bind and weight profile used by native animated Blender armatures.</summary>
/// <remarks>
///     Blender's armature modifier divides each vertex's deformation by the vertex's total bone weight s, while the
///     source applies its stored weights as they are, so a vertex whose weights do not sum to one moves in Blender to its
///     source armature-space position divided by s. Admission therefore accepts only sums within a Float32 storage
///     tolerance of one and reports the resulting relative position change |1 - 1/s|; it never renormalizes source weights
///     to hide a deviation. The division is measured by the explicit <c>BlendSkinWeightNormalizationIntegrationTests</c>.
///     Admission reads the lanes the package writes (<see cref="BlendSkinLaneLowering" />): the document's lanes, except
///     that
///     an admitted signed lane (its vertex's lanes, signed lane included, sum to one within the same unchanged tolerance)
///     is
///     written as zero with the positive lanes rescaled, and a welded copy may take its point's first copy's lanes; both
///     changes are measured and reported by their own fidelity row.
/// </remarks>
internal sealed class BlendAnimationSkinAdmission
{
    /// <summary>The weight-sum allowance per positive lane: 64 units in the last place of 1.0 in Float32, 2^-17.</summary>
    /// <remarks>
    ///     One correctly rounded Float32 weight in (0, 1] is at most 2^-25 from its real value, and an exporter that
    ///     normalizes in Float32 adds a few such roundings per weight; 64 ulps of 1.0 per positive lane covers any such
    ///     chain with a wide margin while staying far below a deliberate partial weight.
    /// </remarks>
    internal const double WeightSumTolerancePerLane = 1.0 / 131_072;

    /// <summary>The most positive lanes counted toward the allowance, so no palette admits more than 2^-12.</summary>
    internal const int MaximumToleranceLanes = 32;

    /// <summary>The largest admitted |s - 1| for any vertex, 2^-12; a sum of 0.5 or 0.999 is always refused.</summary>
    internal const double MaximumWeightSumDeviation = WeightSumTolerancePerLane * MaximumToleranceLanes;

    /// <summary>The largest admitted |1 - 1/s|, reached at s = 1 - 2^-12.</summary>
    internal const double MaximumRelativePositionError = MaximumWeightSumDeviation / (1 - MaximumWeightSumDeviation);

    /// <summary>Retains one document scan for reuse across all of its animation clips.</summary>
    /// <param name="reason">The first unsupported feature, or null.</param>
    /// <param name="normalizations">Admitted primitives whose weight sums differ from one.</param>
    private BlendAnimationSkinAdmission(string? reason, IReadOnlyList<BlendAnimationWeightNormalization> normalizations)
    {
        UnsupportedReason = reason;
        WeightNormalizations = normalizations;
    }

    /// <summary>The first unsupported document feature, or null for the admitted native binding profile.</summary>
    internal string? UnsupportedReason { get; }

    /// <summary>Admitted skinned primitives whose Float32 weight sums are within tolerance of one but not exactly one.</summary>
    /// <remarks>Empty when the document is refused, has no animated skin, or every vertex sums to exactly one.</remarks>
    internal IReadOnlyList<BlendAnimationWeightNormalization> WeightNormalizations { get; }

    /// <summary>The admitted |s - 1| for a vertex with this many positive weight lanes.</summary>
    /// <param name="positiveLanes">The vertex's positive weight count; zero admits nothing.</param>
    /// <returns>At most 32 lanes times 2^-17.</returns>
    internal static double WeightSumTolerance(int positiveLanes)
    {
        return Math.Clamp(positiveLanes, 0, MaximumToleranceLanes) * WeightSumTolerancePerLane;
    }

    /// <summary>Scans bindings and complete influence lanes once, without normalizing or pruning source weights.</summary>
    /// <param name="document">The structurally validated scene.</param>
    /// <param name="token">Cancels node, joint and vertex traversal.</param>
    /// <returns>
    ///     A reusable document qualification, including the first unsupported bind behavior and every admitted
    ///     primitive whose written weight sums Blender's normalization changes.
    /// </returns>
    internal static BlendAnimationSkinAdmission Create(ModelDocument document, CancellationToken token)
    {
        if (document.Skins.Count == 0 || document.Animations.Count == 0)
        {
            return new BlendAnimationSkinAdmission(null, []);
        }

        return Create(document, BlendSkinLaneLowering.Create(document, token), token);
    }

    /// <summary>Scans bindings and the written influence lanes of an already computed lowering.</summary>
    /// <param name="document">The structurally validated scene.</param>
    /// <param name="lanes">The document's lane lowering (<see cref="BlendSkinLaneLowering.Create" />).</param>
    /// <param name="token">Cancels node, joint and vertex traversal.</param>
    /// <returns>The same qualification as <see cref="Create(ModelDocument, CancellationToken)" />.</returns>
    internal static BlendAnimationSkinAdmission Create(ModelDocument document, BlendSkinLaneLowering lanes,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        var ancestors = new HashSet<int>();
        if (document.Skins.Count == 0 || document.Animations.Count == 0)
        {
            return new BlendAnimationSkinAdmission(null, []);
        }

        var parents = new int[document.Nodes.Count];
        Array.Fill(parents, -1);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children)
            {
                parents[child] = index;
            }
        }

        for (var index = 0; index < document.Skins.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var skin = document.Skins[index];
            if (skin.JointNodeIndices.Count > 65_536)
            {
                return Refused("Animated Blender skins exceed the bounded joint palette domain.");
            }

            foreach (var joint in skin.JointNodeIndices)
            {
                for (var node = joint; node >= 0 && ancestors.Add(node); node = parents[node])
                {
                    token.ThrowIfCancellationRequested();
                    var source = document.Nodes[node];
                    if (source.Billboard is not null || source.Presentation is not null)
                    {
                        return Refused("Animated Blender joint ancestry cannot require camera-dependent presentation.");
                    }
                }
            }
        }

        var normalizations = new List<BlendAnimationWeightNormalization>();
        var checkedMeshes = new HashSet<int>();
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.SkinIndex is null || node.MeshIndex is not { } mesh || !checkedMeshes.Add(mesh))
            {
                continue;
            }

            var primitives = document.Meshes[mesh].Primitives;
            for (var primitiveIndex = 0; primitiveIndex < primitives.Count; primitiveIndex++)
            {
                var primitive = primitives[primitiveIndex];
                if (primitive.SkinInfluences is not { } influences)
                {
                    return Refused("Animated Blender skinned primitives require explicit normalized influence lanes.");
                }

                if (influences.InfluencesPerVertex > 65_536 || influences.Weights.Count > 32L * 1024 * 1024)
                {
                    return Refused("Animated Blender influence streams exceed the bounded numeric domain.");
                }

                var lowered = lanes.Primitive(mesh, primitiveIndex) ??
                              BlendSkinLaneLowering.Lower(primitive, influences, token);
                if (lowered.Refusal is { } refusal)
                {
                    // A refused primitive is written nowhere; its source lanes keep the welding check they always had.
                    BlendAnimationPointWelding.Validate(primitive, influences, token);
                    return Refused(refusal);
                }

                BlendAnimationPointWelding.Validate(primitive, lowered.Emitted, token);
                var scan = ScanWeights(primitive, lowered.Emitted, token);
                if (scan.Refused)
                {
                    return Refused(BlendSkinLaneLowering.SumRefusal);
                }

                if (scan.Count != 0)
                {
                    normalizations.Add(new BlendAnimationWeightNormalization(mesh, primitiveIndex, scan.Count,
                        scan.Deviation, scan.Relative));
                }
            }
        }

        return new BlendAnimationSkinAdmission(null, normalizations.AsReadOnly());
    }

    /// <summary>Measures one primitive's written weight sums against the Float32 tolerance.</summary>
    /// <param name="primitive">The skinned primitive supplying the vertex domain.</param>
    /// <param name="influences">The lanes the package writes, already admitted lane by lane by the lowering.</param>
    /// <param name="token">Cancels vertex and lane traversal.</param>
    /// <returns>
    ///     Whether a sum is outside tolerance (a defensive check: the lowering admits only sums inside it and writes
    ///     lowered lanes within Float32 rounding of one), and the count, largest |s - 1| and largest |1 - 1/s| of the sums
    ///     that are not exactly one.
    /// </returns>
    private static (bool Refused, int Count, double Deviation, double Relative) ScanWeights(ScenePrimitive primitive,
        SceneSkinInfluences influences, CancellationToken token)
    {
        var count = 0;
        double deviationMaximum = 0, relativeMaximum = 0;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            token.ThrowIfCancellationRequested();
            double sum = 0;
            var positive = 0;
            for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
            {
                if ((lane & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var weight = influences.Weights[vertex * influences.InfluencesPerVertex + lane];
                sum += weight;
                if (weight > 0)
                {
                    positive++;
                }
            }

            var deviation = Math.Abs(sum - 1);
            // The negated comparison also refuses a nonfinite sum.
            if (!(deviation <= WeightSumTolerance(positive)))
            {
                return (true, 0, 0, 0);
            }

            if (deviation > 0)
            {
                count++;
                deviationMaximum = Math.Max(deviationMaximum, deviation);
                relativeMaximum = Math.Max(relativeMaximum, deviation / sum);
            }
        }

        return (false, count, deviationMaximum, relativeMaximum);
    }

    /// <summary>Creates a refused qualification without any normalization record.</summary>
    private static BlendAnimationSkinAdmission Refused(string reason)
    {
        return new BlendAnimationSkinAdmission(reason, []);
    }
}
