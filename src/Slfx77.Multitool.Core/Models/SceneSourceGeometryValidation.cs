using System.Collections.ObjectModel;
using System.Numerics;
using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks source topology and attribute domains without triangulating, welding or interpreting raw values.</summary>
internal static class SceneSourceGeometryValidation
{
    /// <summary>The maximum number of source attribute streams retained by one primitive.</summary>
    internal const int MaximumAttributeStreams = 256;

    /// <summary>The aggregate byte budget for source attribute streams attached to one primitive.</summary>
    internal const long MaximumAttributeBytes = 512L * 1024 * 1024;

    /// <summary>Snapshots attribute references under count and aggregate-byte limits; each stream already owns its data.</summary>
    /// <param name="attributes">The source sequence to retain without reordering or merging equal labels.</param>
    /// <returns>An independent read-only list sharing only immutable stream objects.</returns>
    /// <exception cref="ArgumentException">A stream is null or a declared primitive budget is exceeded.</exception>
    internal static ReadOnlyCollection<SceneAttributeStream> CopyAttributes(
        IEnumerable<SceneAttributeStream> attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var copy = new List<SceneAttributeStream>();
        long bytes = 0;
        foreach (var stream in attributes)
        {
            if (stream is null)
            {
                throw new ArgumentException("A source attribute cannot be null.", nameof(attributes));
            }

            if (copy.Count == MaximumAttributeStreams || (bytes += stream.ByteLength) > MaximumAttributeBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(attributes),
                    "Source attributes exceed the primitive budget.");
            }

            copy.Add(stream);
        }

        return copy.AsReadOnly();
    }

    /// <summary>Checks explicitly shared source-point declarations without inferring domains from equal counts or positions.</summary>
    /// <param name="mesh">One mesh whose primitive structures and finite vertex positions have already been validated.</param>
    /// <param name="cancellationToken">Cancels between primitives and during referenced-point traversal.</param>
    /// <exception cref="InvalidDataException">One domain declares conflicting sizes or positions for the same source index.</exception>
    /// <remarks>
    ///     Domain IDs compare ordinally and have no meaning outside this mesh. Storage grows with referenced
    ///     points, never with a potentially sparse declared PointCount; other vertex attributes may differ across seams.
    /// </remarks>
    internal static void ValidatePointDomains(SceneMesh mesh, CancellationToken cancellationToken)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var positions = new Dictionary<(string Domain, int Point), Vector3>();
        foreach (var primitive in mesh.Primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (primitive.PointIndices is not { SourceDomainId: { } domain } points)
            {
                continue;
            }

            if (counts.TryGetValue(domain, out var count) && count != points.PointCount)
            {
                Fail("Primitives sharing a source point domain must declare the same point count.");
            }

            counts.TryAdd(domain, points.PointCount);
            for (var index = 0; index < points.Values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var key = (domain, points.Values[index]);
                var position = primitive.Vertices[index].Position;
                if (positions.TryGetValue(key, out var previous) && previous != position)
                {
                    Fail("Vertices sharing a source point domain and index must retain the same position.");
                }

                positions.TryAdd(key, position);
            }
        }
    }

    /// <summary>Validates exact source domains and rejects unlowered source forms at the existing legacy consumer boundary.</summary>
    /// <param name="primitive">The primitive and its reader-supplied triangulation.</param>
    /// <param name="requireLegacyInterpretation">Whether only the existing portable geometry form is admitted.</param>
    /// <param name="cancellationToken">Cancellation checked throughout source index and attribute traversal.</param>
    /// <param name="retainVertexAttributes">Whether ordinary admission retains only auxiliary vertex-domain streams.</param>
    /// <exception cref="InvalidDataException">An index, parallel domain or interpretation is unsupported.</exception>
    internal static void Validate(ScenePrimitive primitive, bool requireLegacyInterpretation,
        CancellationToken cancellationToken, bool retainVertexAttributes = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(primitive.Purpose))
        {
            Fail("Unknown source primitive purpose.");
        }

        if (primitive.NormalProvenance is { } provenance &&
            provenance.Kind == SceneNormalProvenanceKind.Flat != (primitive.NormalMode == SceneNormalMode.Flat))
        {
            Fail("Normal provenance and the primitive normal mode must agree.");
        }

        if (primitive.Faces is { } faces)
        {
            for (var index = 0; index < faces.CornerCount; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                RequireIndex(faces.CornerIndices[index], primitive.Vertices.Count, "source face corner vertex");
            }
        }

        if (primitive.PointIndices is { } points)
        {
            if (points.Values.Count != primitive.Vertices.Count)
            {
                Fail("Source point indices must match the complete primitive vertex domain.");
            }

            var positions = new Dictionary<int, Vector3>();
            for (var index = 0; index < points.Values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var point = points.Values[index];
                var position = primitive.Vertices[index].Position;
                if (positions.TryGetValue(point, out var previous) && previous != position)
                {
                    Fail("Vertices with the same source point identity must retain the same position.");
                }

                positions.TryAdd(point, position);
            }
        }

        foreach (var stream in primitive.Attributes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (retainVertexAttributes && stream.Domain != SceneAttributeDomain.Vertex)
            {
                Fail("Auxiliary vertex-channel admission requires an explicit vertex domain.");
            }

            stream.ValidateFiniteValues(cancellationToken);
            var expected = stream.Domain switch
            {
                SceneAttributeDomain.Vertex => primitive.Vertices.Count,
                SceneAttributeDomain.Point => primitive.PointIndices?.PointCount,
                SceneAttributeDomain.Face => primitive.Faces?.FaceCount,
                SceneAttributeDomain.FaceCorner => primitive.Faces?.CornerCount,
                _ => null
            };
            if (expected is null || stream.Count != expected.Value)
            {
                Fail(
                    "Source attribute counts must match an explicitly declared vertex, point, face or face-corner domain.");
            }
        }

        if (primitive.PrimaryColorAttributeIndex is { } primaryColor)
        {
            RequireIndex(primaryColor, primitive.Attributes.Count, "primary color attribute");
            var color = primitive.Attributes[primaryColor];
            if (color.Domain is not (SceneAttributeDomain.Vertex or SceneAttributeDomain.Point))
            {
                Fail("A primary color attribute requires a vertex or explicitly mapped point domain.");
            }

            if (color.Components is not (3 or 4))
            {
                Fail("A primary color attribute requires RGB or RGBA components.");
            }

            if (color.ComponentType != SceneAttributeComponentType.Float32 &&
                (color.ComponentType == SceneAttributeComponentType.Float64 || !color.Normalized))
            {
                Fail("A primary color attribute requires Float32 or normalized integer storage.");
            }
        }

        if (requireLegacyInterpretation && (primitive.Faces is not null || primitive.PointIndices is not null ||
                                            (primitive.Attributes.Count != 0 && !retainVertexAttributes) ||
                                            primitive.PrimaryColorAttributeIndex is not null ||
                                            primitive.Purpose != ScenePrimitivePurpose.Render ||
                                            primitive.NormalProvenance is not null))
        {
            Fail("Source geometry requires explicit lowering before legacy scene validation or pose evaluation.");
        }
    }
}
