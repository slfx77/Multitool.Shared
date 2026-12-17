// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Builds small exact Hermite/TBC source clips targeting both a TRS component and a real morph domain.</summary>
internal static class SceneAnimationSourceCubicTestModel
{
    private static readonly float[] Times = [0, 2];
    private static readonly float[] OneTime = [0];
    private static readonly float[] TransformValues = [1, 2, 3, 4, 5, 6];
    private static readonly float[] OneTransformValue = [1, 2, 3];
    private static readonly float[] MorphValues = [.25f, .75f];
    private static readonly float[] OneMorphValue = [.25f];

    private static readonly float[] HermiteTransformValues =
        [-0f, .25f, -.5f, 1, 2, 3, .75f, -1, 1.5f, 2, -2.5f, 3, 4, 5, 6, float.Epsilon, -0f, 4];

    private static readonly float[] HermiteMorphValues = [-0f, .25f, .5f, .75f, 1, float.Epsilon];
    private static readonly float[] TransformStart = [float.Epsilon, -0f, 3];
    private static readonly float[] TransformEnd = [-4, 5, 6];
    private static readonly float[] MorphStart = [-0f];
    private static readonly float[] MorphEnd = [.5f];

    /// <summary>
    ///     Retains tangent triples, named source parameters and explicit endpoints without deriving either from a
    ///     sampler.
    /// </summary>
    /// <returns>Three valid clips: Hermite, two-key TBC and one-key TBC with deliberately absent endpoints.</returns>
    internal static ModelDocument Create()
    {
        SceneTbcParameters[] parameters = [new(.125f, -.25f, -0f), new(-.5f, .75f, 1)];
        SceneTbcParameters[] oneParameter = [parameters[0]];
        var hermite = new SceneAnimation("Hermite",
            [new SceneMorphTrack(0, 1, Times, HermiteMorphValues, SceneInterpolation.Hermite)],
            transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, HermiteTransformValues,
                    SceneInterpolation.Hermite)
            ]);
        var tbc = new SceneAnimation("TBC", [
                new SceneMorphTrack(0, 1, Times, MorphValues, SceneInterpolation.Tbc,
                    tbcParameters: parameters, tbcEndpoints: new SceneTbcEndpointTangents(MorphStart, MorphEnd))
            ],
            transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, TransformValues,
                    SceneInterpolation.Tbc, tbcParameters: parameters,
                    tbcEndpoints: new SceneTbcEndpointTangents(TransformStart, TransformEnd))
            ]);
        var single = new SceneAnimation("single TBC", [
                new SceneMorphTrack(0, 1, OneTime, OneMorphValue, SceneInterpolation.Tbc,
                    tbcParameters: oneParameter)
            ],
            transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Scale, OneTime, OneTransformValue,
                    SceneInterpolation.Tbc, tbcParameters: oneParameter)
            ]);
        var mesh = ScenePoseTestScenes.Triangle(targets:
            [new SceneMorphTarget("face", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])]);
        return ScenePoseTestScenes.Single([hermite, tbc, single], mesh);
    }
}
