// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Builds exact channel-state fixtures independently from rendering or interchange conversion.</summary>
internal static class SceneAnimationSourceCurveTestModel
{
    private static readonly short[] QuantizedControls =
        [short.MinValue, -32767, 0, 1, short.MaxValue, -1, 123, -456, 789, 321, -654, 987];

    private static readonly float[] FloatControls = [-0f, float.Epsilon, 1, 2, 3, 4, 5, 6, 7];

    /// <summary>
    ///     Combines channel states with quantized and floating-point source splines without resampling either
    ///     representation.
    /// </summary>
    /// <returns>A five-track model retaining signed spline intervals, source control ordering and static fallbacks.</returns>
    internal static ModelDocument CreateWithSplines()
    {
        var quantized = new SceneBSplineCurve(3, 3, -2, 2, QuantizedControls, .125f, 2.5f);
        var floating = new SceneBSplineCurve(2, 3, -1, 3, FloatControls);
        return Create(new SceneTransformTrack(3, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
                new SceneAnimationClock(1, 0, -2, 2, SceneAnimationCycle.Clamp), staticValue: [9, 8, 7],
                spline: quantized),
            new SceneTransformTrack(4, SceneTransformProperty.Scale, [], [], SceneInterpolation.BSpline,
                new SceneAnimationClock(1, 0, -1, 3, SceneAnimationCycle.Clamp), staticValue: [2, 2, 2],
                spline: floating));
    }

    /// <summary>Retains undriven, constant and keyed-with-fallback channels alongside optional source curves.</summary>
    /// <param name="additionalTracks">Additional exact-node tracks targeting node indices three or greater.</param>
    /// <returns>A structurally valid source with authored base transforms for every channel.</returns>
    internal static ModelDocument Create(params SceneTransformTrack[] additionalTracks)
    {
        SceneTransformTrack[] states =
        [
            new(0, SceneTransformProperty.Translation, [], [], state: SceneAnimationChannelState.NotDriven),
            new(1, SceneTransformProperty.Rotation, [], [], state: SceneAnimationChannelState.Constant,
                staticValue: [-0f, 0, 0, 1]),
            new(2, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 3, 3, 3], staticValue: [2, 2, 2])
        ];
        return CreateDocument([.. states, .. additionalTracks]);
    }

    /// <summary>
    ///     Creates only the node domain required by the supplied exact channels; no missing field is inferred from
    ///     samples.
    /// </summary>
    /// <param name="tracks">The owned test channel sequence with unique node/property targets.</param>
    /// <returns>An immutable model retaining track order and original node indices.</returns>
    internal static ModelDocument CreateDocument(IReadOnlyList<SceneTransformTrack> tracks)
    {
        var nodeCount = tracks.Max(track => track.NodeIndex) + 1;
        var nodes = Enumerable.Range(0, nodeCount).Select(_ =>
            new SceneNode("same", new SceneTrs(new Vector3(4, 5, 6), Quaternion.Identity, Vector3.One)));
        return new ModelDocument("source-curves.fixture", "original",
            [new SceneDefinition("scene", Enumerable.Range(0, nodeCount))], nodes, [],
            animations: [new SceneAnimation("states", [], transformTracks: tracks)]);
    }
}
