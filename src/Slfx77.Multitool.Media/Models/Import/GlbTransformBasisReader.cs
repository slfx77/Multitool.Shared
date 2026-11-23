using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Reads finite affine post-transforms while retaining exact target-node and source-clip identities.</summary>
internal static class GlbTransformBasisReader
{
    /// <summary>Copies version-one bases from one already associated clip, without decomposing their matrices.</summary>
    /// <param name="clip">The validated clip envelope containing a nonempty bases collection.</param>
    /// <param name="context">Original node declarations, aggregate allocation budget and cancellation.</param>
    /// <returns>Owned constant post-transforms in authored order.</returns>
    /// <exception cref="InvalidDataException">A target is missing, repeated, matrix-authored, or a matrix is malformed.</exception>
    /// <exception cref="NotSupportedException">A basis declares unknown semantics.</exception>
    internal static IReadOnlyList<SceneTransformBasis> Read(JsonElement clip, GlbImportContext context)
    {
        if (!clip.TryGetProperty("bases", out var entries) || entries.ValueKind != JsonValueKind.Array ||
            entries.GetArrayLength() == 0)
        {
            throw new InvalidDataException("Native transform basis metadata requires a nonempty bases array.");
        }

        context.Budget.Add(checked(entries.GetArrayLength() * 160L));
        var result = new SceneTransformBasis[entries.GetArrayLength()];
        var seen = new HashSet<int>();
        var nodes = context.Root.TryGetProperty("nodes", out var sourceNodes) ? sourceNodes : default;
        for (var index = 0; index < result.Length; index++)
        {
            context.Check();
            var entry = entries[index];
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("A native transform basis must be an object.");
            }

            foreach (var field in entry.EnumerateObject())
            {
                if (field.Name is not ("node" or "postTransform"))
                {
                    throw new NotSupportedException($"Native transform basis field '{field.Name}' is not supported.");
                }
            }

            if (!entry.TryGetProperty("node", out var nodeValue) || nodeValue.ValueKind != JsonValueKind.Number ||
                !nodeValue.TryGetInt32(out var node) || node < 0 || nodes.ValueKind != JsonValueKind.Array ||
                node >= nodes.GetArrayLength() || !seen.Add(node))
            {
                throw new InvalidDataException(
                    "A native transform basis has a missing, invalid or duplicate target node.");
            }

            if (nodes[node].TryGetProperty("matrix", out _))
            {
                throw new InvalidDataException("A native transform basis requires a TRS-authored target node.");
            }

            if (!entry.TryGetProperty("postTransform", out var matrix))
            {
                throw new InvalidDataException("A native transform basis requires its postTransform matrix.");
            }

            result[index] = new SceneTransformBasis(node, Matrix(matrix));
        }

        return result;
    }

    /// <summary>Validates every numeric component and the exact affine homogeneous column.</summary>
    /// <param name="array">Sixteen Float32 values in row-vector matrix order.</param>
    /// <returns>The preserved finite affine matrix, including singular scale when authored.</returns>
    /// <exception cref="InvalidDataException">The matrix is incomplete, nonnumeric, nonfinite or projective.</exception>
    private static Matrix4x4 Matrix(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != 16)
        {
            throw new InvalidDataException("A native transform basis requires sixteen matrix components.");
        }

        Span<float> values = stackalloc float[16];
        for (var index = 0; index < values.Length; index++)
        {
            if (array[index].ValueKind != JsonValueKind.Number || !array[index].TryGetSingle(out var value) ||
                !float.IsFinite(value))
            {
                throw new InvalidDataException("A native transform basis requires finite numeric matrix components.");
            }

            values[index] = value;
        }

        var matrix = new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6],
            values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
        if (!SceneAffineTransform.IsFiniteAffine(matrix))
        {
            throw new InvalidDataException("A native transform basis must be exactly affine.");
        }

        return matrix;
    }
}
