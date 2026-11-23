// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Plans original normal slots for measured native armatures without reusing lowered position groups.</summary>
internal static class BlenderPackageNormalInfluencesMapper
{
    private const int MaximumJoints = 1024;
    private const long MaximumBytes = 64L * 1024 * 1024;

    /// <summary>Finds each mesh's smallest bound palette once, so shared instances do not repeat vertex scans.</summary>
    /// <param name="document">The structurally validated original document.</param>
    /// <param name="token">Cancels the node traversal.</param>
    /// <returns>One minimum palette size per mesh; negative values mean no eligible skinned instance.</returns>
    /// <exception cref="NotSupportedException">An eligible instance exceeds the native normal graph's palette budget.</exception>
    internal static int[] PaletteSizes(ModelDocument document, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var sizes = new int[document.Meshes.Count];
        for (var mesh = 0; mesh < sizes.Length; mesh++)
        {
            token.ThrowIfCancellationRequested();
            sizes[mesh] = document.Meshes[mesh].Primitives.Any(static primitive =>
                primitive.NormalMode == SceneNormalMode.Vertex && primitive.SkinInfluences is not null)
                ? -1
                : -2;
        }

        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.MeshIndex is not { } mesh || node.SkinIndex is not { } skin)
            {
                continue;
            }

            if (sizes[mesh] == -2)
            {
                continue;
            }

            var count = document.Skins[skin].JointNodeIndices.Count;
            if (count is < 1 or > MaximumJoints)
            {
                throw new NotSupportedException(
                    "Native normal transport requires one through 1,024 joints per bound palette.");
            }

            sizes[mesh] = sizes[mesh] < 0 ? count : Math.Min(sizes[mesh], count);
        }

        return sizes;
    }

    /// <summary>Validates one original primitive and appends bounded deferred streams in original slot order.</summary>
    /// <param name="primitive">The original primitive, never its lowered position-lane replacement.</param>
    /// <param name="paletteSize">The smallest bound instance palette, or -1 for an unbound mesh.</param>
    /// <param name="meshIndex">The original mesh identity used in entry paths.</param>
    /// <param name="primitiveIndex">The original primitive identity within that mesh.</param>
    /// <param name="entries">The deferred package entries; no output bytes are written here.</param>
    /// <param name="token">Cancels validation before any entry is appended.</param>
    /// <returns>Original normal slots, or null for flat, rigid or unbound geometry.</returns>
    /// <exception cref="InvalidDataException">Original streams or a palette identity are inconsistent.</exception>
    /// <exception cref="NotSupportedException">The original normal domain lacks native transport support.</exception>
    internal static BlenderPackageNormalInfluencesManifest? Map(ScenePrimitive primitive, int paletteSize,
        int meshIndex, int primitiveIndex, List<BlenderPackageEntry> entries, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (paletteSize < 0 || primitive.NormalMode != SceneNormalMode.Vertex ||
            primitive.SkinInfluences is not { } source)
        {
            return null;
        }

        if (paletteSize is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Native normal transport has an unsupported bound palette.");
        }

        var slots = source.InfluencesPerVertex;
        var vertices = primitive.Vertices.Count;
        var corners = primitive.Faces?.CornerCount ?? primitive.Indices.Count;
        if (slots is < 1 or > 4)
        {
            throw new NotSupportedException(
                "Native normal transport currently requires one through four original slots.");
        }

        var lanes = (long)vertices * slots;
        var bytes = lanes * (source.Granny2FourWeightBytes is null ? 8 : 9) + (long)corners * (slots * 16 + 40);
        if (bytes > MaximumBytes)
        {
            throw new NotSupportedException(
                "Native normal transport exceeds its 64 MiB original-input and corner-field allowance.");
        }

        if (source.JointIndices.Count != lanes || source.Weights.Count != lanes ||
            (source.Granny2FourWeightBytes is { } original && (slots != 4 || original.Count != lanes)))
        {
            throw new InvalidDataException(
                "Original normal influence streams must cover every ordered primitive vertex slot.");
        }

        if (primitive.MorphTargets.Any(static morph => morph.NormalDeltas is not null))
        {
            throw new NotSupportedException(
                "Native skin-normal transport requires separate support for authored morph normals.");
        }

        for (var index = 0; index < source.Weights.Count; index++)
        {
            if ((index & 255) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var weight = source.Weights[index];
            if ((uint)source.JointIndices[index] >= (uint)paletteSize || !float.IsFinite(weight) ||
                weight is < 0 or > 1)
            {
                throw new NotSupportedException(
                    "Original normal slots require present joints and finite weights in [0, 1].");
            }
        }

        foreach (var normal in primitive.Vertices.Select(static vertex => vertex.Normal))
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(normal.X) || !float.IsFinite(normal.Y) || !float.IsFinite(normal.Z))
            {
                throw new NotSupportedException("Original normal directions must be finite for native transport.");
            }
        }

        token.ThrowIfCancellationRequested();
        var jointPath = StreamPath(meshIndex, primitiveIndex, "normal.skin.joints");
        var weightPath = StreamPath(meshIndex, primitiveIndex, "normal.skin.weights");
        entries.Add(new BlenderPackageEntry(jointPath,
            (stream, cancellation) => BlenderPackageStreams.WriteInt32Async(stream, source.JointIndices, cancellation),
            false));
        entries.Add(new BlenderPackageEntry(weightPath,
            (stream, cancellation) => BlenderPackageStreams.WriteSingleAsync(stream, source.Weights, cancellation),
            false));
        var joints = new BlenderPackageStreamManifest(jointPath, Int32Name, slots, vertices, slots * 4, lanes * 4);
        var weights = new BlenderPackageStreamManifest(weightPath, Float32Name, slots, vertices, slots * 4, lanes * 4);
        BlenderPackageStreamManifest? raw = null;
        if (source.Granny2FourWeightBytes is { } rawWeights)
        {
            var path = StreamPath(meshIndex, primitiveIndex, "normal.skin.bytes");
            entries.Add(new BlenderPackageEntry(path,
                (stream, cancellation) => BlenderPackageStreams.WriteByteAsync(stream, rawWeights, cancellation),
                false));
            raw = new BlenderPackageStreamManifest(path, "UInt8", slots, vertices, slots, lanes);
        }

        return new BlenderPackageNormalInfluencesManifest(slots, joints, weights, raw);
    }
}
