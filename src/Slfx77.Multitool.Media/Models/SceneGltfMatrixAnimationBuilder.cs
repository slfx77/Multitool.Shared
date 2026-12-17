using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Preserves full matrix channels in a versioned embedded protocol for Viewer or explicit matrix-sidecar
///     interchange.
/// </summary>
internal static class SceneGltfMatrixAnimationBuilder
{
    /// <summary>The reserved root extras entry describing binary matrix animation accessors.</summary>
    internal const string ExtrasName = "multitoolMatrixAnimations";

    /// <summary>Encodes one source clip using exact index associations, never matching duplicate clip names.</summary>
    /// <param name="model">The output graph owning the new accessors.</param>
    /// <param name="source">The validated clip with at least one matrix track.</param>
    /// <param name="clipIndex">The exact source document clip index.</param>
    /// <param name="animationIndex">The actual standard animation index, when this clip also has portable channels.</param>
    /// <param name="cancellationToken">Cancellation checked during binary channel generation.</param>
    /// <param name="version">One for ordinary matrix keys, or two for discriminated raw source tracks.</param>
    /// <returns>Metadata describing the complete preserved matrix clip.</returns>
    internal static JsonObject CreateClip(ModelRoot model, SceneAnimation source, int clipIndex, int? animationIndex,
        CancellationToken cancellationToken, int version = 1)
    {
        var clip = new JsonObject
        {
            ["clip"] = clipIndex,
            ["name"] = source.Name,
            ["duration"] = source.DurationSeconds ?? LastKey(source, cancellationToken)
        };
        if (animationIndex is { } animation)
        {
            clip["animation"] = animation;
        }

        if (source.ExtrasJson is not null)
        {
            clip["extras"] = JsonNode.Parse(source.ExtrasJson);
        }

        if (version == 2)
        {
            if (source.Clock is { } clock)
            {
                clip["clock"] = SceneGltfGrannySrtBuilder.Clock(model, clock, cancellationToken);
            }

            if (source.SourcePolicy is { } policy)
            {
                clip["sourcePolicy"] = SceneGltfGrannySrtBuilder.ClipPolicy(model, policy, cancellationToken);
            }
        }

        var tracks = new JsonArray();
        foreach (var track in source.MatrixTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (track.GrannySrt is not null)
            {
                if (version != 2)
                {
                    throw new InvalidDataException("Granny SRT sources require matrix protocol version two.");
                }

                tracks.Add(SceneGltfGrannySrtBuilder.Track(model, track, cancellationToken));
                continue;
            }

            var encoded = new JsonObject
            {
                ["node"] = track.NodeIndex,
                ["input"] = ScalarAccessor(model, track.Times, cancellationToken).LogicalIndex,
                ["output"] = MatrixAccessor(model, track.Matrices, cancellationToken).LogicalIndex,
                ["interpolation"] = track.Interpolation switch
                {
                    SceneMatrixInterpolation.PreviousKey => "STEP_PREVIOUS",
                    SceneMatrixInterpolation.NextKey => "STEP_NEXT",
                    SceneMatrixInterpolation.LinearClamped => "LINEAR_CLAMPED",
                    SceneMatrixInterpolation.LinearExtrapolatedEnd => "LINEAR_EXTRAPOLATED_END",
                    SceneMatrixInterpolation.QuadraticGranny2 => "GRANNY2_QUADRATIC",
                    _ => throw new InvalidDataException("Unknown matrix animation interpolation.")
                }
            };
            if (track.Interpolation == SceneMatrixInterpolation.QuadraticGranny2)
            {
                encoded["curveDuration"] = track.CurveDurationSeconds;
            }

            if (version == 2)
            {
                encoded["kind"] = "MATRIX_KEYS";
                SceneGltfGrannySrtBuilder.AddTrackMetadata(model, encoded, track, cancellationToken);
            }

            tracks.Add(encoded);
        }

        clip["tracks"] = tracks;
        return clip;
    }

    /// <summary>Finds the final authored channel key without inferring a frame rate or rewriting explicit duration.</summary>
    /// <param name="source">A validated clip, optionally containing only constant transform bases.</param>
    /// <param name="cancellationToken">Cancellation checked for every channel.</param>
    /// <returns>The greatest source key time, or zero when the clip has no sampled channels.</returns>
    internal static float LastKey(SceneAnimation source, CancellationToken cancellationToken)
    {
        float duration = 0;
        foreach (var track in source.MorphTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            duration = Math.Max(duration, track.Times[^1]);
        }

        foreach (var track in source.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            duration = Math.Max(duration, track.Times[^1]);
        }

        foreach (var track in source.MatrixTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            duration = Math.Max(duration, track.GrannySrt?.StopSeconds ?? track.Times[^1]);
        }

        return duration;
    }

    /// <summary>Writes exact finite Float32 scalars into one owned little-endian accessor.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="times">Validated source scalars, including signed zero.</param>
    /// <param name="cancellationToken">Cancellation checked during encoding.</param>
    /// <returns>The new scalar input accessor.</returns>
    internal static Accessor ScalarAccessor(ModelRoot model, IReadOnlyList<float> times,
        CancellationToken cancellationToken)
    {
        var bytes = new byte[checked(times.Count * sizeof(float))];
        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * sizeof(float)), times[index]);
        }

        var accessor = model.CreateAccessor();
        accessor.SetData(model.UseBufferView(bytes), 0, times.Count,
            new AttributeFormat(DimensionType.SCALAR, EncodingType.FLOAT));
        accessor.UpdateBounds();
        return accessor;
    }

    /// <summary>Preserves authored affine matrix components, including shear and singular scale.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="matrices">One source matrix per key.</param>
    /// <param name="cancellationToken">Cancellation checked for every matrix.</param>
    /// <returns>The exact binary matrix output accessor.</returns>
    private static Accessor MatrixAccessor(ModelRoot model, IReadOnlyList<Matrix4x4> matrices,
        CancellationToken cancellationToken)
    {
        var bytes = new byte[checked(matrices.Count * 16 * sizeof(float))];
        Span<float> components = stackalloc float[16];
        for (var index = 0; index < matrices.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matrix = matrices[index];
            components[0] = matrix.M11;
            components[1] = matrix.M12;
            components[2] = matrix.M13;
            components[3] = matrix.M14;
            components[4] = matrix.M21;
            components[5] = matrix.M22;
            components[6] = matrix.M23;
            components[7] = matrix.M24;
            components[8] = matrix.M31;
            components[9] = matrix.M32;
            components[10] = matrix.M33;
            components[11] = matrix.M34;
            components[12] = matrix.M41;
            components[13] = matrix.M42;
            components[14] = matrix.M43;
            components[15] = matrix.M44;
            for (var component = 0; component < components.Length; component++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 64 + component * 4),
                    components[component]);
            }
        }

        var accessor = model.CreateAccessor();
        accessor.SetData(model.UseBufferView(bytes), 0, matrices.Count,
            new AttributeFormat(DimensionType.MAT4, EncodingType.FLOAT));
        return accessor;
    }
}
