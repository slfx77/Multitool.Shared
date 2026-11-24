// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Plans one raw Granny 2 track on a single node, emits its channels and plays them back with the scene evaluator
///     that the writer's reread uses, so that they can be compared with the native source at any time.
/// </summary>
/// <remarks>It uses only the planning and channel entry points, so it runs unchanged against older lowerings.</remarks>
internal sealed class ModelGltfGranny2SpanFixture
{
    private readonly ScenePoseEvaluator _evaluator;
    private readonly ScenePoseWorkspace _pose;

    /// <summary>Plans and emits the track, requiring the plan to accept it without a limitation.</summary>
    /// <param name="raw">The raw source curves.</param>
    /// <param name="duration">The authored clip duration, or null for a clip timed by a track clock.</param>
    /// <param name="token">Cancels planning, emission and playback.</param>
    /// <param name="clock">An optional track clock.</param>
    internal ModelGltfGranny2SpanFixture(SceneGranny2SrtCurve raw, float? duration, CancellationToken token,
        SceneAnimationClock? clock = null)
    {
        Track = new SceneMatrixTrack(0, raw, clock);
        Clip = new SceneAnimation("motion", [], matrixTracks: [Track], durationSeconds: duration);
        var source = new ModelDocument("granny2", "knot spans", [new SceneDefinition("scene", [0])],
            [new SceneNode("original", Matrix4x4.Identity)], [], animations: [Clip]);
        var limitations = new List<string>();
        Plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(), Limit(),
            limitations, token);
        Assert.Empty(limitations);
        Factors = Assert.Single(Plan.Tracks).Factors;
        Channels = ModelGltfGrannySrtAnimation.Channels(source, 0, Plan, [], token).ToArray();
        var recipe = Plan.Recipes[0];
        Assert.Equal(1, recipe.HelperNodeIndex);
        var emitted = new ModelDocument("fixture", "emitted channels", [new SceneDefinition("scene", [1])],
            [new SceneNode("original", recipe.Child), new SceneNode("helper", recipe.Parent, [0])], [],
            animations: [new SceneAnimation("motion", [], transformTracks: Channels, durationSeconds: duration)]);
        _evaluator = ScenePoseEvaluator.CreateSourceSpace(emitted, token);
        _pose = _evaluator.CreateWorkspace(0, token);
    }

    /// <summary>The raw source track, on node 0.</summary>
    internal SceneMatrixTrack Track { get; }

    /// <summary>
    ///     The sampled-refinement limit of a plan made outside admission: the saved-pose limit of a one-metre unit at
    ///     scale one, and no rest pose, so every reach is one source unit.
    /// </summary>
    /// <returns>A new limit.</returns>
    internal static ModelGltfGranny2SampledLimit Limit()
    {
        return new ModelGltfGranny2SampledLimit(ModelGlbSavedPoseAcceptance.LimitMetres, null, null);
    }

    /// <summary>The source clip that holds the track.</summary>
    internal SceneAnimation Clip { get; }

    /// <summary>The plan of the source document.</summary>
    internal ModelGltfGrannySrtPlan Plan { get; }

    /// <summary>The planned factors of the track: its native-key factors, refined when it has no exact form.</summary>
    internal ModelGltfAnimatedAffineResult Factors { get; }

    /// <summary>The emitted channels: the original node's rotation and the helper's channels.</summary>
    internal IReadOnlyList<SceneTransformTrack> Channels { get; }

    /// <summary>The emitted helper channel of one property.</summary>
    /// <param name="property">The property.</param>
    /// <returns>The single channel on the helper node, node 1, for that property.</returns>
    internal SceneTransformTrack Helper(SceneTransformProperty property)
    {
        return Assert.Single(Channels, channel => channel.NodeIndex == 1 && channel.Property == property);
    }

    /// <summary>Plays the emitted channels back and returns the original node's matrix under its helper.</summary>
    /// <param name="seconds">The clip time.</param>
    /// <param name="token">Cancels playback.</param>
    /// <returns>The written child-times-helper matrix in row-vector order.</returns>
    internal Matrix4x4 Written(float seconds, CancellationToken token)
    {
        _evaluator.EvaluateClip(_pose, 0, seconds, token);
        return _pose.WorldMatrices.Span[0];
    }

    /// <summary>Samples the source's native composite matrix.</summary>
    /// <param name="seconds">The clip time.</param>
    /// <param name="token">Cancels sampling.</param>
    /// <returns>The native local matrix composed with an identity parent.</returns>
    internal Matrix4x4 Native(float seconds, CancellationToken token)
    {
        return Track.Granny2Srt!.SampleFrame(seconds, token).ComposeWorld(Matrix4x4.Identity, token);
    }

    /// <summary>Samples the source's native rotation, before its matrix is built.</summary>
    /// <param name="seconds">The clip time.</param>
    /// <param name="token">Cancels sampling.</param>
    /// <returns>The native rotation, normalized by the source rule.</returns>
    internal Quaternion NativeRotation(float seconds, CancellationToken token)
    {
        return Track.Granny2Srt!.SampleFrame(seconds, token).Transform.Rotation;
    }

    /// <summary>Measures the rotation between the 3x3 parts of two rotation matrices.</summary>
    /// <param name="expected">The first matrix.</param>
    /// <param name="actual">The second matrix.</param>
    /// <returns>The angle in degrees; two rotations by an angle a apart are 2 sqrt(2) sin(a / 2) apart.</returns>
    internal static double AngleDegrees(Matrix4x4 expected, Matrix4x4 actual)
    {
        double squared = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var difference = (double)expected[row, column] - actual[row, column];
                squared += difference * difference;
            }
        }

        return 2 * Math.Asin(Math.Min(1, Math.Sqrt(squared) / (2 * Math.Sqrt(2)))) * (180 / Math.PI);
    }

    /// <summary>Measures the rotation between two quaternions of any length and sign.</summary>
    /// <param name="expected">The first quaternion.</param>
    /// <param name="actual">The second quaternion.</param>
    /// <returns>The angle in degrees.</returns>
    internal static double AngleDegrees(Quaternion expected, Quaternion actual)
    {
        Span<double> first = stackalloc double[] { expected.X, expected.Y, expected.Z, expected.W };
        Span<double> second = stackalloc double[] { actual.X, actual.Y, actual.Z, actual.W };
        Normalize(first);
        Normalize(second);
        double minus = 0, plus = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            minus += (first[lane] - second[lane]) * (first[lane] - second[lane]);
            plus += (first[lane] + second[lane]) * (first[lane] + second[lane]);
        }

        return 4 * Math.Asin(Math.Min(1, Math.Sqrt(Math.Min(minus, plus)) / 2)) * (180 / Math.PI);
    }

    /// <summary>Scales four components to unit length in place.</summary>
    private static void Normalize(Span<double> value)
    {
        var length = Math.Sqrt(value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3]);
        for (var lane = 0; lane < 4; lane++)
        {
            value[lane] /= length;
        }
    }
}
