using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers an explicitly identified primary source color stream into glTF linear FLOAT colors.</summary>
internal static class ModelGltfVertexColors
{
    /// <summary>The fixed bound on one newly allocated vertex-major Vector4 color array.</summary>
    internal const long MaximumColorBytes = 256L * 1024 * 1024;

    /// <summary>The stable storage feature identity, independent of the selected attribute's source label.</summary>
    internal const string StorageFeatureId = "vertex-colors/storage";

    /// <summary>The separate shading feature that requires material and decoded texture evidence.</summary>
    internal const string ShadingFeatureId = "vertex-colors/shading";

    /// <summary>Admits exact stream identity, representation, color space and visible values without allocating output colors.</summary>
    /// <param name="primitive">The retained immutable source geometry; no input is modified.</param>
    /// <param name="meshIndex">The exact containing mesh index for fidelity identity.</param>
    /// <param name="primitiveIndex">The primitive's exact ordinal within that mesh.</param>
    /// <param name="cancellationToken">Cancels metadata checks and visible tuple traversal.</param>
    /// <returns>Storage admission and a separate pending shading row, with Colors always null.</returns>
    /// <exception cref="ArgumentNullException">The primitive is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A fidelity identity index is negative.</exception>
    /// <exception cref="OperationCanceledException">Planning is canceled.</exception>
    /// <remarks>
    ///     Only explicit vertex or point mappings are interpreted. Unknown space and nonfinite samples
    ///     remain unsupported. Finite out-of-range components require output clipping with explicit degraded evidence;
    ///     original source values remain unchanged. Planning performs no image decoding or proportional output allocation.
    /// </remarks>
    internal static ModelGltfVertexColorResult Plan(ScenePrimitive primitive, int meshIndex, int primitiveIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        ArgumentOutOfRangeException.ThrowIfNegative(meshIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(primitiveIndex);
        cancellationToken.ThrowIfCancellationRequested();
        if (primitive.PrimaryColorAttributeIndex is not { } index)
        {
            return new ModelGltfVertexColorResult(null, null, primitive.ColorEncoding, null, null, null);
        }

        var target = new SceneElementRef(SceneElementKind.Primitive, meshIndex, primitiveIndex);
        if (index < 0 || index >= primitive.Attributes.Count)
        {
            return Unsupported(index, target, "colors.attribute-index",
                "The primary color attribute index is outside the retained attribute list.");
        }

        var stream = primitive.Attributes[index];
        var pointDomain = stream.Domain == SceneAttributeDomain.Point;
        if (stream.Domain != SceneAttributeDomain.Vertex && !pointDomain)
        {
            return Unsupported(index, target, "colors.attribute-domain",
                "Primary colors require a vertex or explicitly mapped point domain.");
        }

        if ((pointDomain && (primitive.PointIndices is null ||
                             primitive.PointIndices.Values.Count != primitive.Vertices.Count)) ||
            stream.Count != (pointDomain ? primitive.PointIndices?.PointCount : primitive.Vertices.Count))
        {
            return Unsupported(index, target, "colors.attribute-count",
                "The primary color tuples do not match the explicit source element domain.");
        }

        if (stream.Components is not (3 or 4) || (stream.ComponentType != SceneAttributeComponentType.Float32 &&
                                                  (stream.ComponentType == SceneAttributeComponentType.Float64 ||
                                                   !stream.Normalized)))
        {
            return Unsupported(index, target, "colors.attribute-storage",
                "Primary colors require RGB/RGBA Float32 or normalized integer storage.");
        }

        if (stream.ColorSpace == SceneColorSpace.Unknown)
        {
            return Unsupported(index, target, "colors.space-unknown",
                "The primary color stream has no declared transfer function; linear or sRGB interpretation cannot be inferred.");
        }

        if ((long)primitive.Vertices.Count * 16 > MaximumColorBytes)
        {
            return Unsupported(index, target, "colors.output-budget",
                "The primary color output exceeds its 256 MiB per-primitive color-array budget.");
        }

        var clippedVertices = 0;
        long clippedComponents = 0;
        double maximumChange = 0;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var color = ReadSourceColor(primitive, vertex);
            if (!FiniteColor(color))
            {
                return Unsupported(index, target, "colors.nonfinite",
                    "A visible primary color component is nonfinite; no replacement value is invented.");
            }

            var clipped = Vector4.Clamp(color, Vector4.Zero, Vector4.One);
            var changed = CountChangedComponents(color, clipped);
            if (changed == 0)
            {
                continue;
            }

            clippedVertices++;
            clippedComponents += changed;
            maximumChange = Math.Max(maximumChange, MaximumComponentChange(color, clipped));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var description =
            FormattableString.Invariant(
                $"Attribute {index}, {stream.Domain} domain, {stream.ComponentType}, {stream.ColorSpace} space ({stream.ColorSpaceProvenance} provenance). ") +
            (stream.ColorSpace == SceneColorSpace.Srgb
                ? "RGB uses the sRGB EOTF and float32 storage; alpha is unchanged. Integer normalization and float32 rounding are explicit representation conversions."
                : "Declared linear RGB and unchanged alpha use float32 storage; normalized integers are converted without interpreting them as sRGB.");
        ModelFidelityRow storage;
        if (clippedComponents > 0)
        {
            description =
                FormattableString.Invariant(
                    $"Attribute {index}, {stream.Domain} domain, {stream.ComponentType}, {stream.ColorSpace} space ({stream.ColorSpaceProvenance} provenance). ") +
                FormattableString.Invariant(
                    $"Output RGBA is clipped to [0,1] before RGB transfer conversion: {clippedComponents} component occurrences across {clippedVertices} visible vertices; maximum absolute source-component change {maximumChange:R}. ") +
                "Counts include repeated point tuples once per visible vertex. " +
                (stream.ColorSpace == SceneColorSpace.Srgb
                    ? "Clipped RGB then uses the sRGB EOTF; alpha has no transfer conversion. "
                    : "Clipped linear RGB and alpha use float32 storage. ") +
                "Original source vertices and attribute bytes remain unchanged in the input document; their raw layout and unclipped values are not preserved by GLB COLOR_0. This is storage loss, not a rendering-equivalence bound.";
            storage = new ModelFidelityRow(target, StorageFeatureId, ModelFidelityOutcome.Degraded,
                "colors.unit-range-clipped", description,
                new ModelFidelityBounds("normalized source RGBA clipping", "source-component", 0, maximumChange));
        }
        else
        {
            storage = new ModelFidelityRow(target, StorageFeatureId, ModelFidelityOutcome.Converted,
                stream.ColorSpace == SceneColorSpace.Srgb ? "colors.srgb-float32" : "colors.linear-float32",
                description);
        }

        return new ModelGltfVertexColorResult(index, null, SceneColorEncoding.FloatingPoint, null, storage,
            PendingShading(target),
            clippedVertices, clippedComponents, maximumChange);
    }

    /// <summary>Produces owned vertex-major linear FLOAT colors from an admitted explicitly selected source stream.</summary>
    /// <param name="primitive">The retained source primitive, including exact point mapping when applicable.</param>
    /// <param name="meshIndex">The containing mesh's exact fidelity index.</param>
    /// <param name="primitiveIndex">The primitive's exact fidelity index.</param>
    /// <param name="cancellationToken">Cancels admission, allocation preparation and each emitted vertex.</param>
    /// <returns>
    ///     The same independent storage/shading evidence as Plan, with applied colors only for supported explicit
    ///     selection.
    /// </returns>
    /// <exception cref="ArgumentNullException">The primitive is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A fidelity identity index is negative.</exception>
    /// <exception cref="OperationCanceledException">Conversion is canceled; no partially filled color array is returned.</exception>
    /// <remarks>
    ///     No source geometry or attribute bytes are changed. The caller must clear the consumed primary-stream
    ///     binding when composing lowered geometry; successful storage conversion does not resolve the pending shading row.
    /// </remarks>
    internal static ModelGltfVertexColorResult Apply(ScenePrimitive primitive, int meshIndex, int primitiveIndex,
        CancellationToken cancellationToken = default)
    {
        var plan = Plan(primitive, meshIndex, primitiveIndex, cancellationToken);
        if (!plan.IsSupported || plan.SourceAttributeIndex is not { } index)
        {
            return plan;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var stream = primitive.Attributes[index];
        var colors = new Vector4[primitive.Vertices.Count];
        for (var vertex = 0; vertex < colors.Length; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var color = Vector4.Clamp(ReadSourceColor(primitive, vertex), Vector4.Zero, Vector4.One);
            colors[vertex] = stream.ColorSpace == SceneColorSpace.Srgb
                ? new Vector4(ToLinear(color.X), ToLinear(color.Y), ToLinear(color.Z), color.W)
                : color;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfVertexColorResult(index, colors, plan.ColorEncoding, null, plan.StorageFidelity,
            plan.ShadingFidelity,
            plan.ClippedVertexCount, plan.ClippedComponentCount, plan.MaximumSourceComponentChange);
    }

    /// <summary>Builds an explicit storage limitation while preserving separate unresolved shading evidence.</summary>
    /// <param name="index">The selected source attribute ordinal, including a malformed ordinal when reporting its limitation.</param>
    /// <param name="target">The exact primitive identity.</param>
    /// <param name="code">The invariant storage-admission reason.</param>
    /// <param name="description">The concrete unsupported interpretation.</param>
    /// <returns>A result with no output colors and no permission to apply a guessed fallback.</returns>
    private static ModelGltfVertexColorResult Unsupported(int index, SceneElementRef target, string code,
        string description)
    {
        return new ModelGltfVertexColorResult(index, null, SceneColorEncoding.FloatingPoint, code,
            new ModelFidelityRow(target, StorageFeatureId, ModelFidelityOutcome.Degraded, code, description),
            PendingShading(target));
    }

    /// <summary>Names the independent material/texture measurement that storage conversion cannot establish.</summary>
    /// <param name="target">The exact primitive identity.</param>
    /// <returns>A pending row with no assumed approximation bound.</returns>
    private static ModelFidelityRow PendingShading(SceneElementRef target)
    {
        return new ModelFidelityRow(target, ShadingFeatureId, null, "colors.shading-pending",
            "The source-space multiplication discrepancy requires the applicable material and decoded texture values; storage conversion does not establish a shading bound.");
    }

    /// <summary>
    ///     Reads the selected admitted source tuple through its exact vertex or point mapping without converting its
    ///     color space.
    /// </summary>
    /// <param name="primitive">The immutable primitive whose primary stream has already passed Plan admission.</param>
    /// <param name="vertex">An in-range visible vertex ordinal, independent of its source point identity.</param>
    /// <returns>The same normalized source-space RGBA values consumed by FLOAT color emission.</returns>
    /// <exception cref="InvalidOperationException">No primary source stream was selected.</exception>
    /// <remarks>
    ///     This internal reader requires admitted storage and tuple mappings; it neither clips values nor substitutes
    ///     legacy colors.
    /// </remarks>
    internal static Vector4 ReadSourceColor(ScenePrimitive primitive, int vertex)
    {
        var index = primitive.PrimaryColorAttributeIndex ??
                    throw new InvalidOperationException("No primary color stream was selected.");
        var stream = primitive.Attributes[index];
        var tuple = stream.Domain == SceneAttributeDomain.Point ? primitive.PointIndices!.Values[vertex] : vertex;
        return ReadColor(stream, tuple);
    }

    /// <summary>Reads one RGB/RGBA tuple using explicit scalar encoding, leaving absent alpha opaque.</summary>
    /// <param name="stream">The admitted RGB/RGBA source stream.</param>
    /// <param name="tuple">The exact source element ordinal.</param>
    /// <returns>Normalized source-space color components; no transfer function has been applied.</returns>
    private static Vector4 ReadColor(SceneAttributeStream stream, int tuple)
    {
        var bytes = stream.GetTupleBytes(tuple);
        var size = stream.ComponentByteSize;
        return new Vector4(ReadComponent(bytes, stream.ComponentType),
            ReadComponent(bytes[size..], stream.ComponentType),
            ReadComponent(bytes[(size * 2)..], stream.ComponentType),
            stream.Components == 4 ? ReadComponent(bytes[(size * 3)..], stream.ComponentType) : 1);
    }

    /// <summary>Normalizes an explicitly admitted integer or retains a Float32 sample without guessing from source labels.</summary>
    /// <param name="bytes">The little-endian component bytes at the beginning of a tuple slice.</param>
    /// <param name="type">The admitted exact scalar type.</param>
    /// <returns>The float32 normalized source-space sample; signed negatives remain negative for range admission.</returns>
    /// <exception cref="InvalidDataException">An unadmitted scalar type reaches this internal conversion.</exception>
    private static float ReadComponent(ReadOnlySpan<byte> bytes, SceneAttributeComponentType type)
    {
        return type switch
        {
            SceneAttributeComponentType.Int8 => (float)Math.Max(unchecked((sbyte)bytes[0]) / 127d, -1),
            SceneAttributeComponentType.UInt8 => bytes[0] / 255f,
            SceneAttributeComponentType.Int16 => (float)Math.Max(BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32767d,
                -1),
            SceneAttributeComponentType.UInt16 => BinaryPrimitives.ReadUInt16LittleEndian(bytes) / 65535f,
            SceneAttributeComponentType.Int32 => (float)Math.Max(
                BinaryPrimitives.ReadInt32LittleEndian(bytes) / (double)int.MaxValue, -1),
            SceneAttributeComponentType.UInt32 => (float)(BinaryPrimitives.ReadUInt32LittleEndian(bytes) /
                                                          (double)uint.MaxValue),
            SceneAttributeComponentType.Int64 => (float)Math.Max(
                BinaryPrimitives.ReadInt64LittleEndian(bytes) / (double)long.MaxValue, -1),
            SceneAttributeComponentType.UInt64 => (float)(BinaryPrimitives.ReadUInt64LittleEndian(bytes) /
                                                          (double)ulong.MaxValue),
            SceneAttributeComponentType.Float32 => BinaryPrimitives.ReadSingleLittleEndian(bytes),
            _ => throw new InvalidDataException("The primary color scalar type was not admitted.")
        };
    }

    /// <summary>Rejects nonfinite source values before output clipping or transfer conversion.</summary>
    /// <param name="color">The normalized source-space tuple.</param>
    /// <returns>True when every RGBA component is finite.</returns>
    private static bool FiniteColor(Vector4 color)
    {
        return float.IsFinite(color.X) && float.IsFinite(color.Y) && float.IsFinite(color.Z) && float.IsFinite(color.W);
    }

    /// <summary>Counts component occurrences changed by unit-range clipping of one visible vertex.</summary>
    /// <param name="source">The finite normalized source tuple.</param>
    /// <param name="clipped">Its unit-range output tuple before RGB transfer conversion.</param>
    /// <returns>The number of changed RGBA components, from zero through four.</returns>
    private static int CountChangedComponents(Vector4 source, Vector4 clipped)
    {
        return (source.X != clipped.X ? 1 : 0) + (source.Y != clipped.Y ? 1 : 0) +
               (source.Z != clipped.Z ? 1 : 0) + (source.W != clipped.W ? 1 : 0);
    }

    /// <summary>Measures clipping in source-component units using double arithmetic for all finite float32 inputs.</summary>
    /// <param name="source">The finite normalized source tuple.</param>
    /// <param name="clipped">Its unit-range output tuple before RGB transfer conversion.</param>
    /// <returns>The maximum absolute RGBA component change, excluding shading and transfer-function errors.</returns>
    private static double MaximumComponentChange(Vector4 source, Vector4 clipped)
    {
        return Math.Max(Math.Max(Math.Abs((double)source.X - clipped.X), Math.Abs((double)source.Y - clipped.Y)),
            Math.Max(Math.Abs((double)source.Z - clipped.Z), Math.Abs((double)source.W - clipped.W)));
    }

    /// <summary>Applies the standard sRGB electro-optical transfer function to one admitted unit-range color sample.</summary>
    /// <param name="sample">The normalized source sRGB component; alpha never passes through this function.</param>
    /// <returns>The linear float32 component after the linear toe or power branch.</returns>
    internal static float ToLinear(float sample)
    {
        return (float)(sample <= 0.04045f ? sample / 12.92d : Math.Pow((sample + 0.055d) / 1.055d, 2.4d));
    }
}
