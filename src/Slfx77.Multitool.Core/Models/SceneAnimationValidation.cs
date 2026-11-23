using System.Numerics;
using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates complete channel domains, exact targets and explicit interpolation semantics.</summary>
internal static class SceneAnimationValidation
{
    /// <summary>Checks all clips without selecting channels by their display names.</summary>
    /// <param name="document">The document with validated topology and mesh references.</param>
    /// <param name="targetCounts">The validated morph target count for each mesh.</param>
    /// <param name="cancellationToken">Cancellation observed throughout channel and key traversal.</param>
    internal static void Validate(ModelDocument document, int[] targetCounts, CancellationToken cancellationToken)
    {
        var hasFlipbook = false;
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            hasFlipbook |= node.Presentation?.Flipbook is not null;
        }

        foreach (var animation in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (animation.MorphTracks.Count == 0 && animation.TransformTracks.Count == 0 &&
                animation.MatrixTracks.Count == 0 &&
                animation.TransformBases.Count == 0 && animation.EulerRotationTracks.Count == 0 &&
                animation.PropertyTracks.Count == 0 && animation.MorphTargetTracks.Count == 0 &&
                animation.Clock is null && animation.Events.Count == 0 &&
                !(hasFlipbook && animation.DurationSeconds is > 0))
            {
                Fail("Animation clips require channels, source events, an explicit clock, or timed flipbook content.");
            }

            if (animation.DurationSeconds is { } duration && (!float.IsFinite(duration) || duration < 0))
            {
                Fail("An authored clip duration must be finite and nonnegative.");
            }

            if (animation.SourcePolicy?.AccumulationRoot?.NodeIndex is { } accumulationRoot)
            {
                RequireIndex(accumulationRoot, document.Nodes.Count, "animation accumulation root");
            }

            var morphNodes = new HashSet<int>();
            foreach (var track in animation.MorphTracks)
            {
                RequireIndex(track.NodeIndex, document.Nodes.Count, "morph animation node");
                if (!morphNodes.Add(track.NodeIndex))
                {
                    Fail("A clip cannot repeat a node's morph channel.");
                }

                if (document.Nodes[track.NodeIndex].MeshIndex is not { } mesh ||
                    track.TargetCount <= 0 || targetCounts[mesh] != track.TargetCount)
                {
                    Fail("A morph channel must match the target node's exact mesh target domain.");
                }

                ValidateValues(track.Times, track.Weights, track.TargetCount, track.Interpolation,
                    animation.Clock is not null || track.Clock is not null, cancellationToken);
                SceneTbcTrackValidation.Validate(track.Interpolation, track.Times.Count, track.TargetCount,
                    track.TbcParameters, track.TbcEndpoints, cancellationToken);
            }

            var components = new HashSet<(int Node, SceneTransformProperty Property)>();
            var drivenNodes = new HashSet<int>();
            foreach (var track in animation.TransformTracks)
            {
                RequireIndex(track.NodeIndex, document.Nodes.Count, "transform animation node");
                if (!Enum.IsDefined(track.Property))
                {
                    Fail("Unknown transform animation component.");
                }

                if (!components.Add((track.NodeIndex, track.Property)))
                {
                    Fail("A clip cannot repeat a node's transform component.");
                }

                SceneTransformChannelValidation.Validate(track, animation.Clock is not null || track.Clock is not null,
                    cancellationToken);
                if (track.State == SceneAnimationChannelState.NotDriven)
                {
                    continue;
                }

                if (!SceneComponentBase.Has(document.Nodes[track.NodeIndex]))
                {
                    Fail(
                        "Transform channels require explicit authored base components; matrix decomposition is not implicit.");
                }

                drivenNodes.Add(track.NodeIndex);
            }

            SceneCurveTrackValidation.Validate(document, animation, targetCounts, morphNodes, components,
                drivenNodes, cancellationToken);
            var matrixNodes = new HashSet<int>();
            foreach (var track in animation.MatrixTracks)
            {
                RequireIndex(track.NodeIndex, document.Nodes.Count, "matrix animation node");
                if (!matrixNodes.Add(track.NodeIndex))
                {
                    Fail("A clip cannot repeat a node's matrix channel.");
                }

                ValidateMatrixTrack(track, animation.Clock is not null || track.Clock is not null, cancellationToken);
                if (track.Granny2Srt is not null != document.Nodes[track.NodeIndex].Granny2Transform is not null)
                {
                    Fail(
                        "Granny 2 matrix channels require a retained Granny 2 node, and cannot be mixed with ordinary matrix channels on that node.");
                }
            }

            foreach (var node in drivenNodes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (matrixNodes.Contains(node))
                {
                    Fail("A clip cannot drive both a full matrix and a transform component on one node.");
                }
            }

            var basisNodes = new HashSet<int>();
            foreach (var basis in animation.TransformBases)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireIndex(basis.NodeIndex, document.Nodes.Count, "transform basis node");
                if (!basisNodes.Add(basis.NodeIndex))
                {
                    Fail("A clip cannot repeat a node's transform basis.");
                }

                if (!SceneComponentBase.Has(document.Nodes[basis.NodeIndex]))
                {
                    Fail(
                        "Transform bases require explicit authored base components; matrix decomposition is not implicit.");
                }

                if (!IsFiniteAffine(basis.PostTransform))
                {
                    Fail("Transform bases must be finite and affine.");
                }

                if (matrixNodes.Contains(basis.NodeIndex))
                {
                    Fail("A clip cannot drive both a full matrix and a transform basis on one node.");
                }
            }
        }
    }

    /// <summary>Checks one immutable matrix curve before its sampler or writer uses it.</summary>
    /// <param name="track">The exact-node authored matrix channel.</param>
    /// <param name="allowSignedTimes">Whether an explicit containing clip or controller clock admits signed source times.</param>
    /// <param name="cancellationToken">Cancellation checked throughout key validation.</param>
    internal static void ValidateMatrixTrack(SceneMatrixTrack track, bool allowSignedTimes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(track.Interpolation))
        {
            Fail("Unknown matrix interpolation policy.");
        }

        if (track.Interpolation == SceneMatrixInterpolation.Granny2Srt || track.Granny2Srt is not null)
        {
            if (track.Interpolation != SceneMatrixInterpolation.Granny2Srt || track.Granny2Srt is null ||
                track.GrannySrt is not null || track.Times.Count != 0 || track.Matrices.Count != 0 ||
                !track.CurveDurationSeconds.Equals(0f))
            {
                Fail(
                    "Granny 2 matrix channels require their distinct typed source and no ordinary keys or curve duration.");
            }

            return;
        }

        if (track.Interpolation == SceneMatrixInterpolation.Granny1Srt || track.GrannySrt is not null)
        {
#pragma warning disable S1244 // Zero is the exact absent legacy-duration sentinel for this typed source.
            if (track.Interpolation != SceneMatrixInterpolation.Granny1Srt || track.GrannySrt is null ||
                track.Times.Count != 0 || track.Matrices.Count != 0 || track.CurveDurationSeconds != 0)
            {
                Fail(
                    "Granny 1 matrix channels require their typed source and no ordinary matrix keys or curve duration.");
            }
#pragma warning restore S1244
            return;
        }

        if (!float.IsFinite(track.CurveDurationSeconds) || track.CurveDurationSeconds < 0 ||
            (track.Interpolation != SceneMatrixInterpolation.QuadraticGranny2 && track.CurveDurationSeconds != 0))
        {
            Fail(
                "Matrix curve duration must be finite and nonnegative, and zero outside Granny 2 quadratic interpolation.");
        }

        if (track.Interpolation is SceneMatrixInterpolation.NextKey or SceneMatrixInterpolation.LinearExtrapolatedEnd or
            SceneMatrixInterpolation.QuadraticGranny2)
        {
            ValidateNativeMatrixTimes(track.Times, cancellationToken);
        }
        else
        {
            ValidateTimes(track.Times, false, allowSignedTimes, cancellationToken);
        }

        if (track.Matrices.Count != track.Times.Count)
        {
            Fail("A matrix channel requires one complete matrix per key time.");
        }

        foreach (var matrix in track.Matrices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsFiniteAffine(matrix))
            {
                Fail("Matrix animation keys must be finite and affine.");
            }
        }
    }

    /// <summary>Preserves finite nondecreasing native knots, including repeated keys and times outside playback.</summary>
    /// <param name="times">Source knots interpreted by next-key or native final-extrapolation policy.</param>
    /// <param name="cancellationToken">Cancellation checked during key traversal.</param>
    private static void ValidateNativeMatrixTimes(IReadOnlyList<float> times, CancellationToken cancellationToken)
    {
        if (times.Count == 0)
        {
            Fail("Native matrix channels require at least one key.");
        }

        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var time = times[index];
            if (!float.IsFinite(time) || (index > 0 && time < times[index - 1]))
            {
                Fail("Native matrix times must be finite and nondecreasing.");
            }
        }
    }

    /// <summary>Checks finite unit quaternion values without changing their signs or components.</summary>
    /// <param name="value">The authored quaternion; this method is not used for cubic tangents.</param>
    /// <returns>Whether its squared length is within 0.0001 of one.</returns>
    internal static bool IsUnitRotation(Quaternion value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) &&
               float.IsFinite(value.W) &&
               MathF.Abs(value.LengthSquared() - 1) <= 0.0001f;
    }

    /// <summary>Checks complete key-major vectors and cubic tangent triples without resampling.</summary>
    /// <param name="times">The key times in seconds.</param>
    /// <param name="values">Owned component values and optional tangents.</param>
    /// <param name="stride">Components per value vector.</param>
    /// <param name="interpolation">The explicit interpolation policy.</param>
    /// <param name="allowSignedTimes">Whether an explicit clock preserves signed authored key times.</param>
    /// <param name="cancellationToken">Cancellation checked while validating values.</param>
    internal static void ValidateValues(IReadOnlyList<float> times, IReadOnlyList<float> values, int stride,
        SceneInterpolation interpolation, bool allowSignedTimes, CancellationToken cancellationToken)
    {
        if (interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step or SceneInterpolation.CubicSpline
            or
            SceneInterpolation.Hermite or SceneInterpolation.Tbc))
        {
            Fail(
                "Ordinary key arrays require a component interpolation policy; source splines require their explicit payload.");
        }

        var cubic = interpolation is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite;
        ValidateTimes(times, interpolation == SceneInterpolation.CubicSpline, allowSignedTimes, cancellationToken);
        var parts = cubic ? 3 : 1;
        if (values.Count % parts != 0 || (long)times.Count * stride != values.Count / parts)
        {
            Fail("Animation values must contain complete vectors and all declared cubic tangents.");
        }

        for (var index = 0; index < values.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!float.IsFinite(values[index]))
            {
                Fail("Animation values and tangents must be finite.");
            }
        }
    }

    /// <summary>Checks strict increasing time order and the minimum key count for the interpolation mode.</summary>
    /// <param name="times">Source key times.</param>
    /// <param name="cubic">Whether at least two keys are required.</param>
    /// <param name="allowSignedTimes">Whether source times may precede zero under an explicit clock.</param>
    /// <param name="cancellationToken">Cancellation checked during time traversal.</param>
    private static void ValidateTimes(IReadOnlyList<float> times, bool cubic, bool allowSignedTimes,
        CancellationToken cancellationToken)
    {
        if (times.Count < (cubic ? 2 : 1))
        {
            Fail("Animation channels require keys; cubic interpolation requires at least two.");
        }

        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var time = times[index];
            if (!float.IsFinite(time) || (!allowSignedTimes && time < 0) || (index > 0 && time <= times[index - 1]))
            {
                Fail(
                    "Animation times must be finite and strictly increasing; negative source times require an explicit clock.");
            }
        }
    }

    /// <summary>Checks quaternion keys and Squad inner values while retaining unrestricted finite derivative tangents.</summary>
    /// <param name="track">A structurally validated rotation channel.</param>
    /// <param name="cancellationToken">Cancellation checked for each key.</param>
    internal static void ValidateRotations(SceneTransformTrack track, CancellationToken cancellationToken)
    {
        if (track.Interpolation == SceneInterpolation.GamebryoSquad)
        {
            // RE-24 keys and inner points retain their original amplitude; normalization changes the nested curve.
            for (var offset = 0; offset < track.Values.Count; offset += 4)
            {
                cancellationToken.ThrowIfCancellationRequested();
                double squared = 0;
                for (var component = 0; component < 4; component++)
                {
                    squared += (double)track.Values[offset + component] * track.Values[offset + component];
                }

                if (squared == 0)
                {
                    Fail("Gamebryo Squad keys and inner points must be nonzero quaternions.");
                }
            }

            return;
        }

        var cubic = track.Interpolation is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite;
        for (var key = 0; key < track.Times.Count; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var offset = cubic ? key * 12 + 4 : key * 4;
            var rotation = new Quaternion(track.Values[offset], track.Values[offset + 1], track.Values[offset + 2],
                track.Values[offset + 3]);
            if (!IsUnitRotation(rotation))
            {
                Fail("Rotation keys must be unit quaternions within 0.0001 squared-length tolerance.");
            }
        }
    }
}
