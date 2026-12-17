using SharpGLTF.Schema2;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Expands glTF triangle topology while preserving source vertex identity and degenerate triangles.</summary>
internal static class GlbTriangleIndices
{
    /// <summary>Validates and budgets a complete triangle index domain before allocating its normalized copy.</summary>
    /// <param name="topology">An explicit triangle list, strip or fan; other draw modes remain unsupported.</param>
    /// <param name="source">Borrowed original indices, or null for consecutive source vertices.</param>
    /// <param name="vertexCount">The complete unchanged source vertex count.</param>
    /// <param name="budget">The import budget charged for both construction and retained index copies.</param>
    /// <param name="cancellationToken">Cancellation checked before allocation and throughout index validation and expansion.</param>
    /// <returns>Owned index triples retaining fan anchoring and alternating strip winding, including degenerate triples.</returns>
    /// <exception cref="NotSupportedException">The draw mode is not triangle geometry.</exception>
    /// <exception cref="InvalidDataException">Counts, source indices, expansion size or decoded budget are invalid.</exception>
    /// <exception cref="OperationCanceledException">Import is canceled before a complete result is returned.</exception>
    internal static int[] Create(PrimitiveType topology, IReadOnlyList<uint>? source, int vertexCount,
        GlbImportBudget budget, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (vertexCount < 0)
        {
            throw new InvalidDataException("A glTF primitive has a negative vertex count.");
        }

        var count = source?.Count ?? vertexCount;
        var expandedCount = topology switch
        {
            PrimitiveType.TRIANGLES when count % 3 == 0 => count,
            PrimitiveType.TRIANGLE_STRIP or PrimitiveType.TRIANGLE_FAN when count >= 3 => (count - 2L) * 3,
            PrimitiveType.TRIANGLES or PrimitiveType.TRIANGLE_STRIP or PrimitiveType.TRIANGLE_FAN =>
                throw new InvalidDataException(
                    "The glTF index count cannot form complete triangles in its authored topology."),
            _ => throw new NotSupportedException(
                $"glTF {topology} topology is not represented by triangle scene primitives.")
        };
        if (expandedCount > Array.MaxLength)
        {
            throw new InvalidDataException("The glTF triangle expansion exceeds the native index array domain.");
        }

        budget.Add(checked(expandedCount * 8));
        if (source is not null)
        {
            for (var index = 0; index < count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (source[index] >= (uint)vertexCount)
                {
                    throw new InvalidDataException("A glTF triangle index is outside its source vertex domain.");
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = new int[(int)expandedCount];
        if (topology == PrimitiveType.TRIANGLES)
        {
            for (var index = 0; index < result.Length; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                result[index] = source is null ? index : (int)source[index];
            }
        }
        else
        {
            for (var triangle = 0; triangle < count - 2; triangle++)
            {
                if ((triangle & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var first = topology == PrimitiveType.TRIANGLE_FAN ? 0 :
                    (triangle & 1) == 0 ? triangle : triangle + 2;
                var middle = triangle + 1;
                var last = topology == PrimitiveType.TRIANGLE_FAN || (triangle & 1) == 0 ? triangle + 2 : triangle;
                var output = triangle * 3;
                result[output] = source is null ? first : (int)source[first];
                result[output + 1] = source is null ? middle : (int)source[middle];
                result[output + 2] = source is null ? last : (int)source[last];
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
