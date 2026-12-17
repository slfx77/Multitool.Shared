using System.Buffers;
using System.Numerics;
using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>
///     Restores indexed matrix keys and version-two raw Granny sources beside post-TRS bases, presentation clocks
///     and portable glTF channels.
/// </summary>
internal static class GlbNativeAnimationReader
{
    /// <summary>Reconstructs source clip order and merges only the explicitly associated standard animation.</summary>
    /// <param name="context">The admitted source graph, budget and cancellation scope.</param>
    /// <param name="standard">Portable clips in their exact glTF animation order.</param>
    /// <returns>Clips in original source order, retaining full matrix channels and presentation clocks.</returns>
    /// <exception cref="InvalidDataException">Indices, accessor shapes, durations or associations conflict.</exception>
    /// <exception cref="NotSupportedException">A protocol revision or interpolation semantic is unknown.</exception>
    internal static IReadOnlyList<SceneAnimation> Read(GlbImportContext context, IReadOnlyList<SceneAnimation> standard)
    {
        context.Check();
        var hasMatrices =
            GlbNativeMetadata.TryRead(context.Root, "multitoolMatrixAnimations", context, out var matrices);
        var matrixVersion = hasMatrices ? matrices.GetProperty("version").GetInt32() : 1;
        var hasPresentation = GlbNativeMetadata.TryRead(context.Root, "multitoolPresentationAnimations", context,
            out var presentation);
        var hasBases = GlbNativeMetadata.TryRead(context.Root, "multitoolTransformBases", context, out var bases);
        if (!hasMatrices && !hasPresentation && !hasBases)
        {
            return standard;
        }

        var matrixClips = hasMatrices ? Clips(matrices) : default;
        var presentationClips = hasPresentation ? Clips(presentation) : default;
        var basisClips = hasBases ? Clips(bases) : default;
        var count = checked(standard.Count + (hasPresentation ? presentationClips.GetArrayLength() : 0));
        if (hasMatrices)
        {
            foreach (var clip in matrixClips.EnumerateArray())
            {
                context.Check();
                RequireObject(clip);
                if (!clip.TryGetProperty("animation", out _))
                {
                    count = checked(count + 1);
                }
            }
        }

        if (hasBases)
        {
            count = checked(count + StandaloneBasisCount(basisClips, matrixClips, context));
        }

        if (count > context.Limits.MaximumCollectionCount)
        {
            throw new InvalidDataException("Native animation clips exceed the collection limit.");
        }

        // Source references, kind flags, result references and the final document's immutable reference copy.
        context.Budget.Add(checked(count * (hasBases ? 80L : 64L)));
        var slots = new JsonElement[count];
        var matrixSlots = new bool[count];
        var basisSlots = hasBases ? new JsonElement[count] : [];
        if (hasMatrices)
        {
            Assign(matrixClips, slots, matrixSlots, true, context);
        }

        if (hasPresentation)
        {
            Assign(presentationClips, slots, matrixSlots, false, context);
        }

        if (hasBases)
        {
            AssignBases(basisClips, slots, matrixSlots, basisSlots, context);
        }

        var result = new SceneAnimation[count];
        var standardIndex = 0;
        for (var index = 0; index < result.Length; index++)
        {
            context.Check();
            var clip = slots[index];
            if (clip.ValueKind == JsonValueKind.Undefined)
            {
                if (standardIndex >= standard.Count)
                {
                    throw new InvalidDataException("Native animation source clip indices contain a gap.");
                }

                result[index] = standard[standardIndex++];
                continue;
            }

            var isMatrix = matrixSlots[index];
            var isBasis = hasBases && basisSlots[index].ValueKind != JsonValueKind.Undefined;
            if (isMatrix && matrixVersion == 2)
            {
                RequireFields(clip,
                    ["clip", "name", "duration", "animation", "extras", "tracks", "clock", "sourcePolicy"]);
            }
            else if (isMatrix)
            {
                RequireFields(clip, ["clip", "name", "duration", "animation", "extras", "tracks"]);
            }
            else if (isBasis)
            {
                RequireFields(clip, ["clip", "name", "duration", "animation", "extras", "bases"]);
            }
            else
            {
                RequireFields(clip, ["clip", "name", "duration", "extras"]);
            }

            // Admit source text and its immutable metadata copies before decoding strings or serializing the envelope.
            AdmitMetadata(clip, context);
            var name = Required(clip, "name", JsonValueKind.String).GetString()!;
            var duration = Duration(clip, !isMatrix && !isBasis);
            if (clip.TryGetProperty("extras", out var extras))
            {
                RequireObject(extras);
            }

            var tracks = isMatrix ? ReadTracks(clip, context, matrixVersion) : [];
            var clock = isMatrix && matrixVersion == 2 ? GlbGrannySrtReader.Clock(clip, context) : null;
            var policy = isMatrix && matrixVersion == 2 ? GlbGrannySrtReader.ClipPolicy(clip, context) : null;
            var transformBases = isBasis ? GlbTransformBasisReader.Read(basisSlots[index], context) : [];
            SceneAnimation? portable = null;
            if (clip.TryGetProperty("animation", out var association))
            {
                var animation = Index(association, "animation");
                if ((!isMatrix && !isBasis) || animation != standardIndex || animation >= standard.Count)
                {
                    throw new InvalidDataException("Native animation association conflicts with source clip order.");
                }

                portable = standard[standardIndex++];
                if (clock is not null)
                {
                    throw new NotSupportedException(
                        "A native clip clock cannot be combined with unlowered standard channels.");
                }

                ValidateAssociation(clip, portable, animation, tracks, duration, context);
            }

            var metadata = portable?.ExtrasJson ?? GlbJson.Metadata(clip, index, context);
            if (portable is not null)
            {
                context.Budget.Add(checked((portable.MorphTracks.Count + portable.TransformTracks.Count +
                                            portable.PropertyTracks.Count) * 8L +
                                           (metadata?.Length ?? 0) * 8L));
            }

            result[index] = new SceneAnimation(name, portable?.MorphTracks ?? [], metadata,
                portable?.TransformTracks, tracks, duration, transformBases, clock, sourcePolicy: policy,
                propertyTracks: portable?.PropertyTracks);
        }

        if (standardIndex != standard.Count)
        {
            throw new InvalidDataException("Native animation metadata leaves standard clips unassociated.");
        }

        context.Check();
        return result;
    }

    /// <summary>Counts basis-only clips once even when the same clip also owns full matrix tracks.</summary>
    /// <param name="bases">The nonempty admitted basis clip collection.</param>
    /// <param name="matrices">Matrix clips when present, otherwise an undefined JSON value.</param>
    /// <param name="context">Allocation admission and cancellation for indexed association checks.</param>
    /// <returns>The number of clips that have neither a standard animation nor a matrix-owned source slot.</returns>
    private static int StandaloneBasisCount(JsonElement bases, JsonElement matrices, GlbImportContext context)
    {
        var matrixIndices = new HashSet<int>();
        if (matrices.ValueKind != JsonValueKind.Undefined)
        {
            context.Budget.Add(checked(matrices.GetArrayLength() * 48L));
            foreach (var clip in matrices.EnumerateArray())
            {
                context.Check();
                matrixIndices.Add(Index(Required(clip, "clip", JsonValueKind.Number), "clip"));
            }
        }

        var count = 0;
        foreach (var clip in bases.EnumerateArray())
        {
            context.Check();
            var index = Index(Required(clip, "clip", JsonValueKind.Number), "clip");
            if (!clip.TryGetProperty("animation", out _) && !matrixIndices.Contains(index))
            {
                count = checked(count + 1);
            }
        }

        return count;
    }

    /// <summary>Associates basis metadata by exact source index and checks redundant matrix-clip headers.</summary>
    /// <param name="clips">Admitted basis metadata records.</param>
    /// <param name="slots">Existing matrix/presentation slots; unoccupied basis-only slots are added here.</param>
    /// <param name="matrixSlots">Identifies the only existing slot kind that can also have transform bases.</param>
    /// <param name="basisSlots">Receives one basis record per original clip identity.</param>
    /// <param name="context">Cancellation during association and redundant metadata comparisons.</param>
    /// <exception cref="InvalidDataException">Identities or overlapping clip metadata conflict.</exception>
    private static void AssignBases(JsonElement clips, JsonElement[] slots, bool[] matrixSlots,
        JsonElement[] basisSlots, GlbImportContext context)
    {
        foreach (var clip in clips.EnumerateArray())
        {
            context.Check();
            RequireFields(clip, ["clip", "name", "duration", "animation", "extras", "bases"]);
            var index = Index(Required(clip, "clip", JsonValueKind.Number), "clip");
            if (index >= slots.Length || basisSlots[index].ValueKind != JsonValueKind.Undefined)
            {
                throw new InvalidDataException("Native transform basis clip indices collide or contain gaps.");
            }

            if (slots[index].ValueKind == JsonValueKind.Undefined)
            {
                slots[index] = clip;
            }
            else
            {
                if (!matrixSlots[index])
                {
                    throw new InvalidDataException("Transform bases conflict with a presentation-only clip.");
                }

                foreach (var field in new[] { "clip", "name", "duration", "animation", "extras" })
                {
                    var hasBasisValue = clip.TryGetProperty(field, out var basisValue);
                    var hasMatrixValue = slots[index].TryGetProperty(field, out var matrixValue);
                    if (hasBasisValue != hasMatrixValue ||
                        (hasBasisValue && !JsonElement.DeepEquals(basisValue, matrixValue)))
                    {
                        throw new InvalidDataException(
                            "Native transform basis metadata conflicts with its indexed matrix animation.");
                    }
                }
            }

            basisSlots[index] = clip;
        }
    }

    /// <summary>Reads the exact nonempty versioned clip collection without treating unknown fields as harmless.</summary>
    private static JsonElement Clips(JsonElement protocol)
    {
        RequireFields(protocol, ["version", "clips"]);
        var clips = Required(protocol, "clips", JsonValueKind.Array);
        if (clips.GetArrayLength() == 0)
        {
            throw new InvalidDataException("Native animation metadata requires at least one clip.");
        }

        return clips;
    }

    /// <summary>Reserves explicit source indices and rejects duplicate, negative or out-of-domain clip identities.</summary>
    private static void Assign(JsonElement clips, JsonElement[] slots, bool[] matrixSlots, bool matrix,
        GlbImportContext context)
    {
        foreach (var clip in clips.EnumerateArray())
        {
            context.Check();
            RequireObject(clip);
            var index = Index(Required(clip, "clip", JsonValueKind.Number), "clip");
            if (index >= slots.Length || slots[index].ValueKind != JsonValueKind.Undefined)
            {
                throw new InvalidDataException("Native animation source clip indices collide or contain gaps.");
            }

            if (!matrix && clip.TryGetProperty("animation", out _))
            {
                throw new InvalidDataException("A presentation-only clip cannot reference a standard animation.");
            }

            slots[index] = clip;
            matrixSlots[index] = matrix;
        }
    }

    /// <summary>Restores full matrix keys or discriminated raw sources with their exact node and clock identities.</summary>
    /// <param name="clip">The admitted source clip.</param>
    /// <param name="context">The aggregate budget, source accessors and cancellation scope.</param>
    /// <param name="version">One for legacy matrix keys, or two for explicit source kinds and metadata.</param>
    /// <returns>Complete independently owned tracks in their authored order.</returns>
    private static SceneMatrixTrack[] ReadTracks(JsonElement clip, GlbImportContext context, int version)
    {
        var source = Required(clip, "tracks", JsonValueKind.Array);
        if (source.GetArrayLength() == 0)
        {
            throw new InvalidDataException("A native matrix clip must contain matrix tracks.");
        }

        context.Budget.Add(checked(source.GetArrayLength() * 16L));
        var tracks = new SceneMatrixTrack[source.GetArrayLength()];
        for (var index = 0; index < tracks.Length; index++)
        {
            context.Check();
            var track = source[index];
            var node = Index(Required(track, "node", JsonValueKind.Number), "node");
            if (node >= context.Model.LogicalNodes.Count)
            {
                throw new InvalidDataException("Native matrix track references a missing node.");
            }

            if (version == 2)
            {
                var kind = Required(track, "kind", JsonValueKind.String).GetString();
                if (kind == "GRANNY1_SRT")
                {
                    tracks[index] = GlbGrannySrtReader.Read(track, node, context);
                    continue;
                }

                if (kind != "MATRIX_KEYS")
                {
                    throw new NotSupportedException($"Native matrix source kind '{kind}' is not represented.");
                }

                RequireFields(track,
                    ["node", "kind", "input", "output", "interpolation", "curveDuration", "clock", "sourcePolicy"]);
            }
            else
            {
                RequireFields(track, ["node", "input", "output", "interpolation", "curveDuration"]);
            }

            var interpolation = Required(track, "interpolation", JsonValueKind.String).GetString() switch
            {
                "STEP_PREVIOUS" => SceneMatrixInterpolation.PreviousKey,
                "STEP_NEXT" => SceneMatrixInterpolation.NextKey,
                "LINEAR_CLAMPED" => SceneMatrixInterpolation.LinearClamped,
                "LINEAR_EXTRAPOLATED_END" => SceneMatrixInterpolation.LinearExtrapolatedEnd,
                "GRANNY2_QUADRATIC" => SceneMatrixInterpolation.QuadraticGranny2,
                var unknown => throw new NotSupportedException(
                    $"Native matrix interpolation '{unknown}' is not represented.")
            };
            var curveDuration = CurveDuration(track, interpolation);
            var input = Accessor(track, "input", DimensionType.SCALAR, context);
            var output = Accessor(track, "output", DimensionType.MAT4, context);
            if (input.Count == 0 || input.Count != output.Count)
            {
                throw new InvalidDataException("Native matrix track requires one complete matrix per time key.");
            }

            // Both the temporary arrays and the immutable SceneMatrixTrack copies are admitted together.
            context.Budget.Add(checked(input.Count * 136L));
            var times = new float[input.Count];
            var values = new Matrix4x4[output.Count];
            var sourceTimes = input.AsScalarArray();
            var sourceMatrices = output.AsMatrix4x4Array();
            for (var key = 0; key < times.Length; key++)
            {
                context.Check(key);
                times[key] = sourceTimes[key];
                values[key] = sourceMatrices[key];
            }

            tracks[index] = new SceneMatrixTrack(node, times, values, interpolation, curveDuration,
                version == 2 ? GlbGrannySrtReader.Clock(track, context) : null,
                version == 2 ? GlbGrannySrtReader.TrackPolicy(track) : null);
        }

        return tracks;
    }

    /// <summary>Reads the independent Granny endpoint interval without inferring it from playback duration.</summary>
    /// <param name="track">One admitted matrix-track object.</param>
    /// <param name="interpolation">The exact declared sampling convention.</param>
    /// <returns>The finite nonnegative curve interval; explicit zero preserves final-knot fallback.</returns>
    /// <exception cref="InvalidDataException">Quadratic duration is absent or invalid, or another policy carries this field.</exception>
    private static float CurveDuration(JsonElement track, SceneMatrixInterpolation interpolation)
    {
        if (interpolation != SceneMatrixInterpolation.QuadraticGranny2)
        {
            if (track.TryGetProperty("curveDuration", out _))
            {
                throw new InvalidDataException(
                    "Native curveDuration is only defined for GRANNY2_QUADRATIC matrix tracks.");
            }

            return 0;
        }

        var value = Required(track, "curveDuration", JsonValueKind.Number);
        if (!value.TryGetDouble(out var precise) || !double.IsFinite(precise) || precise < 0 ||
            !value.TryGetSingle(out var duration) || !float.IsFinite(duration))
        {
            throw new InvalidDataException(
                "Native matrix curveDuration must be finite and nonnegative within the single-precision domain.");
        }

        return duration;
    }

    /// <summary>Validates binary accessor identity and the protocol's exact floating-point scalar or matrix shape.</summary>
    internal static Accessor Accessor(JsonElement track, string property, DimensionType dimensions,
        GlbImportContext context)
    {
        var index = Index(Required(track, property, JsonValueKind.Number), property);
        if (index >= context.Model.LogicalAccessors.Count)
        {
            throw new InvalidDataException("Native matrix track references a missing accessor.");
        }

        var accessor = context.Model.LogicalAccessors[index];
        if (accessor.Dimensions != dimensions || accessor.Encoding != EncodingType.FLOAT || accessor.Normalized)
        {
            throw new InvalidDataException(
                "Native matrix accessors require unnormalized FLOAT SCALAR inputs and FLOAT MAT4 outputs.");
        }

        return accessor;
    }

    /// <summary>Checks redundant metadata against the exact referenced standard clip without matching display names.</summary>
    private static void ValidateAssociation(JsonElement clip, SceneAnimation standard, int index,
        IReadOnlyList<SceneMatrixTrack> matrices, float duration, GlbImportContext context)
    {
        if (!string.Equals(clip.GetProperty("name").GetString(), standard.Name, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Native matrix clip name conflicts with its indexed standard animation.");
        }

        var source = context.Root.GetProperty("animations")[index];
        var hasExtras = source.TryGetProperty("extras", out var standardExtras);
        var authored = hasExtras && standardExtras.ValueKind == JsonValueKind.Object &&
                       standardExtras.TryGetProperty("multitoolDurationSeconds", out _);
        var expected = standard.DurationSeconds ?? 0;
        if (!authored)
        {
            foreach (var track in matrices)
            {
                context.Check();
                expected = Math.Max(expected, track.GrannySrt?.StopSeconds ?? track.Times[^1]);
            }
        }

        if (duration != expected)
        {
            throw new InvalidDataException(
                "Native matrix clip duration conflicts with its indexed standard animation.");
        }

        var hasSidecar = clip.TryGetProperty("extras", out var sidecarExtras);
        var count = 0;
        if (hasExtras)
        {
            RequireObject(standardExtras);
            foreach (var property in standardExtras.EnumerateObject())
            {
                context.Check();
                if (property.NameEquals("multitoolDurationSeconds"))
                {
                    continue;
                }

                count++;
                if (!hasSidecar || !sidecarExtras.TryGetProperty(property.Name, out var value) ||
                    !JsonElement.DeepEquals(value, property.Value))
                {
                    throw new InvalidDataException(
                        "Native matrix clip extras conflict with its indexed standard animation.");
                }
            }
        }

        if (hasSidecar && sidecarExtras.GetPropertyCount() != count)
        {
            throw new InvalidDataException("Native matrix clip extras conflict with its indexed standard animation.");
        }
    }

    /// <summary>Reads an authored interval without clamping it to channel endpoints.</summary>
    private static float Duration(JsonElement clip, bool presentation)
    {
        var value = Required(clip, "duration", JsonValueKind.Number);
        if (!value.TryGetSingle(out var duration) || !float.IsFinite(duration) || duration < 0 ||
            (presentation && duration == 0))
        {
            throw new InvalidDataException(
                "Native animation duration must be finite and nonnegative; presentation clocks require a positive interval.");
        }

        return duration;
    }

    /// <summary>Requires a named JSON value of the exact protocol shape.</summary>
    internal static JsonElement Required(JsonElement owner, string property, JsonValueKind kind)
    {
        RequireObject(owner);
        if (!owner.TryGetProperty(property, out var value) || value.ValueKind != kind)
        {
            throw new InvalidDataException($"Native animation metadata requires '{property}' with shape {kind}.");
        }

        return value;
    }

    /// <summary>Reads a nonnegative integral reference without coercing fractional or string values.</summary>
    internal static int Index(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var index) || index < 0)
        {
            throw new InvalidDataException($"Native animation '{name}' must be a nonnegative integer.");
        }

        return index;
    }

    /// <summary>Rejects malformed records before any property access.</summary>
    private static void RequireObject(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Native animation metadata records must be objects.");
        }
    }

    /// <summary>Refuses semantic fields outside the exact versioned shape selected by the calling reader.</summary>
    internal static void RequireFields(JsonElement value, ReadOnlySpan<string> fields)
    {
        RequireObject(value);
        foreach (var property in value.EnumerateObject())
        {
            if (!fields.Contains(property.Name))
            {
                throw new NotSupportedException(
                    $"Native animation metadata field '{property.Name}' is not represented.");
            }
        }
    }

    /// <summary>Measures serialized metadata without retaining text, then admits temporary and immutable text copies.</summary>
    private static void AdmitMetadata(JsonElement clip, GlbImportContext context)
    {
        var counter = new JsonLengthBuffer(context);
        using (var writer = new Utf8JsonWriter(counter))
        {
            clip.WriteTo(writer);
            writer.Flush();
        }

        context.Budget.Add(checked(counter.Length * 12L + 256));
    }

    /// <summary>Counts UTF-8 bytes while measuring metadata before allocating a retained serialization.</summary>
    private sealed class JsonLengthBuffer : IBufferWriter<byte>
    {
        private readonly GlbImportContext _context;
        private byte[] _buffer = [];

        /// <summary>Borrows the current admission counter for temporary writer segments.</summary>
        internal JsonLengthBuffer(GlbImportContext context)
        {
            _context = context;
        }

        /// <summary>The accumulated UTF-8 byte count, independent of temporary segment reuse.</summary>
        internal long Length { get; private set; }

        /// <summary>Counts completed writer segments without retaining their contents.</summary>
        public void Advance(int count)
        {
            Length = checked(Length + count);
        }

        /// <summary>Admits every scratch allocation before giving the writer temporary storage.</summary>
        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            _context.Check();
            if (_buffer.Length < Math.Max(256, sizeHint))
            {
                _context.Budget.Add(Math.Max(256, sizeHint));
                _buffer = new byte[Math.Max(256, sizeHint)];
            }

            return _buffer;
        }

        /// <summary>Provides the same admitted scratch segment for synchronous writers.</summary>
        public Span<byte> GetSpan(int sizeHint = 0)
        {
            return GetMemory(sizeHint).Span;
        }
    }
}
