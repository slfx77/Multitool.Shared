// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies primitive topology, attributes and morph positions using the unchanged output evidence.</summary>
internal static class BlendMeshFidelity
{
    private const double IntegerMorphLimit = 1 << 24;

    /// <summary>Appends indexed fidelity rows for primitive topology, vertex attributes, skin lanes and morph targets.</summary>
    /// <remarks>Uses emitted lane decisions and supplied displacement evidence; raw Granny weight groups stay pending.</remarks>
    internal static void AddMeshRows(ModelDocument document, double outputScale, double rootScale,
        BlendSkinLaneLowering lanes,
        IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> laneEvidence, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                var target = new SceneElementRef(SceneElementKind.Primitive, meshIndex, primitiveIndex);
                var (repeatedTriangles, repeatedPolygons) = CountRepeatedVertexFaces(primitive);
                var omitted = repeatedTriangles + repeatedPolygons;
                rows.Add(primitive.Faces is { } faces
                    ? Row(target, "topology", ModelFidelityOutcome.Exact, BlendReasonCodes.FacesNgon,
                        F(
                            $"{faces.FaceCount - omitted} retained source polygons created as n-gons{(primitive.PointIndices is { } points ? " welded by source point identity; the declared domain of " + points.PointCount.ToString(CultureInfo.InvariantCulture) + " points includes unused identities" : "")}; omitted faces have a separate fidelity row."))
                    : Row(target, "topology", ModelFidelityOutcome.Exact, BlendReasonCodes.Triangles,
                        F(
                            $"{primitive.Indices.Count / 3 - omitted} retained triangles from {primitive.Vertices.Count} source vertices{(primitive.PointIndices is null ? " created directly" : " welded by explicit source point identity, retaining unused point-domain size as metadata")}; omitted triangles have a separate fidelity row.")));
                if (omitted > 0)
                {
                    rows.Add(Row(target, "topology/degenerate", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.FacesRepeatVertex,
                        F(
                            $"{omitted} faces repeat a vertex, including {repeatedPolygons} polygons that may cover area. Blender omits them from native geometry and records the count in mt_degenerate_faces_omitted. Original ordered faces, corners and attribute bytes remain independently reconstructable in the version 1 source carrier; native geometry remains degraded.")));
                }

                rows.Add(Row(target, "topology/source", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.GeometrySourceCarrier,
                    "Original document indices, face sizes, ordered corners, point identities, source skin lanes, legacy colors and attribute declarations/bytes remain in the immutable source snapshot independently of native projection. Exact metadata retention is separate from native geometry fidelity."));
                rows.Add(Row(target, "uv/0", ModelFidelityOutcome.Exact, BlendReasonCodes.UvMap,
                    "Vertex texture coordinates as UV map uv0 with the V axis flipped once."));
                for (var set = 1; set <= primitive.AdditionalTextureCoordinates.Count; set++)
                {
                    rows.Add(Row(target, F($"uv/{set}"), ModelFidelityOutcome.Exact, BlendReasonCodes.UvMap,
                        F($"Additional texture-coordinate set {set} as UV map uv{set} with the V axis flipped once.")));
                }

                if (BlendPrimaryColor.Stream(primitive) is { } primaryColor)
                {
                    AddPrimaryColorRows(target, primitive, primaryColor, rows, cancellationToken);
                }
                else
                {
                    rows.Add(primitive.ColorEncoding switch
                    {
                        SceneColorEncoding.UnsignedByteNormalized => Row(target, "color/storage",
                            ModelFidelityOutcome.Exact, BlendReasonCodes.ColorByte,
                            "Eight-bit vertex colors stored as BYTE_COLOR with mt_color_space."),
                        SceneColorEncoding.FloatingPoint => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.ColorFloat,
                            "Floating-point vertex colors stored as FLOAT_COLOR with mt_color_space."),
                        _ => Row(target, "color/storage", ModelFidelityOutcome.Converted,
                            BlendReasonCodes.ColorEncoding,
                            "Sixteen-bit vertex colors widened to FLOAT_COLOR; float32 round-trips every 16-bit value and mt_color_encoding keeps the source encoding.")
                    });
                    rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ColorShadingGraph,
                        "Vertex-color shading multiplies in the declared color space through the sRGB curve node group."));
                }

                rows.Add(primitive.NormalMode == SceneNormalMode.Flat
                    ? Row(target, "normals", ModelFidelityOutcome.Exact, BlendReasonCodes.NormalsFlat,
                        "Flat shading; normals derive from each polygon.")
                    : Row(target, "normals", ModelFidelityOutcome.Exact, BlendReasonCodes.NormalsCustom,
                        F(
                            $"Authored normals ({primitive.NormalProvenance?.Kind.ToString() ?? "provenance undeclared"}{(primitive.NormalProvenance?.RuleId is { } rule ? ", " + Clip(rule) : "")}) set as custom normals and kept exactly in the corner attribute mt_source_normal.")));
                if (primitive.Tangents is not null)
                {
                    rows.Add(Row(target, "tangents", ModelFidelityOutcome.Metadata, BlendReasonCodes.TangentsAttribute,
                        "Authored tangents carried as the named attribute mt_source_tangent; Blender derives shading tangents from the UV map."));
                }

                for (var attribute = 0; attribute < primitive.Attributes.Count; attribute++)
                {
                    var stream = primitive.Attributes[attribute];
                    var (outcome, reason, type) = ClassifyAttribute(stream);
                    rows.Add(Row(target, F($"attributes/{attribute}"), outcome, reason,
                        F(
                            $"Attribute '{Clip(stream.Name)}' ({Clip(stream.Semantic)}, {stream.Domain}, {stream.ComponentType} x{stream.Components}{(stream.Normalized ? " normalized" : "")}, {stream.Count} tuples) as {type}.")));
                }

                if (primitive.Purpose != ScenePrimitivePurpose.Render)
                {
                    rows.Add(Row(target, "purpose", ModelFidelityOutcome.Metadata, BlendReasonCodes.PrimitivePurpose,
                        F(
                            $"Purpose {primitive.Purpose} kept in the manifest and mt_native; the geometry is created as an ordinary mesh object.")));
                }

                if (primitive.SkinInfluences is { } influences)
                {
                    if (influences.Granny2FourWeightBytes is not null)
                    {
                        rows.Add(BlendNativeFidelity.Pending(target, "skin/vertexGroups",
                            "Original raw four-byte groups require complete native position and normal comparison before their emitted grouping can be assessed."));
                        rows.Add(BlendNativeFidelity.Pending(target, "skin/weightSum",
                            "Original raw weights require complete comparison against native grouping and modifier normalization; ordinary near-one weight admission does not establish this source arithmetic."));
                    }
                    else
                    {
                        rows.Add(Row(target, "skin/vertexGroups", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.SkinVertexGroups,
                            F($"{influences.InfluencesPerVertex} influence lanes per vertex as vertex-group weights.")));
                        var lowered = lanes.Primitive(meshIndex, primitiveIndex);
                        rows.Add(BlendSkinFidelity.WeightSumRow(target, primitive, lowered?.Emitted ?? influences, cancellationToken));
                        if (lowered is { IsLowered: true })
                        {
                            rows.Add(BlendSkinFidelity.LaneLoweringRow(target, primitive, lowered,
                                laneEvidence.GetValueOrDefault((meshIndex, primitiveIndex)),
                                outputScale, rootScale));
                        }
                    }
                }

                for (var targetIndex = 0; targetIndex < primitive.MorphTargets.Count; targetIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var morph = primitive.MorphTargets[targetIndex];
                    var morphTarget = new SceneElementRef(SceneElementKind.MorphTarget, meshIndex, primitiveIndex,
                        targetIndex);
                    rows.Add(MorphPositionRow(morphTarget, primitive, morph, cancellationToken));
                    if (morph.NormalDeltas is not null)
                    {
                        rows.Add(Row(morphTarget, "normals", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.MorphNormalDeltas,
                            "Authored normal deltas have no shape-key carrier; Blender recomputes shape-key normals."));
                    }

                    if (morph.TangentDeltas is not null)
                    {
                        rows.Add(Row(morphTarget, "tangents", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.MorphTangentDeltas,
                            "Authored tangent deltas have no shape-key carrier."));
                    }
                }
            }
        }
    }

    /// <summary>Classifies an attribute by component storage, tuple size and normalization for a Blender named attribute.</summary>
    /// <returns>The outcome, reason code and destination type description, or the unsupported-storage explanation.</returns>
    private static (ModelFidelityOutcome, string, string) ClassifyAttribute(SceneAttributeStream stream)
    {
        return (stream.ComponentType, stream.Components) switch
        {
            (SceneAttributeComponentType.Float32, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT"),
            (SceneAttributeComponentType.Float32, 2) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT2"),
            (SceneAttributeComponentType.Float32, 3) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT_VECTOR"),
            (SceneAttributeComponentType.Float32, 4) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "FLOAT_COLOR"),
            (SceneAttributeComponentType.Int32, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT"),
            (SceneAttributeComponentType.Int32, 2) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT32_2D"),
            (SceneAttributeComponentType.Int8, 1) => (ModelFidelityOutcome.Exact, BlendReasonCodes.AttributeNamed,
                "INT8"),
            (SceneAttributeComponentType.UInt8, 4) when stream.Normalized => (ModelFidelityOutcome.Exact,
                BlendReasonCodes.AttributeNamed, "BYTE_COLOR"),
            (SceneAttributeComponentType.UInt8 or SceneAttributeComponentType.Int16
                or SceneAttributeComponentType.UInt16, 1) =>
                (ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened,
                    "INT (widened without changing values)"),
            (SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16, 2) =>
                (ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened,
                    "INT32_2D (widened without changing values)"),
            _ => (ModelFidelityOutcome.Degraded, BlendReasonCodes.AttributeUnrepresentable,
                "no Blender attribute type; the stream stays in the package only")
        };
    }

    /// <summary>Reports morph positions as unchanged absolute coordinates, exact integral sums or bounded float32 sums.</summary>
    /// <remarks>Relative positions scan the base and delta components with cancellation; absolute positions need no sum.</remarks>
    private static ModelFidelityRow MorphPositionRow(SceneElementRef target, ScenePrimitive primitive,
        SceneMorphTarget morph,
        CancellationToken cancellationToken)
    {
        if (morph.AbsolutePositions is not null)
        {
            return Row(target, "positions", ModelFidelityOutcome.Exact, BlendReasonCodes.MorphAbsolute,
                F($"Absolute positions of '{Clip(morph.Name)}' become shape-key coordinates unchanged."));
        }

        if (IsIntegerSum(primitive.Vertices, morph.PositionDeltas, cancellationToken))
        {
            return Row(target, "positions", ModelFidelityOutcome.Converted, BlendReasonCodes.MorphRelativeInteger,
                F($"Integer base positions and deltas of '{Clip(morph.Name)}' below 2^24 sum exactly in float32."));
        }

        return Row(target, "positions", ModelFidelityOutcome.Approximated, BlendReasonCodes.MorphRelativeSum,
            F(
                $"Deltas of '{Clip(morph.Name)}' added to the base in float32; a correctly rounded sum is within 0.5 ulp per component."),
            BlendFidelityBounds.Morph(BlendFidelityBounds.MorphMaximumUlp));
    }

    /// <summary>Whether every base position and delta is integral and every sum stays below 2^24 in magnitude.</summary>
    private static bool IsIntegerSum(IReadOnlyList<SceneVertex> vertices, IReadOnlyList<Vector3> deltas,
        CancellationToken cancellationToken)
    {
        if (deltas.Count != vertices.Count)
        {
            return false;
        }

        for (var index = 0; index < vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var position = vertices[index].Position;
            var delta = deltas[index];
            if (!IsIntegerComponent(position.X, delta.X) || !IsIntegerComponent(position.Y, delta.Y) ||
                !IsIntegerComponent(position.Z, delta.Z))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Tests that both float inputs are integral and their double-precision sum has magnitude below 2^24.</summary>
    private static bool IsIntegerComponent(float position, float delta)
    {
        double basis = position, change = delta;
        return basis == Math.Floor(basis) && change == Math.Floor(change) &&
               Math.Abs(basis + change) < IntegerMorphLimit;
    }

    /// <summary>Reports the attribute stream a primitive names as its primary color.</summary>
    /// <param name="target">The primitive.</param>
    /// <param name="primitive">The validated primitive.</param>
    /// <param name="stream">The primary color stream.</param>
    /// <param name="rows">The rows to append to.</param>
    /// <param name="cancellationToken">Cancellation checked while scanning samples.</param>
    /// <remarks>
    ///     Storage mirrors <see cref="BlendPrimaryColor.Encoding" /> and <c>_write_colors</c> in
    ///     <c>Python/import_model.py</c>; shading mirrors <c>_vertex_color_key</c>: a Linear stream multiplies directly and an
    ///     Srgb stream in the display-encoded space. Unknown gets the same display-encoded multiplication as legacy vertex
    ///     colors, which for a declared stream is a guess, so it is reported. The sRGB curve group clamps its input at zero,
    ///     so
    ///     a negative or non-finite visible sample loses its value there. The attribute is also kept unchanged as its own
    ///     named attribute (its <c>attributes/</c> row).
    /// </remarks>
    private static void AddPrimaryColorRows(SceneElementRef target, ScenePrimitive primitive,
        SceneAttributeStream stream,
        List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        var source =
            F(
                $"Primary color attribute {primitive.PrimaryColorAttributeIndex} ({stream.ComponentType}{(stream.Normalized ? " normalized" : "")} x{stream.Components}, {stream.Domain} domain, {stream.ColorSpace} space)");
        rows.Add(stream.ComponentType switch
        {
            SceneAttributeComponentType.UInt8 => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                BlendReasonCodes.ColorByte,
                source + " stored as BYTE_COLOR with its exact bytes; mt_color_space keeps the declared space."),
            SceneAttributeComponentType.Float32 => Row(target, "color/storage", ModelFidelityOutcome.Exact,
                BlendReasonCodes.ColorFloat,
                source + " stored as FLOAT_COLOR unchanged; mt_color_space keeps the declared space."),
            _ when BlendPrimaryColor.RoundTrips(stream.ComponentType) => Row(target, "color/storage",
                ModelFidelityOutcome.Converted,
                BlendReasonCodes.ColorEncoding,
                source + " normalized to FLOAT_COLOR; float32 recovers every stored value."),
            _ => Row(target, "color/storage", ModelFidelityOutcome.Approximated, BlendReasonCodes.ColorEncoding,
                source +
                " normalized to FLOAT_COLOR, rounding to float32 (at most 2^-24 relative); the named attribute keeps the raw integers.",
                BlendFidelityBounds.Color(BlendPrimaryColor.Float32Rounding))
        });
        if (stream.ColorSpace == SceneColorSpace.Unknown)
        {
            rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Degraded, BlendReasonCodes.ColorSpaceUnknown,
                source +
                " declares no color space; the importer multiplies it in the display-encoded space, as it does legacy vertex colors, which is a guess for a declared stream."));
            return;
        }

        if (stream.ColorSpace == SceneColorSpace.Srgb)
        {
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if (vertex % 4096 == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var sample = BlendPrimaryColor.Read(primitive, stream, vertex);
                if (sample.X >= 0 && sample.Y >= 0 && sample.Z >= 0 && float.IsFinite(sample.X) &&
                    float.IsFinite(sample.Y) && float.IsFinite(sample.Z))
                {
                    continue;
                }

                rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ColorShadingClamped,
                    F(
                        $"{source}: vertex {vertex} has a negative or non-finite RGB component, which the sRGB curve node group clamps at zero; the stored value is kept.")));
                return;
            }
        }

        rows.Add(Row(target, "color/shading", ModelFidelityOutcome.Exact, BlendReasonCodes.ColorShadingGraph,
            stream.ColorSpace == SceneColorSpace.Linear
                ? source + ": vertex-color shading multiplies the declared linear values directly."
                : source +
                  ": vertex-color shading multiplies in the declared sRGB space through the sRGB curve node group."));
    }

    /// <summary>
    ///     Counts faces whose corners repeat a Blender vertex: a point when the primitive declares point indices,
    ///     otherwise a vertex. Mirrors <c>_faces_without_repeated_vertices</c> in <c>Python/import_model.py</c>.
    /// </summary>
    /// <returns>The repeated triangles and the repeated faces with more than three corners.</returns>
    private static (int Triangles, int Polygons) CountRepeatedVertexFaces(ScenePrimitive primitive)
    {
        var points = primitive.PointIndices?.Values;

        // <summary>Maps a primitive vertex index to its explicit point identity, or keeps the vertex index when unwelded.</summary>
        int Vertex(int index)
        {
            return points is null ? index : points[index];
        }

        int triangles = 0, polygons = 0;
        if (primitive.Faces is { } faces)
        {
            var start = 0;
            var seen = new HashSet<int>();
            foreach (var size in faces.FaceSizes)
            {
                seen.Clear();
                var repeats = false;
                for (var corner = start; corner < start + size; corner++)
                {
                    repeats |= !seen.Add(Vertex(faces.CornerIndices[corner]));
                }

                if (repeats)
                {
                    if (size == 3)
                    {
                        triangles++;
                    }
                    else
                    {
                        polygons++;
                    }
                }

                start += size;
            }

            return (triangles, polygons);
        }

        var indices = primitive.Indices;
        for (var corner = 0; corner + 2 < indices.Count; corner += 3)
        {
            int a = Vertex(indices[corner]), b = Vertex(indices[corner + 1]), c = Vertex(indices[corner + 2]);
            if (a == b || b == c || a == c)
            {
                triangles++;
            }
        }

        return (triangles, polygons);
    }
}
