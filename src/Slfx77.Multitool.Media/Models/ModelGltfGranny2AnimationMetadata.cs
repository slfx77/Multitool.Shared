// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Stages complete raw Granny 2 clip declarations inside the source carrier's single private payload.</summary>
/// <remarks>
///     No method mutates the graph, samples a curve, changes a source policy or normalizes a scalar.
///     Other animation channel kinds retain their existing independent carriers; this section preserves every clip
///     identity and every raw Granny 2 matrix track, including absent components and otherwise inactive curve metadata.
/// </remarks>
internal static class ModelGltfGranny2AnimationMetadata
{
    private const int MaximumVisits = 1_048_576;

    /// <summary>Reserves all animated text and binary storage and validates identity before any new payload is allocated.</summary>
    /// <param name="graph">Completed ordinary graph, borrowed only for actual node and skin correspondence.</param>
    /// <param name="source">Immutable original source domain.</param>
    /// <param name="recipes">Actual helper identities.</param>
    /// <param name="json">Complete carrier reservation, including its static portion.</param>
    /// <param name="binary">Complete private payload reservation, including its static portion.</param>
    /// <param name="token">Cancellation per clip, track, event, palette and bounded text traversal.</param>
    internal static void Reserve(ModelRoot graph, ModelDocument source,
        IReadOnlyDictionary<int, ModelGltfAffineNode> recipes,
        ref long json, ref long binary, CancellationToken token)
    {
        var visits = MaximumVisits;
        Spend(ref visits, source.Nodes.Count);
        Spend(ref visits, source.Skins.Count);
        Spend(ref visits, source.Animations.Count);
        Add(ref json, ref binary, checked(1024 + 512L * source.Skins.Count), 0);
        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            Spend(ref visits, skin.JointNodeIndices.Count);
            Add(ref json, ref binary, Text(skin.ExtrasJson, token), 0);
            _ = Text(skin.Name, token); // Its complete text reservation is already in the static palette portion.
            if (!Enum.IsDefined(skin.BindMode) ||
                (skin.SkeletonRootNodeIndex is { } root && (uint)root >= (uint)source.Nodes.Count) ||
                (skin.BindMode == SceneSkinBindMode.InverseBind &&
                 skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count) ||
                (skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count != 0 &&
                 skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count))
            {
                throw new InvalidDataException("An original Granny 2 palette has invalid bind or skeleton identity.");
            }

            foreach (var joint in skin.JointNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)joint >= (uint)source.Nodes.Count)
                {
                    throw new InvalidDataException(
                        "An original Granny 2 palette joint is outside the source node domain.");
                }
            }
        }

        var writtenSkins = new Dictionary<int, int>();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[node].SkinIndex is not { } original)
            {
                continue;
            }

            Add(ref json, ref binary, 256, 0);
            if ((uint)original >= (uint)source.Skins.Count)
            {
                throw new InvalidDataException("An original Granny 2 node references a missing palette.");
            }

            if (graph.LogicalNodes[node].Skin is not { } written)
            {
                continue;
            }

            if (writtenSkins.TryGetValue(original, out var previous))
            {
                if (previous != written.LogicalIndex)
                {
                    throw new InvalidDataException("One original Granny 2 palette maps to differing output skins.");
                }

                continue;
            }

            RequireWrittenPalette(source.Skins[original], written, token);
            writtenSkins.Add(original, written.LogicalIndex);
        }

        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            Spend(ref visits, clip.MatrixTracks.Count);
            Spend(ref visits, clip.Events.Count);
            ReserveClip(clip, ref json, ref binary, token);
            if (clip.SourcePolicy?.AccumulationRoot?.NodeIndex is { } root && (uint)root >= (uint)source.Nodes.Count)
            {
                throw new InvalidDataException("An original accumulation root is outside the source node domain.");
            }

            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Granny2Srt is null)
                {
                    if (track.Interpolation == SceneMatrixInterpolation.Granny2Srt)
                    {
                        throw new InvalidDataException("A declared Granny 2 track has no retained raw source.");
                    }

                    continue;
                }

                if (track.Interpolation != SceneMatrixInterpolation.Granny2Srt ||
                    (uint)track.NodeIndex >= (uint)source.Nodes.Count)
                {
                    throw new InvalidDataException(
                        "A raw Granny 2 track has no matching original node or interpolation policy.");
                }

                if (recipes.TryGetValue(track.NodeIndex, out var recipe) &&
                    (recipe.HelperNodeIndex < source.Nodes.Count ||
                     recipe.HelperNodeIndex >= graph.LogicalNodes.Count ||
                     graph.LogicalNodes[track.NodeIndex].VisualParent != graph.LogicalNodes[recipe.HelperNodeIndex]))
                {
                    throw new InvalidDataException(
                        "A raw Granny 2 track's helper differs from the actual output hierarchy.");
                }

                ReserveTrack(track, ref json, ref binary, token);
            }
        }
    }

    /// <summary>Reserves one original clip, including metadata-only clips and exact event ordering.</summary>
    private static void ReserveClip(SceneAnimation clip, ref long json, ref long binary, CancellationToken token)
    {
        var policy = clip.SourcePolicy;
        var root = policy?.AccumulationRoot;
        var timing = clip.Timing;
        Add(ref json, ref binary, checked(3072 + Text(clip.Name, token) + Text(clip.ExtrasJson, token) +
                                          Text(policy?.Evidence, token) + Text(root?.SourceName, token) +
                                          Text(root?.Evidence, token) +
                                          Text(timing?.RawRateUnit, token) + Text(timing?.Evidence, token)),
            (clip.DurationSeconds.HasValue ? 4 : 0) + (clip.Clock is null ? 0 : 16) +
            (policy?.Weight.HasValue == true ? 4 : 0) + (timing?.FramesPerSecond.HasValue == true ? 8 : 0) +
            (timing?.RawRate.HasValue == true ? 8 : 0));
        foreach (var item in clip.Events)
        {
            token.ThrowIfCancellationRequested();
            Add(ref json, ref binary, checked(128 + Text(item.Text, token)), 4);
        }
    }

    /// <summary>Reserves original raw components independently of any generated candidate key counts.</summary>
    private static void ReserveTrack(SceneMatrixTrack track, ref long json, ref long binary, CancellationToken token)
    {
        var raw = track.Granny2Srt!;
        Add(ref json, ref binary, checked(2048 + Text(track.SourcePolicy?.Evidence, token)),
            68 + (track.Clock is null ? 0 : 16));
        ReserveCurve(raw.Translation, ref json, ref binary);
        ReserveCurve(raw.Rotation, ref json, ref binary);
        foreach (var row in raw.ScaleRows)
        {
            ReserveCurve(row, ref json, ref binary);
        }
    }

    /// <summary>Charges all original knots, controls and the retained generic terminal duration, even when inactive.</summary>
    private static void ReserveCurve(SceneGrannyCurve? curve, ref long json, ref long binary)
    {
        if (curve is not null)
        {
            Add(ref json, ref binary, 512, checked(4L * (curve.Times.Count + (long)curve.ControlPoints.Count + 1)));
        }
    }

    /// <summary>Checks an actual output palette once without recomputing or normalizing original inverse binds.</summary>
    private static void RequireWrittenPalette(SceneSkin original, Skin written, CancellationToken token)
    {
        if (written.JointsCount != original.JointNodeIndices.Count)
        {
            throw new InvalidDataException("A Granny 2 output skin changed the original palette cardinality.");
        }

        for (var index = 0; index < written.JointsCount; index++)
        {
            token.ThrowIfCancellationRequested();
            var (joint, inverse) = written.GetJoint(index);
            var expected = original.BindMode == SceneSkinBindMode.JointLocalIdentity &&
                           original.InverseBindMatrices.Count == 0
                ? Matrix4x4.Identity
                : original.InverseBindMatrices[index];
            if (joint.LogicalIndex != original.JointNodeIndices[index] || inverse != expected)
            {
                throw new InvalidDataException("A Granny 2 output skin changed an original joint or inverse bind.");
            }
        }
    }

    /// <summary>Retains original node-to-palette attachment separately from each actual compact output skin identity.</summary>
    /// <param name="graph">Completed graph after skin compaction.</param>
    /// <param name="source">Original source domain.</param>
    /// <param name="token">Cancellation per original node.</param>
    /// <returns>A private source-only mapping array.</returns>
    internal static JsonArray SkinBindings(ModelRoot graph, ModelDocument source, CancellationToken token)
    {
        var result = new JsonArray();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[node].SkinIndex is not { } skin)
            {
                continue;
            }

            result.Add(new JsonObject
            {
                ["sourceNode"] = node, ["sourceSkin"] = skin,
                ["outputNode"] = node, ["outputSkin"] = graph.LogicalNodes[node].Skin?.LogicalIndex
            });
        }

        return result;
    }

    /// <summary>Encodes every original clip and raw track into private JSON and the already reserved shared binary payload.</summary>
    /// <param name="source">Complete immutable clip domain.</param>
    /// <param name="recipes">Actual source-node helper map.</param>
    /// <param name="map">Actual original-to-prepared and final clip map.</param>
    /// <param name="bytes">Private reserved payload.</param>
    /// <param name="offset">Next available byte, advanced without inserting alignment padding.</param>
    /// <param name="token">Cancellation per clip, event, track and raw scalar.</param>
    /// <returns>All original clip records.</returns>
    internal static JsonArray Clips(ModelDocument source, IReadOnlyDictionary<int, ModelGltfAffineNode> recipes,
        ModelGltfAnimationMap map, byte[] bytes, ref int offset, CancellationToken token)
    {
        var result = new JsonArray();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            var entry = new JsonObject
            {
                ["sourceAnimation"] = index, ["preparedAnimation"] = map.PreparedIndex(index),
                ["outputAnimation"] = map.OutputIndex(index), ["name"] = clip.Name, ["extrasJson"] = clip.ExtrasJson,
                ["durationByteOffset"] = Float(bytes, ref offset, clip.DurationSeconds),
                ["clock"] = Clock(bytes, ref offset, clip.Clock),
                ["sourcePolicy"] = Policy(bytes, ref offset, clip.SourcePolicy),
                ["timing"] = Timing(bytes, ref offset, clip.Timing),
                ["matrixTrackCount"] = clip.MatrixTracks.Count, ["transformTrackCount"] = clip.TransformTracks.Count,
                ["eulerRotationTrackCount"] = clip.EulerRotationTracks.Count,
                ["morphTrackCount"] = clip.MorphTracks.Count,
                ["morphTargetTrackCount"] = clip.MorphTargetTracks.Count,
                ["propertyTrackCount"] = clip.PropertyTracks.Count
            };
            var events = new JsonArray();
            for (var ordinal = 0; ordinal < clip.Events.Count; ordinal++)
            {
                token.ThrowIfCancellationRequested();
                var item = clip.Events[ordinal];
                events.Add(new JsonObject
                {
                    ["ordinal"] = ordinal, ["timeByteOffset"] = Float(bytes, ref offset, item.TimeSeconds),
                    ["text"] = item.Text
                });
            }

            entry["events"] = events;
            var tracks = new JsonArray();
            for (var trackIndex = 0; trackIndex < clip.MatrixTracks.Count; trackIndex++)
            {
                token.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[trackIndex];
                if (track.Granny2Srt is not null)
                {
                    tracks.Add(Track(bytes, ref offset, track, trackIndex, recipes, token));
                }
            }

            entry["tracks"] = tracks;
            result.Add(entry);
        }

        return result;
    }

    /// <summary>Stores a complete raw SRT source, including bind amplitude, independent precisions and channel absence.</summary>
    private static JsonObject Track(byte[] bytes, ref int offset, SceneMatrixTrack track, int index,
        IReadOnlyDictionary<int, ModelGltfAffineNode> recipes, CancellationToken token)
    {
        var raw = track.Granny2Srt!;
        var bindOffset = offset;
        WriteBind(bytes, ref offset, raw.BindFrame);
        var result = new JsonObject
        {
            ["sourceTrack"] = index, ["sourceNode"] = track.NodeIndex, ["outputNode"] = track.NodeIndex,
            ["helperNode"] = recipes.TryGetValue(track.NodeIndex, out var recipe) ? recipe.HelperNodeIndex : null,
            ["kind"] = "GRANNY2_SRT", ["interpolation"] = track.Interpolation.ToString(),
            ["components"] = (int)raw.Components, ["bindingPrecision"] = raw.BindingPrecision.ToString(),
            ["samplingPrecision"] = raw.SamplingPrecision.ToString(),
            ["quaternionMode"] = raw.QuaternionMode.ToString(),
            ["bindFrameByteOffset"] = bindOffset,
            ["curveDurationByteOffset"] = Float(bytes, ref offset, track.CurveDurationSeconds),
            ["clock"] = Clock(bytes, ref offset, track.Clock),
            ["sourcePolicy"] = track.SourcePolicy is { } policy
                ? new JsonObject
                {
                    ["priority"] = policy.Priority, ["provenance"] = policy.Provenance.ToString(),
                    ["evidence"] = policy.Evidence
                }
                : null,
            ["translation"] = Curve(bytes, ref offset, raw.Translation, token),
            ["rotation"] = Curve(bytes, ref offset, raw.Rotation, token)
        };
        var rows = new JsonArray();
        foreach (var row in raw.ScaleRows)
        {
            rows.Add(Curve(bytes, ref offset, row, token));
        }

        result["scaleRows"] = rows;
        return result;
    }

    /// <summary>Copies original knot/control bit patterns and inactive generic metadata without invoking any sampler.</summary>
    private static JsonObject? Curve(byte[] bytes, ref int offset, SceneGrannyCurve? curve, CancellationToken token)
    {
        if (curve is null)
        {
            return null;
        }

        var result = new JsonObject
        {
            ["degree"] = curve.Degree, ["width"] = curve.ComponentCount,
            ["controlCount"] = curve.ControlPointCount, ["knotSelection"] = curve.KnotSelection.ToString(),
            ["knotsByteOffset"] = offset
        };
        foreach (var value in curve.Times)
        {
            token.ThrowIfCancellationRequested();
            _ = Float(bytes, ref offset, value);
        }

        result["controlsByteOffset"] = offset;
        foreach (var value in curve.ControlPoints)
        {
            token.ThrowIfCancellationRequested();
            _ = Float(bytes, ref offset, value);
        }

        result["durationByteOffset"] = Float(bytes, ref offset, curve.CurveDurationSeconds);
        return result;
    }

    /// <summary>Retains exact nested-clock operands without folding the clip and track clocks together.</summary>
    private static JsonObject? Clock(byte[] bytes, ref int offset, SceneAnimationClock? clock)
    {
        if (clock is null)
        {
            return null;
        }

        var start = offset;
        _ = Float(bytes, ref offset, clock.Frequency);
        _ = Float(bytes, ref offset, clock.PhaseSeconds);
        _ = Float(bytes, ref offset, clock.StartSeconds);
        _ = Float(bytes, ref offset, clock.StopSeconds);
        return new JsonObject { ["valuesByteOffset"] = start, ["cycle"] = clock.Cycle.ToString() };
    }

    /// <summary>Preserves source-only weight, accumulation-root identity and evidence without applying their policies.</summary>
    private static JsonObject? Policy(byte[] bytes, ref int offset, SceneAnimationSourcePolicy? policy)
    {
        if (policy is null)
        {
            return null;
        }

        var root = policy.AccumulationRoot;
        return new JsonObject
        {
            ["weightByteOffset"] = Float(bytes, ref offset, policy.Weight),
            ["provenance"] = policy.Provenance.ToString(), ["evidence"] = policy.Evidence,
            ["root"] = root is null
                ? null
                : new JsonObject
                {
                    ["node"] = root.NodeIndex, ["name"] = root.SourceName,
                    ["provenance"] = root.Provenance.ToString(), ["evidence"] = root.Evidence
                }
        };
    }

    /// <summary>Retains optional original binary64 timing rates without converting them to Float32 animation keys.</summary>
    private static JsonObject? Timing(byte[] bytes, ref int offset, SceneAnimationTiming? timing)
    {
        return timing is null
            ? null
            : new JsonObject
            {
                ["framesPerSecondByteOffset"] = Double(bytes, ref offset, timing.FramesPerSecond),
                ["rawRateByteOffset"] = Double(bytes, ref offset, timing.RawRate), ["rawRateUnit"] = timing.RawRateUnit,
                ["provenance"] = timing.Provenance.ToString(), ["evidence"] = timing.Evidence
            };
    }

    /// <summary>Writes the exact sixteen original bind components in scene row-vector scale/shear order.</summary>
    private static void WriteBind(byte[] bytes, ref int offset, SceneGrannySrt bind)
    {
        var scale = bind.ScaleShear;
        ReadOnlySpan<float> values =
        [
            bind.Translation.X, bind.Translation.Y, bind.Translation.Z,
            bind.Rotation.X, bind.Rotation.Y, bind.Rotation.Z, bind.Rotation.W,
            scale.M11, scale.M12, scale.M13, scale.M21, scale.M22, scale.M23, scale.M31, scale.M32, scale.M33
        ];
        foreach (var value in values)
        {
            _ = Float(bytes, ref offset, value);
        }
    }

    /// <summary>Writes an optional original Float32 bit pattern and returns its relative offset, retaining absence as null.</summary>
    private static int? Float(byte[] bytes, ref int offset, float? value)
    {
        if (value is not { } scalar)
        {
            return null;
        }

        if (!float.IsFinite(scalar))
        {
            throw new InvalidDataException("Granny 2 animation metadata contains a nonfinite source scalar.");
        }

        var start = offset;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), BitConverter.SingleToInt32Bits(scalar));
        offset += sizeof(float);
        return start;
    }

    /// <summary>Writes an optional original binary64 timing value without decimal or single-precision conversion.</summary>
    private static int? Double(byte[] bytes, ref int offset, double? value)
    {
        if (value is not { } scalar)
        {
            return null;
        }

        if (!double.IsFinite(scalar))
        {
            throw new InvalidDataException("Granny 2 animation metadata contains a nonfinite timing rate.");
        }

        var start = offset;
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(offset), BitConverter.DoubleToInt64Bits(scalar));
        offset += sizeof(double);
        return start;
    }

    /// <summary>Reserves worst-case JSON escaping and refuses text whose UTF-16 code units JSON cannot preserve.</summary>
    private static long Text(string? value, CancellationToken token)
    {
        ModelGltfAnimationMetadata.RequireUnicodeText(value, token);
        return checked(4 + 6L * (value?.Length ?? 0));
    }

    /// <summary>Checks combined static/animated JSON and binary budgets at each bounded reservation step.</summary>
    private static void Add(ref long json, ref long binary, long text, long payload)
    {
        json = checked(json + text);
        binary = checked(binary + payload);
        ModelGltfGranny2StaticMetadata.RequireBudget(json, binary);
    }

    /// <summary>Bounds collection traversal before its proportional bookkeeping or metadata construction.</summary>
    private static void Spend(ref int remaining, int count)
    {
        if (count > remaining)
        {
            throw new NotSupportedException("Granny 2 animation metadata exceeds its source visit allowance.");
        }

        remaining -= count;
    }
}
