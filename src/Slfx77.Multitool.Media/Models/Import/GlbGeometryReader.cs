using System.Globalization;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Copies source-indexed glTF geometry, placements and complete skin palettes without pose baking.</summary>
internal static class GlbGeometryReader
{
    /// <summary>Copies reusable mesh definitions once, retaining source order and authored morph defaults.</summary>
    internal static IReadOnlyList<SceneMesh> ReadMeshes(GlbImportContext context)
    {
        var result = new List<SceneMesh>(context.Model.LogicalMeshes.Count);
        foreach (var mesh in context.Model.LogicalMeshes)
        {
            context.Check();
            var json = GlbJson.At(context.Root, "meshes", mesh.LogicalIndex);
            var primitives = new List<ScenePrimitive>(mesh.Primitives.Count);
            foreach (var primitive in mesh.Primitives)
            {
                primitives.Add(ReadPrimitive(primitive, GlbJson.At(json, "primitives", primitive.LogicalIndex), json,
                    context));
            }

            result.Add(new SceneMesh(mesh.Name ?? "", primitives, GlbJson.Metadata(json, mesh.LogicalIndex, context),
                GlbJson.Weights(json, context)));
        }

        return result;
    }

    /// <summary>Preserves local matrices or explicit TRS, children, reusable mesh indices and node weight overrides.</summary>
    internal static IReadOnlyList<SceneNode> ReadNodes(GlbImportContext context)
    {
        var result = new List<SceneNode>(context.Model.LogicalNodes.Count);
        foreach (var json in GlbJson.Array(context.Root, "nodes"))
        {
            context.Check();
            var name = GlbJson.Name(json, "");
            var children = GlbJson.Array(json, "children").Select(static value => value.GetInt32()).ToArray();
            var mesh = json.TryGetProperty("mesh", out var meshIndex) ? meshIndex.GetInt32() : (int?)null;
            var skin = json.TryGetProperty("skin", out var skinIndex) ? skinIndex.GetInt32() : (int?)null;
            var extras = GlbJson.Metadata(json, result.Count, context);
            var weights = GlbJson.Weights(json, context);
            var presentation = GlbNativePresentationReader.ReadNode(json, context);
            var visible = GlbNodeVisibilityReader.Read(json);
            var camera = json.TryGetProperty("camera", out var cameraIndex) ? cameraIndex.GetInt32() : (int?)null;
            if (json.TryGetProperty("matrix", out var matrix))
            {
                result.Add(new SceneNode(name, Matrix(matrix), children, mesh, extras, skin, presentation, weights,
                    camera) { Visible = visible });
            }
            else
            {
                var rotation = GlbJson.Vector4(json, "rotation", new Vector4(0, 0, 0, 1));
                result.Add(new SceneNode(name, new SceneTrs(GlbJson.Vector3(json, "translation", Vector3.Zero),
                        new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W),
                        GlbJson.Vector3(json, "scale", Vector3.One)),
                    children, mesh, extras, skin, presentation, weights, camera) { Visible = visible });
            }
        }

        return result;
    }

    /// <summary>Copies every skin joint and authored inverse bind matrix, including explicit identity defaults.</summary>
    internal static IReadOnlyList<SceneSkin> ReadSkins(GlbImportContext context)
    {
        var result = new List<SceneSkin>(context.Model.LogicalSkins.Count);
        foreach (var skin in context.Model.LogicalSkins)
        {
            context.Check();
            context.Budget.Add(checked(skin.JointsCount * 136L));
            var joints = new int[skin.JointsCount];
            var matrices = new Matrix4x4[skin.JointsCount];
            var json = GlbJson.At(context.Root, "skins", skin.LogicalIndex);
            var binds = json.TryGetProperty("inverseBindMatrices", out var index)
                ? context.Model.LogicalAccessors[index.GetInt32()].AsArrayOf<Matrix4x4>()
                : null;
            if (binds is not null && binds.Count != joints.Length)
            {
                throw new InvalidDataException("Skin inverse bind count does not match its joint palette.");
            }

            for (var joint = 0; joint < joints.Length; joint++)
            {
                context.Check(joint);
                joints[joint] = json.GetProperty("joints")[joint].GetInt32();
                matrices[joint] = binds?[joint] ?? Matrix4x4.Identity;
            }

            result.Add(new SceneSkin(skin.Name ?? "", joints, matrices,
                json.TryGetProperty("skeleton", out var root) ? root.GetInt32() : null,
                GlbJson.Metadata(json, skin.LogicalIndex, context)));
        }

        return result;
    }

    /// <summary>Copies triangle lists, strips and fans without welding, pruning influences or changing morph order.</summary>
    /// <param name="primitive">The validated source primitive retaining its complete vertex domain.</param>
    /// <param name="json">Original primitive metadata and material bindings.</param>
    /// <param name="mesh">Original mesh metadata providing ordered morph target labels.</param>
    /// <param name="context">The import's shared budget and cancellation state.</param>
    /// <returns>Owned triangle geometry with unchanged vertex attributes and complete source topology.</returns>
    private static ScenePrimitive ReadPrimitive(MeshPrimitive primitive, JsonElement json, JsonElement mesh,
        GlbImportContext context)
    {
        context.Check();
        if (primitive.DrawPrimitiveType is not (PrimitiveType.TRIANGLES or PrimitiveType.TRIANGLE_STRIP
            or PrimitiveType.TRIANGLE_FAN))
        {
            throw new NotSupportedException(
                $"glTF {primitive.DrawPrimitiveType} topology is not represented by triangle scene primitives.");
        }

        var attributeDescriptors = GlbVertexAttributeReader.ReadDescriptors(json, context);
        foreach (var attribute in primitive.VertexAccessors.Keys)
        {
            context.Check();
            if (attribute.StartsWith("TEXCOORD_", StringComparison.Ordinal) &&
                !IsNumberedAttribute(attribute, "TEXCOORD_"))
            {
                throw new InvalidDataException(
                    $"Texture-coordinate semantic '{attribute}' must have a canonical nonnegative index.");
            }

            if (attribute is not ("POSITION" or "NORMAL" or "TANGENT" or "COLOR_0") &&
                !IsNumberedAttribute(attribute, "TEXCOORD_") &&
                !IsNumberedAttribute(attribute, "JOINTS_") && !IsNumberedAttribute(attribute, "WEIGHTS_") &&
                !GlbVertexAttributeReader.IsDeclared(attributeDescriptors, attribute))
            {
                throw new NotSupportedException(
                    $"glTF vertex attribute '{attribute}' is not represented by the scene vertex contract.");
            }
        }

        if (primitive.Material is { } material)
        {
            if (material.FindChannel("ClearCoatNormal")?.Texture is not null &&
                material.FindChannel("Normal")?.Texture is null &&
                (primitive.GetVertexAccessor("NORMAL") is null ||
                 primitive.GetVertexAccessor("TANGENT") is null))
            {
                throw new InvalidDataException(
                    "A glTF clearcoat normal texture requires NORMAL and TANGENT attributes or a base normal texture.");
            }

            foreach (var channel in material.Channels)
            {
                context.Check();
                if (channel.Texture is null)
                {
                    continue;
                }

                var semantic = "TEXCOORD_" +
                               (channel.TextureTransform?.TextureCoordinateOverride ?? channel.TextureCoordinate)
                               .ToString(CultureInfo.InvariantCulture);
                if (primitive.GetVertexAccessor(semantic) is null)
                {
                    throw new InvalidDataException(
                        $"Textured glTF primitive is missing its selected {semantic} attribute.");
                }
            }
        }

        var positionAccessor = primitive.GetVertexAccessor("POSITION") ??
                               throw new InvalidDataException("A glTF triangle primitive has no POSITION accessor.");
        var normalAccessor = primitive.GetVertexAccessor("NORMAL");
        var positions = positionAccessor.AsVector3Array();
        var normals = normalAccessor?.AsVector3Array();
        var uv = primitive.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array();
        var colorAccessor = primitive.GetVertexAccessor("COLOR_0");
        var colors3 = colorAccessor?.Dimensions == DimensionType.VEC3 ? colorAccessor.AsVector3Array() : null;
        var colors4 = colorAccessor?.Dimensions == DimensionType.VEC4 ? colorAccessor.AsVector4Array() : null;
        var tangents = primitive.GetVertexAccessor("TANGENT")?.AsVector4Array();
        var indices = primitive.IndexAccessor?.AsIndexArray();
        var count = positions.Count;
        var attributes = GlbVertexAttributeReader.Read(primitive, attributeDescriptors, count, context);
        context.Budget.Add(checked(count * (96L + (tangents is null ? 0 : 32))));
        var triangles = GlbTriangleIndices.Create(primitive.DrawPrimitiveType, indices, count,
            context.Budget, context.CancellationToken);
        var additionalCoordinates = ReadAdditionalCoordinates(primitive, count, context);
        var vertices = new SceneVertex[count];
        for (var vertex = 0; vertex < count; vertex++)
        {
            context.Check(vertex);
            var color = colors4?[vertex] ?? (colors3 is null ? Vector4.One : new Vector4(colors3[vertex], 1));
            vertices[vertex] = new SceneVertex(positions[vertex], normals?[vertex] ?? Vector3.Zero, color,
                uv?[vertex] ?? Vector2.Zero);
        }

        var morphs = ReadMorphs(primitive, mesh, count, context);
        var encoding = colorAccessor?.Encoding switch
        {
            EncodingType.UNSIGNED_BYTE => SceneColorEncoding.UnsignedByteNormalized,
            EncodingType.UNSIGNED_SHORT => SceneColorEncoding.UnsignedShortNormalized,
            _ => SceneColorEncoding.FloatingPoint
        };
        return new ScenePrimitive("", vertices, triangles,
            primitive.Material?.LogicalIndex ?? context.Model.LogicalMaterials.Count,
            encoding, morphs, GlbJson.Metadata(json, primitive.LogicalIndex, context),
            ReadInfluences(primitive, count, context),
            tangents is null ? null : new SceneTangents(Copy(tangents, context)), additionalCoordinates,
            normalAccessor is null ? SceneNormalMode.Flat : SceneNormalMode.Vertex) { Attributes = attributes };
    }

    /// <summary>Copies every consecutive authored UV set after UV0 without inventing missing intermediate attributes.</summary>
    /// <param name="primitive">The validated source attributes in their original vertex domain.</param>
    /// <param name="vertexCount">The required count shared by every attribute.</param>
    /// <param name="context">Import budgets and cancellation retained through each owned copy.</param>
    /// <returns>Owned UV1 and later sets, or an empty collection when none are authored.</returns>
    /// <exception cref="InvalidDataException">The numbered domain has a gap or a mismatched vertex count.</exception>
    private static SceneTextureCoordinates[] ReadAdditionalCoordinates(MeshPrimitive primitive, int vertexCount,
        GlbImportContext context)
    {
        var count = primitive.VertexAccessors.Keys.Count(static name =>
            name.StartsWith("TEXCOORD_", StringComparison.Ordinal));
        if (count == 0)
        {
            return [];
        }

        context.Budget.Add(checked(count * 64L + (count - 1L) * vertexCount * 16L));
        var result = new SceneTextureCoordinates[count - 1];
        for (var set = 0; set < count; set++)
        {
            context.Check();
            var semantic = "TEXCOORD_" + set.ToString(CultureInfo.InvariantCulture);
            var accessor = primitive.GetVertexAccessor(semantic) ??
                           throw new InvalidDataException(
                               "Texture-coordinate sets must be consecutive from TEXCOORD_0.");
            if (accessor.Count != vertexCount)
            {
                throw new InvalidDataException("Texture-coordinate sets must match the exact primitive vertex domain.");
            }

            if (set > 0)
            {
                result[set - 1] = new SceneTextureCoordinates(Copy(accessor.AsVector2Array(), context),
                    context.CancellationToken);
            }
        }

        return result;
    }

    /// <summary>Copies all ordered position, normal and tangent deltas; absent position deltas mean an exact zero vector.</summary>
    private static List<SceneMorphTarget> ReadMorphs(MeshPrimitive primitive, JsonElement mesh, int vertexCount,
        GlbImportContext context)
    {
        var result = new List<SceneMorphTarget>(primitive.MorphTargetsCount);
        var names = mesh.TryGetProperty("extras", out var extras) && extras.ValueKind == JsonValueKind.Object &&
                    extras.TryGetProperty("targetNames", out var labels)
            ? labels
            : default;
        if (names.ValueKind != JsonValueKind.Undefined && names.GetArrayLength() != primitive.MorphTargetsCount)
        {
            throw new InvalidDataException("glTF targetNames must match the complete morph domain.");
        }

        for (var target = 0; target < primitive.MorphTargetsCount; target++)
        {
            context.Check();
            var attributes = primitive.GetMorphTargetAccessors(target);
            foreach (var attribute in attributes.Keys)
            {
                if (attribute is not ("POSITION" or "NORMAL" or "TANGENT"))
                {
                    throw new NotSupportedException(
                        $"Morph attribute '{attribute}' is not represented by SceneMorphTarget.");
                }
            }

            var positions = attributes.TryGetValue("POSITION", out var position) ? position.AsVector3Array() : null;
            var normals = attributes.TryGetValue("NORMAL", out var normal) ? normal.AsVector3Array() : null;
            var tangents = attributes.TryGetValue("TANGENT", out var tangent) ? tangent.AsVector3Array() : null;
            context.Budget.Add(
                checked(vertexCount * 24L * (1 + (normals is null ? 0 : 1) + (tangents is null ? 0 : 1))));
            result.Add(new SceneMorphTarget(
                names.ValueKind == JsonValueKind.Undefined ? "" : names[target].GetString() ?? "",
                positions is null ? new Vector3[vertexCount] : Copy(positions, context),
                normals is null ? null : Copy(normals, context), tangents is null ? null : Copy(tangents, context)));
        }

        return result;
    }

    /// <summary>Retains every numbered joint/weight set in vertex-major order, including zero-weight slots.</summary>
    private static SceneSkinInfluences? ReadInfluences(MeshPrimitive primitive, int vertexCount,
        GlbImportContext context)
    {
        var jointSets = primitive.VertexAccessors.Keys.Count(static name => IsNumberedAttribute(name, "JOINTS_"));
        var weightSets = primitive.VertexAccessors.Keys.Count(static name => IsNumberedAttribute(name, "WEIGHTS_"));
        if (jointSets == 0 && weightSets == 0)
        {
            return null;
        }

        if (jointSets != weightSets)
        {
            throw new InvalidDataException("Every glTF joint set requires its matching weight set.");
        }

        var stride = checked(jointSets * 4);
        var slots = checked(vertexCount * stride);
        context.Budget.Add(checked(slots * 16L));
        var joints = new int[slots];
        var weights = new float[slots];
        for (var set = 0; set < jointSets; set++)
        {
            context.Check();
            var suffix = set.ToString(CultureInfo.InvariantCulture);
            var jointAccessor = primitive.GetVertexAccessor("JOINTS_" + suffix);
            var weightAccessor = primitive.GetVertexAccessor("WEIGHTS_" + suffix);
            if (jointAccessor is null || weightAccessor is null)
            {
                throw new NotSupportedException("Noncontiguous glTF skin attribute sets are not supported.");
            }

            var sourceJoints = jointAccessor.AsVector4Array();
            var sourceWeights = weightAccessor.AsVector4Array();
            for (var vertex = 0; vertex < vertexCount; vertex++)
            {
                context.Check(vertex);
                var palette = sourceJoints[vertex];
                var contribution = sourceWeights[vertex];
                var offset = vertex * stride + set * 4;
                for (var slot = 0; slot < 4; slot++)
                {
                    var joint = palette[slot];
                    if (joint < 0 || joint > int.MaxValue || MathF.Truncate(joint) != joint)
                    {
                        throw new InvalidDataException("Invalid glTF joint palette index.");
                    }

                    joints[offset + slot] = checked((int)joint);
                    weights[offset + slot] = contribution[slot];
                }
            }
        }

        return new SceneSkinInfluences(stride, joints, weights);
    }

    /// <summary>Checks canonical numbered vertex semantics without accepting gaps through aliases or leading zeros.</summary>
    private static bool IsNumberedAttribute(string name, string prefix)
    {
        return name.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(name.AsSpan(prefix.Length),
                   NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index >= 0 &&
               name.AsSpan(prefix.Length).SequenceEqual(index.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Copies one accessor with bounded cancellation checks before the immutable contract takes its own copy.</summary>
    private static T[] Copy<T>(IReadOnlyList<T> source, GlbImportContext context)
    {
        var result = new T[source.Count];
        for (var index = 0; index < result.Length; index++)
        {
            context.Check(index);
            result[index] = source[index];
        }

        return result;
    }

    /// <summary>Retains column-major glTF matrix storage as the equivalent System.Numerics row-vector matrix.</summary>
    private static Matrix4x4 Matrix(JsonElement value)
    {
        if (value.GetArrayLength() != 16)
        {
            throw new InvalidDataException("A glTF matrix requires sixteen components.");
        }

        return new Matrix4x4(GlbJson.Finite(value[0]), GlbJson.Finite(value[1]), GlbJson.Finite(value[2]),
            GlbJson.Finite(value[3]),
            GlbJson.Finite(value[4]), GlbJson.Finite(value[5]), GlbJson.Finite(value[6]), GlbJson.Finite(value[7]),
            GlbJson.Finite(value[8]), GlbJson.Finite(value[9]), GlbJson.Finite(value[10]), GlbJson.Finite(value[11]),
            GlbJson.Finite(value[12]), GlbJson.Finite(value[13]), GlbJson.Finite(value[14]), GlbJson.Finite(value[15]));
    }
}
