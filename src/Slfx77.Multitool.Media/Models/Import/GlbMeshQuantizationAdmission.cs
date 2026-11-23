using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Admits quantized mesh declarations and semantic encodings before the existing schema reader expands samples.</summary>
/// <remarks>
///     Validation follows the KHR_mesh_quantization attribute tables. The existing accessor reader owns sample
///     normalization, sparse replacement and buffer bounds; existing node, skin and material readers retain dequantization
///     transforms. This admission pass neither decodes channels nor changes their stored normalization or transforms.
/// </remarks>
internal static class GlbMeshQuantizationAdmission
{
    /// <summary>The typeless extension declared through the root's used and required lists.</summary>
    internal const string ExtensionName = "KHR_mesh_quantization";

    /// <summary>Rejects undeclared quantization, invalid semantic layouts and unrepresented morph channels.</summary>
    /// <param name="root">Borrowed glTF JSON after collection and accessor allocation admission.</param>
    /// <param name="cancellationToken">Cancels extension, primitive, target and attribute traversal.</param>
    /// <exception cref="InvalidDataException">Declarations, indices, attribute encodings or vertex alignment are malformed.</exception>
    /// <exception cref="NotSupportedException">A morph attribute cannot be represented by the shared morph contract.</exception>
    internal static void Validate(JsonElement root, CancellationToken cancellationToken)
    {
        var used = IsDeclared(root, "extensionsUsed", cancellationToken);
        var required = IsDeclared(root, "extensionsRequired", cancellationToken);
        if (used != required)
        {
            throw new InvalidDataException(
                "KHR_mesh_quantization must occur in both extensionsUsed and extensionsRequired.");
        }

        root.TryGetProperty("accessors", out var accessors);
        foreach (var mesh in GlbJson.Array(root, "meshes"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var primitive in GlbJson.Array(mesh, "primitives"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var attributes = primitive.GetProperty("attributes");
                var position = GetAccessor(accessors, attributes.GetProperty("POSITION"));
                var count = position.GetProperty("count").GetInt32();
                ValidateAttributes(root, accessors, attributes, required, false, count, cancellationToken);
                foreach (var target in GlbJson.Array(primitive, "targets"))
                {
                    ValidateAttributes(root, accessors, target, required, true, count, cancellationToken);
                }
            }
        }
    }

    /// <summary>Reads a typeless declaration once without treating a used-only extension as optional behavior.</summary>
    /// <param name="root">The borrowed document root.</param>
    /// <param name="list">The root used or required extension list.</param>
    /// <param name="cancellationToken">Cancels each bounded declaration visit.</param>
    /// <returns>Whether the quantization extension occurs exactly once.</returns>
    /// <exception cref="InvalidDataException">The quantization declaration is repeated.</exception>
    private static bool IsDeclared(JsonElement root, string list, CancellationToken cancellationToken)
    {
        var found = false;
        foreach (var extension in GlbJson.Array(root, list))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (extension.GetString() != ExtensionName)
            {
                continue;
            }

            if (found)
            {
                throw new InvalidDataException("KHR_mesh_quantization cannot be repeated in an extension list.");
            }

            found = true;
        }

        return found;
    }

    /// <summary>Checks the semantic table for each borrowed base or morph accessor without materializing samples.</summary>
    /// <param name="root">The complete document used to resolve referenced buffer views.</param>
    /// <param name="accessors">The admitted accessor array.</param>
    /// <param name="attributes">A primitive attribute map or one morph target map.</param>
    /// <param name="quantized">Whether both root declarations enable quantized encodings.</param>
    /// <param name="morph">Whether channels contain deltas rather than base attributes.</param>
    /// <param name="vertexCount">The exact position domain shared by all base and morph attributes.</param>
    /// <param name="cancellationToken">Cancels each attribute visit.</param>
    private static void ValidateAttributes(JsonElement root, JsonElement accessors, JsonElement attributes,
        bool quantized, bool morph, int vertexCount, CancellationToken cancellationToken)
    {
        foreach (var attribute in attributes.EnumerateObject())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var semantic = attribute.Name;
            if (morph && semantic is not ("POSITION" or "NORMAL" or "TANGENT"))
            {
                throw new NotSupportedException(
                    $"Morph attribute '{semantic}' is not represented by SceneMorphTarget.");
            }

            var texture = semantic.StartsWith("TEXCOORD_", StringComparison.Ordinal);
            if (semantic is not ("POSITION" or "NORMAL" or "TANGENT") && !texture)
            {
                continue;
            }

            var accessor = GetAccessor(accessors, attribute.Value);
            var expectedShape = texture ? "VEC2" : semantic == "TANGENT" && !morph ? "VEC4" : "VEC3";
            if (accessor.GetProperty("type").GetString() != expectedShape ||
                accessor.GetProperty("count").GetInt32() != vertexCount)
            {
                throw new InvalidDataException(
                    $"glTF {semantic} must use {expectedShape} and match the primitive's vertex count.");
            }

            var component = accessor.GetProperty("componentType").GetInt32();
            var normalized = GlbJson.Bool(accessor, "normalized");
            var floating = component == 5126 && !normalized;
            var signed = component is 5120 or 5122;
            var unsigned = component is 5121 or 5123;
            var valid = semantic switch
            {
                "POSITION" => floating || (quantized && (signed || (!morph && unsigned))),
                "NORMAL" or "TANGENT" => floating || (quantized && signed && normalized),
                _ => floating || (unsigned && normalized) || (quantized && (signed || unsigned))
            };
            if (!valid)
            {
                throw new InvalidDataException(
                    $"glTF {semantic} uses an invalid or undeclared quantized component encoding.");
            }

            if (quantized)
            {
                ValidateAlignment(root, accessor, expectedShape, component);
            }
        }
    }

    /// <summary>Resolves a source accessor without permitting negative, fractional or out-of-range identities.</summary>
    /// <param name="accessors">The original accessor array, never a decoded copy.</param>
    /// <param name="reference">A semantic's exact accessor index.</param>
    /// <returns>The borrowed object at the admitted index.</returns>
    /// <exception cref="InvalidDataException">The reference does not identify an accessor object.</exception>
    private static JsonElement GetAccessor(JsonElement accessors, JsonElement reference)
    {
        if (accessors.ValueKind != JsonValueKind.Array || !reference.TryGetInt32(out var index) || index < 0 ||
            index >= accessors.GetArrayLength() || accessors[index].ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A glTF mesh attribute must reference an existing accessor object.");
        }

        return accessors[index];
    }

    /// <summary>Checks vertex alignment even when a buffer view omits its optional GPU target declaration.</summary>
    /// <param name="root">The document containing referenced buffer views.</param>
    /// <param name="accessor">A validated base or morph attribute encoding.</param>
    /// <param name="shape">Its expected vector dimensions.</param>
    /// <param name="component">Its admitted float or byte/short component type.</param>
    /// <exception cref="InvalidDataException">
    ///     Offsets, effective stride or declared buffer usage cannot represent aligned
    ///     vertices.
    /// </exception>
    /// <remarks>
    ///     Sparse-only accessors have no base view to align; the schema reader validates their tightly packed
    ///     replacement values separately. This check does not infer or insert missing padding into source storage.
    /// </remarks>
    private static void ValidateAlignment(JsonElement root, JsonElement accessor, string shape, int component)
    {
        if (!accessor.TryGetProperty("bufferView", out var reference))
        {
            return;
        }

        var view = GlbJson.At(root, "bufferViews", reference.GetInt32());
        var componentBytes = component == 5126 ? 4 : component is 5122 or 5123 ? 2 : 1;
        var elementBytes = componentBytes * (shape == "VEC2" ? 2 : shape == "VEC3" ? 3 : 4);
        var accessorOffset = GlbJson.Int(accessor, "byteOffset", 0);
        var bufferOffset = GlbJson.Int(view, "byteOffset", 0);
        var stride = GlbJson.Int(view, "byteStride", elementBytes);
        if (accessorOffset < 0 || (accessorOffset & 3) != 0 || bufferOffset < 0 || bufferOffset % componentBytes != 0 ||
            stride < elementBytes || (stride & 3) != 0 ||
            (view.TryGetProperty("target", out var target) && target.GetInt32() != 34962))
        {
            throw new InvalidDataException(
                "Quantized mesh attributes require aligned vertex offsets and four-byte element strides.");
        }
    }
}
