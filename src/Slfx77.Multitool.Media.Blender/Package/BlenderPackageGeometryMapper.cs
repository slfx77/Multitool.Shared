// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Maps meshes and primitives to manifest rows and plans one stream entry per buffer, in a fixed order.</summary>
/// <remarks>
///     The color stream holds the legacy vertex colors, or the normalized samples of the attribute a primitive names
///     as its primary color (which is also written unchanged as its own attribute stream). The skin streams hold the lanes
///     <see cref="BlendSkinLaneLowering" /> computes, the same lanes admission and the fidelity rows describe: the
///     document's
///     own lanes, except an admitted signed lane (written as zero with its vertex's positive lanes rescaled) and a welded
///     copy
///     that takes its point's first copy's lanes.
///     Stream order per primitive: position, normal, color, uv0…uvN, tangent, indices, faces.sizes, faces.corners,
///     points, skin.joints, skin.weights, optional original normal.skin streams, every morph target (deltas or
///     positions, normals, tangents), every attribute. Normal slots always use the original primitive influences.
///     Parallel buffer lengths are re-checked here so a malformed document fails before any package byte exists.
/// </remarks>
internal static class BlenderPackageGeometryMapper
{
    /// <summary>Maps every mesh and appends its primitives' stream entries.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="entries">The ordered stream plan to append to.</param>
    /// <param name="primitiveCount">Receives the number of primitives mapped.</param>
    /// <param name="cancellationToken">Cancellation checked per mesh and primitive.</param>
    /// <param name="staticArmatures">Complete measured factors, selecting native normal transport for bound vertex normals.</param>
    /// <param name="preparedSkinLanes">Exact completed geometry lanes, or null to use the historical deterministic lowering.</param>
    /// <param name="directNormalTransport">Retains original normal slots for the separately prepared direct-action representation.</param>
    /// <param name="readDocumentGeometry">The paired worker obtains the original vertex and topology fields from the source snapshot.</param>
    /// <returns>Mesh manifests in document order.</returns>
    internal static IReadOnlyList<BlenderPackageMeshManifest> Map(ModelDocument document,
        List<BlenderPackageEntry> entries,
        out int primitiveCount, CancellationToken cancellationToken,
        IReadOnlyList<BlendArmatureStaticBounds>? staticArmatures = null,
        BlendSkinLaneLowering? preparedSkinLanes = null, bool directNormalTransport = false,
        bool readDocumentGeometry = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        preparedSkinLanes?.RequireSource(document);
        var meshes = new List<BlenderPackageMeshManifest>(document.Meshes.Count);
        var lanes = preparedSkinLanes ?? BlendSkinLaneLowering.Create(document, cancellationToken);
        var normalPalettes = staticArmatures is null && !directNormalTransport
            ? null
            : BlenderPackageNormalInfluencesMapper.PaletteSizes(document, cancellationToken);
        primitiveCount = 0;
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mesh = document.Meshes[meshIndex];
            var primitives = new List<BlenderPackagePrimitiveManifest>(mesh.Primitives.Count);
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                primitives.Add(MapPrimitive(mesh.Primitives[primitiveIndex], lanes.Emitted(meshIndex, primitiveIndex),
                    meshIndex,
                    primitiveIndex, entries, normalPalettes?[meshIndex] ?? -1, readDocumentGeometry, cancellationToken));
                primitiveCount++;
            }

            meshes.Add(new BlenderPackageMeshManifest(mesh.Name, mesh.MorphWeights?.ToArray(), primitives.AsReadOnly(),
                mesh.ExtrasJson));
        }

        return meshes.AsReadOnly();
    }

    /// <summary>Maps one primitive and plans its streams.</summary>
    /// <param name="primitive">The immutable primitive.</param>
    /// <param name="influences">
    ///     The lanes to write for it (<see cref="BlendSkinLaneLowering.Emitted" />), or null without
    ///     influences.
    /// </param>
    /// <param name="meshIndex">The document mesh index.</param>
    /// <param name="primitiveIndex">The primitive index within the mesh.</param>
    /// <param name="entries">The ordered stream plan to append to.</param>
    /// <param name="normalPaletteSize">The smallest measured bound palette, or -1 without native normal transport.</param>
    /// <param name="readDocumentGeometry">Whether original vertex and topology values are read directly by the worker.</param>
    /// <param name="token">Cancels original normal-stream validation.</param>
    /// <returns>The primitive manifest referencing every planned stream.</returns>
    /// <exception cref="InvalidDataException">
    ///     A parallel buffer does not match the vertex domain or the triangle list is
    ///     incomplete.
    /// </exception>
    private static BlenderPackagePrimitiveManifest MapPrimitive(ScenePrimitive primitive,
        SceneSkinInfluences? influences,
        int meshIndex, int primitiveIndex, List<BlenderPackageEntry> entries, int normalPaletteSize,
        bool readDocumentGeometry, CancellationToken token)
    {
        var label = "mesh " + Invariant(meshIndex) + " primitive " + Invariant(primitiveIndex);
        var vertices = primitive.Vertices;
        var vertexCount = vertices.Count;
        if (vertexCount == 0)
        {
            Fail("The " + label + " has no vertices.");
        }

        var indices = primitive.Indices;
        if (indices.Count == 0 || indices.Count % 3 != 0)
        {
            Fail("The " + label + " requires complete nonempty triangle index triples.");
        }

        var firstEntry = entries.Count;
        var position = readDocumentGeometry ? null :
            AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "position"), Float32Name, 3, vertexCount,
                (stream, token) => BlenderPackageStreams.WritePositionsAsync(stream, vertices, token));
        var normal = readDocumentGeometry ? null :
            AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "normal"), Float32Name, 3, vertexCount,
                (stream, token) => BlenderPackageStreams.WriteNormalsAsync(stream, vertices, token));
        var primaryColor = BlendPrimaryColor.Stream(primitive);
        Func<Stream, CancellationToken, ValueTask> writeColors = primaryColor is null
            ? (stream, token) => BlenderPackageStreams.WriteColorsAsync(stream, vertices, token)
            : (stream, token) => BlenderPackageStreams.WriteVector4Async(stream,
                new BlenderPackagePrimaryColors(primitive, primaryColor), token);
        var color = readDocumentGeometry && primaryColor is null ? null :
            AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "color"), Float32Name, 4, vertexCount, writeColors);

        var uv = new List<BlenderPackageStreamManifest>(
            readDocumentGeometry ? 0 : 1 + primitive.AdditionalTextureCoordinates.Count);
        if (!readDocumentGeometry)
        {
            uv.Add(AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "uv0"), Float32Name, 2, vertexCount,
                (stream, token) => BlenderPackageStreams.WriteTextureCoordinatesAsync(stream, vertices, token)));
        }

        for (var set = 0; set < primitive.AdditionalTextureCoordinates.Count; set++)
        {
            var values = primitive.AdditionalTextureCoordinates[set].Values;
            RequireParallel(values.Count, vertexCount, "texture-coordinate set " + Invariant(set + 1), label);
            if (!readDocumentGeometry)
            {
                uv.Add(AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "uv" + Invariant(set + 1)), Float32Name,
                    2, vertexCount, (stream, token) => BlenderPackageStreams.WriteVector2Async(stream, values, token)));
            }
        }

        BlenderPackageStreamManifest? tangent = null;
        if (primitive.Tangents is { } tangents)
        {
            var values = tangents.Values;
            RequireParallel(values.Count, vertexCount, "tangent basis", label);
            if (!readDocumentGeometry)
            {
                tangent = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "tangent"), Float32Name, 4, vertexCount,
                    (stream, token) => BlenderPackageStreams.WriteVector4Async(stream, values, token));
            }
        }

        var indexStream = readDocumentGeometry ? null :
            AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "indices"), Int32Name, 1, indices.Count,
                (stream, token) => BlenderPackageStreams.WriteInt32Async(stream, indices, token));

        BlenderPackageFacesManifest? faces = null;
        if (!readDocumentGeometry && primitive.Faces is { } faceList)
        {
            var sizes = faceList.FaceSizes;
            var corners = faceList.CornerIndices;
            var sizeStream = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "faces.sizes"), Int32Name, 1,
                sizes.Count,
                (stream, token) => BlenderPackageStreams.WriteInt32Async(stream, sizes, token));
            var cornerStream = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "faces.corners"), Int32Name, 1,
                corners.Count,
                (stream, token) => BlenderPackageStreams.WriteInt32Async(stream, corners, token));
            faces = new BlenderPackageFacesManifest(faceList.FaceCount, faceList.CornerCount, sizeStream, cornerStream);
        }

        BlenderPackagePointsManifest? points = null;
        if (primitive.PointIndices is { } pointIndices)
        {
            var values = pointIndices.Values;
            RequireParallel(values.Count, vertexCount, "point indices", label);
            if (!readDocumentGeometry)
            {
                var pointStream = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "points"), Int32Name, 1,
                    values.Count,
                    (stream, token) => BlenderPackageStreams.WriteInt32Async(stream, values, token));
                points = new BlenderPackagePointsManifest(pointIndices.PointCount, pointStream);
            }
        }

        BlenderPackageInfluencesManifest? influenceManifest = null;
        if (influences is { } skin)
        {
            if (skin.InfluencesPerVertex <= 0)
            {
                Fail("The " + label + " declares a nonpositive influence stride.");
            }

            var expected = checked(vertexCount * skin.InfluencesPerVertex);
            var joints = skin.JointIndices;
            var weights = skin.Weights;
            RequireParallel(joints.Count, expected, "skin joint indices", label);
            RequireParallel(weights.Count, expected, "skin weights", label);
            var jointStream = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "skin.joints"), Int32Name,
                skin.InfluencesPerVertex, vertexCount,
                (stream, token) => BlenderPackageStreams.WriteInt32Async(stream, joints, token));
            var weightStream = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, "skin.weights"), Float32Name,
                skin.InfluencesPerVertex, vertexCount,
                (stream, token) => BlenderPackageStreams.WriteSingleAsync(stream, weights, token));
            influenceManifest =
                new BlenderPackageInfluencesManifest(skin.InfluencesPerVertex, jointStream, weightStream);
        }

        var normalInfluences = BlenderPackageNormalInfluencesMapper.Map(primitive, normalPaletteSize, meshIndex,
            primitiveIndex, entries, token);

        var morphs = new List<BlenderPackageMorphManifest>(primitive.MorphTargets.Count);
        for (var targetIndex = 0; targetIndex < primitive.MorphTargets.Count; targetIndex++)
        {
            var target = primitive.MorphTargets[targetIndex];
            var prefix = "morph_" + Index4(targetIndex);
            var targetLabel = label + " morph target " + Invariant(targetIndex);
            BlenderPackageStreamManifest? deltas = null;
            BlenderPackageStreamManifest? absolute = null;
            string form;
            if (target.AbsolutePositions is { } absolutePositions)
            {
                if (target.PositionDeltas.Count != 0)
                {
                    Fail("The " + targetLabel + " combines absolute positions with position deltas.");
                }

                RequireParallel(absolutePositions.Count, vertexCount, "absolute morph positions", targetLabel);
                absolute = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, prefix + ".positions"), Float32Name,
                    3, vertexCount,
                    (stream, token) => BlenderPackageStreams.WriteVector3Async(stream, absolutePositions, token));
                form = "absolute";
            }
            else
            {
                var positionDeltas = target.PositionDeltas;
                RequireParallel(positionDeltas.Count, vertexCount, "morph position deltas", targetLabel);
                deltas = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, prefix + ".deltas"), Float32Name, 3,
                    vertexCount,
                    (stream, token) => BlenderPackageStreams.WriteVector3Async(stream, positionDeltas, token));
                form = "relative";
            }

            BlenderPackageStreamManifest? normals = null;
            if (target.NormalDeltas is { } normalDeltas)
            {
                RequireParallel(normalDeltas.Count, vertexCount, "morph normal deltas", targetLabel);
                normals = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, prefix + ".normals"), Float32Name, 3,
                    vertexCount,
                    (stream, token) => BlenderPackageStreams.WriteVector3Async(stream, normalDeltas, token));
            }

            BlenderPackageStreamManifest? tangentDeltas = null;
            if (target.TangentDeltas is { } tangentDeltaValues)
            {
                RequireParallel(tangentDeltaValues.Count, vertexCount, "morph tangent deltas", targetLabel);
                tangentDeltas = AddPacked(entries, StreamPath(meshIndex, primitiveIndex, prefix + ".tangents"),
                    Float32Name, 3, vertexCount,
                    (stream, token) => BlenderPackageStreams.WriteVector3Async(stream, tangentDeltaValues, token));
            }

            morphs.Add(new BlenderPackageMorphManifest(target.Name, form, deltas, absolute, normals, tangentDeltas));
        }

        var attributes = new List<BlenderPackageAttributeManifest>(primitive.Attributes.Count);
        for (var attributeIndex = 0; attributeIndex < primitive.Attributes.Count; attributeIndex++)
        {
            var stream = primitive.Attributes[attributeIndex];
            var componentType = Name(stream.ComponentType);
            var path = StreamPath(meshIndex, primitiveIndex, "attr_" + Index4(attributeIndex));
            entries.Add(new BlenderPackageEntry(path, (destination, token) => stream.WriteToAsync(destination, token),
                false));
            var manifest = new BlenderPackageStreamManifest(path, componentType, stream.Components, stream.Count,
                stream.ByteStride, stream.ByteLength);
            attributes.Add(new BlenderPackageAttributeManifest(stream.Name, stream.Semantic, Name(stream.Domain),
                componentType,
                stream.Components, stream.Count, stream.ByteStride, stream.Normalized, Name(stream.ColorSpace),
                Name(stream.ColorSpaceProvenance), stream.ColorSpaceEvidence, manifest));
        }

        if (entries.Count > firstEntry)
        {
            entries[^1] = entries[^1] with { EndsPrimitive = true };
        }
        var provenance = primitive.NormalProvenance is { } normalProvenance
            ? new BlenderPackageNormalProvenanceManifest(Name(normalProvenance.Kind), normalProvenance.RuleId)
            : null;
        return new BlenderPackagePrimitiveManifest(primitive.Name, primitive.MaterialIndex, Name(primitive.Purpose),
            Name(primitive.NormalMode), provenance, vertexCount, indices.Count, indices.Count / 3,
            Name(primaryColor is null ? primitive.ColorEncoding : BlendPrimaryColor.Encoding(primaryColor)),
            Name(primaryColor?.ColorSpace ?? SceneColorSpace.Unknown),
            Name(primaryColor?.ColorSpaceProvenance ?? SceneValueProvenance.Unknown),
            primitive.PrimaryColorAttributeIndex, position, normal, color, uv.AsReadOnly(), tangent,
            indexStream, faces, points, influenceManifest, morphs.AsReadOnly(), attributes.AsReadOnly(),
            primitive.ExtrasJson)
        {
            NormalInfluences = normalInfluences
        };
    }

    /// <summary>Plans one tightly packed four-byte-component stream and returns its manifest.</summary>
    /// <param name="entries">The ordered stream plan to append to.</param>
    /// <param name="path">The archive entry path.</param>
    /// <param name="componentType">The scalar type name, float32 or int32.</param>
    /// <param name="components">Scalars per tuple.</param>
    /// <param name="count">The number of tuples.</param>
    /// <param name="write">The deferred write of the buffer.</param>
    /// <returns>The manifest describing the planned entry.</returns>
    private static BlenderPackageStreamManifest AddPacked(List<BlenderPackageEntry> entries, string path,
        string componentType,
        int components, int count, Func<Stream, CancellationToken, ValueTask> write)
    {
        entries.Add(new BlenderPackageEntry(path, write, false));
        var stride = components * 4;
        return new BlenderPackageStreamManifest(path, componentType, components, count, stride, (long)count * stride);
    }

    /// <summary>Rejects a buffer whose length does not match its declared domain.</summary>
    /// <param name="actual">The buffer length.</param>
    /// <param name="expected">The required length.</param>
    /// <param name="what">The buffer's role.</param>
    /// <param name="label">The owning element.</param>
    /// <exception cref="InvalidDataException">The lengths differ.</exception>
    private static void RequireParallel(int actual, int expected, string what, string label)
    {
        if (actual != expected)
        {
            Fail("The " + label + " " + what + " has " + Invariant(actual) + " entries; " + Invariant(expected) +
                 " are required.");
        }
    }
}
