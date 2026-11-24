// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Transports the vertex normals of the paired draws of one saved-pose check at a sampled time, on the source and
///     in the saved file, and records their angles in a <see cref="ModelGlbSavedNormalScan" />.
/// </summary>
/// <remarks>
///     <para>
///         glTF 2.0 adds morph NORMAL displacements to the base normal before skinning (section 3.7.2.2) and defines
///         the skinned vertex transform as the weighted sum of the joint matrices (section 3.7.3.3); it does not say
///         how a normal is carried through that sum. The saved file is read here as a reader does that applies each
///         joint's inverse transpose: the written normal plus its morph displacements at the sampled weights, then the
///         inverse transposes of the joint matrices blended by WEIGHTS_0. A rigid draw uses the inverse transpose of
///         its node's world matrix. For joint matrices that are rotations with uniform scale this is also the blended
///         skin matrix applied to the normal, and for a vertex with one joint it is that joint's inverse transpose, the
///         rule the generated normal-correction morphs of <see cref="ModelGltfGranny2NormalCorrection" /> are built
///         for.
///     </para>
///     <para>
///         The source keeps its own rule where it has one: a Granny 2 four-byte skin uses the native forward direction
///         arithmetic of <see cref="SceneGranny2SkinMath.TransformDirection" /> on the authored normal, with its
///         amplitude, the four original bytes and the source palette. Every other skinned or rigid source draw is
///         transported by the same rule as the saved file, so the comparison then measures only what the writer
///         changed. Source directions are moved into output coordinates by the inverse transpose of the planned
///         coordinate root, the conversion the positions receive.
///     </para>
///     <para>
///         The alternative angle carries the saved normal by the inverse transpose of each vertex's blended joint
///         matrix instead, the rule of Shared's CPU normal evaluator. It differs from the measured rule only at
///         vertices with more than one weight whose joint matrices differ in their linear parts.
///     </para>
///     <para>
///         Only draws whose source and saved primitives carry vertex normals are compared. Joint inverse transposes are
///         computed once per skin and sampled time, in binary64. No array grows with the vertex count.
///     </para>
/// </remarks>
internal sealed class ModelGlbSavedPoseNormals
{
    private static readonly ModelGltfDirectionMap Undefined = new(double.NaN, double.NaN, double.NaN, double.NaN,
        double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

    private readonly byte[] _bytes = new byte[4];
    private readonly int[] _joints = new int[4];
    private readonly ModelDocument _original;
    private readonly ModelGltfDirectionMap _output;
    private readonly (int Source, int Saved)[] _pairs;
    private readonly Dictionary<int, ModelGltfDirectionMap[]> _savedMaps = [];
    private readonly Dictionary<int, ModelGltfDirectionMap[]> _sourceMaps = [];

    /// <summary>Retains the original source, the output coordinate root and the paired draws.</summary>
    /// <param name="original">
    ///     The original source document, whose node, mesh and primitive indices the pairs use.
    /// </param>
    /// <param name="root">The planned coordinate root that moves source positions into output coordinates.</param>
    /// <param name="pairs">Source and saved pose instance indices of every compared draw.</param>
    /// <exception cref="InvalidOperationException">The coordinate root has no inverse.</exception>
    internal ModelGlbSavedPoseNormals(ModelDocument original, Matrix4x4 root, (int Source, int Saved)[] pairs)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(pairs);
        if (!ModelGltfDirectionMap.Upper(root).TryInverseTranspose(out _output))
        {
            throw new InvalidOperationException(
                "The output coordinate transform is singular, so saved normals cannot be compared.");
        }

        _original = original;
        _pairs = pairs;
    }

    /// <summary>Compares every vertex normal of every paired draw at the poses both workspaces hold.</summary>
    /// <param name="scan">The running scan.</param>
    /// <param name="clip">The source clip, for the record.</param>
    /// <param name="seconds">The sampled clip time, for the record.</param>
    /// <param name="sourcePose">The source workspace, evaluated at this time.</param>
    /// <param name="savedPose">The saved workspace, evaluated at this time.</param>
    /// <param name="cancellationToken">Cancels the draw traversal.</param>
    internal void Observe(ModelGlbSavedNormalScan scan, int clip, float seconds, ScenePoseWorkspace sourcePose,
        ScenePoseWorkspace savedPose, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(sourcePose);
        ArgumentNullException.ThrowIfNull(savedPose);
        _sourceMaps.Clear();
        _savedMaps.Clear();
        foreach (var (from, to) in _pairs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = sourcePose.Instances[from];
            var counterpart = savedPose.Instances[to];
            var original = _original.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var written = savedPose.Document.Meshes[counterpart.MeshIndex].Primitives[counterpart.PrimitiveIndex];
            if (original.NormalMode != SceneNormalMode.Vertex || written.NormalMode != SceneNormalMode.Vertex)
            {
                continue;
            }

            var source = new Side(original, sourcePose.GetMorphWeights(instance.NodeIndex),
                instance.SkinIndex is { } sourceSkin ? sourcePose.GetSkinMatrices(sourceSkin) : null,
                instance.SkinIndex is { } skin ? Maps(_sourceMaps, skin, sourcePose) : null,
                Rigid(sourcePose.WorldMatrices.Span[instance.NodeIndex]));
            var saved = new Side(written, savedPose.GetMorphWeights(counterpart.NodeIndex),
                counterpart.SkinIndex is { } savedSkin ? savedPose.GetSkinMatrices(savedSkin) : null,
                counterpart.SkinIndex is { } other ? Maps(_savedMaps, other, savedPose) : null,
                Rigid(savedPose.WorldMatrices.Span[counterpart.NodeIndex]));
            for (var vertex = 0; vertex < original.Vertices.Count; vertex++)
            {
                if ((vertex & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var expected = SourceNormal(source, vertex, cancellationToken);
                if (!IsDefined(expected))
                {
                    scan.SkipUndefinedSource();
                    continue;
                }

                expected = _output.Transform(expected.X, expected.Y, expected.Z);
                var (actual, alternative) = SavedNormal(saved, vertex);
                scan.Observe(clip, seconds, from, vertex, Degrees(expected, actual), Degrees(expected, alternative));
            }
        }
    }

    /// <summary>Measures the angle between two directions in binary64, robustly for small angles.</summary>
    /// <param name="expected">A defined source direction.</param>
    /// <param name="actual">A saved direction, possibly zero or not finite.</param>
    /// <returns>The angle in degrees; 180 when the saved direction is undefined.</returns>
    internal static double Degrees((double X, double Y, double Z) expected, (double X, double Y, double Z) actual)
    {
        if (!IsDefined(actual))
        {
            return 180;
        }

        var x = expected.Y * actual.Z - expected.Z * actual.Y;
        var y = expected.Z * actual.X - expected.X * actual.Z;
        var z = expected.X * actual.Y - expected.Y * actual.X;
        var dot = expected.X * actual.X + expected.Y * actual.Y + expected.Z * actual.Z;
        var degrees = Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
        return double.IsFinite(degrees) ? degrees : 180;
    }

    /// <summary>Whether a direction is finite and not zero.</summary>
    /// <param name="value">The direction.</param>
    /// <returns>True for a finite nonzero direction.</returns>
    private static bool IsDefined((double X, double Y, double Z) value)
    {
        return double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z) &&
               value is not (0d, 0d, 0d);
    }

    /// <summary>The inverse transpose of a rigid draw's world matrix, or the undefined map.</summary>
    /// <param name="world">The node's world matrix.</param>
    /// <returns>The normal transport of that matrix.</returns>
    private static ModelGltfDirectionMap Rigid(Matrix4x4 world)
    {
        return ModelGltfDirectionMap.Upper(world).TryInverseTranspose(out var map) ? map : Undefined;
    }

    /// <summary>
    ///     Returns the joint inverse transposes of one skin at the current pose, computing them on first use.
    /// </summary>
    /// <param name="cache">The side's per-time cache.</param>
    /// <param name="skin">The skin index in that side's document.</param>
    /// <param name="pose">That side's workspace.</param>
    /// <returns>One map per palette joint; a singular joint maps every direction to NaN.</returns>
    private static ModelGltfDirectionMap[] Maps(Dictionary<int, ModelGltfDirectionMap[]> cache, int skin,
        ScenePoseWorkspace pose)
    {
        if (cache.TryGetValue(skin, out var maps))
        {
            return maps;
        }

        var palette = pose.GetSkinMatrices(skin).Span;
        maps = new ModelGltfDirectionMap[palette.Length];
        for (var joint = 0; joint < palette.Length; joint++)
        {
            maps[joint] = Rigid(palette[joint]);
        }

        cache.Add(skin, maps);
        return maps;
    }

    /// <summary>Adds the morph NORMAL displacements of one vertex at the sampled weights.</summary>
    /// <param name="side">The draw.</param>
    /// <param name="vertex">The vertex.</param>
    /// <returns>The morphed normal in binary64.</returns>
    private static (double X, double Y, double Z) Morph(Side side, int vertex)
    {
        var normal = side.Primitive.Vertices[vertex].Normal;
        double x = normal.X, y = normal.Y, z = normal.Z;
        var weights = side.MorphWeights.Span;
        var targets = side.Primitive.MorphTargets;
        for (var target = 0; target < Math.Min(weights.Length, targets.Count); target++)
        {
            if (targets[target].NormalDeltas is not { } deltas)
            {
                continue;
            }

            var delta = deltas[vertex];
            x += (double)weights[target] * delta.X;
            y += (double)weights[target] * delta.Y;
            z += (double)weights[target] * delta.Z;
        }

        return (x, y, z);
    }

    /// <summary>Transports one source normal by the source's own rule.</summary>
    /// <param name="side">The source draw.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="cancellationToken">Passed to the native direction arithmetic.</param>
    /// <returns>The source direction in source coordinates, possibly undefined.</returns>
    private (double X, double Y, double Z) SourceNormal(Side side, int vertex, CancellationToken cancellationToken)
    {
        var morphed = Morph(side, vertex);
        if (side.Primitive.SkinInfluences is not { } skin || side.Palette is not { } palette)
        {
            return side.Rigid.Transform(morphed.X, morphed.Y, morphed.Z);
        }

        if (skin is not { InfluencesPerVertex: 4, Granny2FourWeightBytes: { } raw })
        {
            return Blend(side, skin, vertex, morphed);
        }

        for (var slot = 0; slot < 4; slot++)
        {
            _joints[slot] = skin.JointIndices[vertex * 4 + slot];
            _bytes[slot] = raw[vertex * 4 + slot];
        }

        try
        {
            var direction = SceneGranny2SkinMath.TransformDirection(
                new Vector3((float)morphed.X, (float)morphed.Y, (float)morphed.Z), _joints, _bytes, palette.Span,
                cancellationToken);
            return (direction.X, direction.Y, direction.Z);
        }
        catch (ArithmeticException)
        {
            // The native arithmetic has no finite direction at this time; the vertex is counted as undefined.
            return (double.NaN, double.NaN, double.NaN);
        }
    }

    /// <summary>Transports one saved normal by the measured rule and by the alternative rule.</summary>
    /// <param name="side">The saved draw.</param>
    /// <param name="vertex">The vertex.</param>
    /// <returns>The measured and alternative directions in output coordinates, possibly undefined.</returns>
    private static ((double X, double Y, double Z) Measured, (double X, double Y, double Z) Alternative) SavedNormal(
        Side side, int vertex)
    {
        var morphed = Morph(side, vertex);
        if (side.Primitive.SkinInfluences is not { } skin || side.Palette is not { } palette)
        {
            var rigid = side.Rigid.Transform(morphed.X, morphed.Y, morphed.Z);
            return (rigid, rigid);
        }

        var measured = Blend(side, skin, vertex, morphed);
        var stride = skin.InfluencesPerVertex;
        var blended = ModelGltfDirectionMap.Zero;
        var count = 0;
        for (var slot = 0; slot < stride; slot++)
        {
            var weight = skin.Weights[vertex * stride + slot];
            if (weight is not 0f)
            {
                count++;
                var joint = skin.JointIndices[vertex * stride + slot];
                blended = blended.Plus(ModelGltfDirectionMap.Upper(palette.Span[joint]), weight);
            }
        }

        if (count < 2)
        {
            return (measured, measured);
        }

        return (measured, blended.TryInverseTranspose(out var inverse)
            ? inverse.Transform(morphed.X, morphed.Y, morphed.Z)
            : (double.NaN, double.NaN, double.NaN));
    }

    /// <summary>Blends the joint inverse transposes of one vertex by its weights, applied to a normal.</summary>
    /// <param name="side">The draw, with its joint maps.</param>
    /// <param name="skin">The draw's influences.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="normal">The morphed normal.</param>
    /// <returns>The weighted sum of the transported normals; slots of weight zero contribute nothing.</returns>
    private static (double X, double Y, double Z) Blend(Side side, SceneSkinInfluences skin, int vertex,
        (double X, double Y, double Z) normal)
    {
        double x = 0, y = 0, z = 0;
        var stride = skin.InfluencesPerVertex;
        for (var slot = 0; slot < stride; slot++)
        {
            var weight = (double)skin.Weights[vertex * stride + slot];
            if (weight is 0d)
            {
                continue;
            }

            var moved = side.Maps![skin.JointIndices[vertex * stride + slot]].Transform(normal.X, normal.Y, normal.Z);
            x += weight * moved.X;
            y += weight * moved.Y;
            z += weight * moved.Z;
        }

        return (x, y, z);
    }

    /// <summary>One side's draw at the sampled time: its primitive, morph weights, palette and normal maps.</summary>
    /// <param name="Primitive">The primitive whose vertices are compared.</param>
    /// <param name="MorphWeights">The draw node's sampled morph weights.</param>
    /// <param name="Palette">The skin palette, or null for a rigid draw.</param>
    /// <param name="Maps">The joint inverse transposes, or null for a rigid draw.</param>
    /// <param name="Rigid">The node's world inverse transpose, used for a draw without a palette.</param>
    private readonly record struct Side(
        ScenePrimitive Primitive,
        ReadOnlyMemory<float> MorphWeights,
        ReadOnlyMemory<Matrix4x4>? Palette,
        ModelGltfDirectionMap[]? Maps,
        ModelGltfDirectionMap Rigid);
}
