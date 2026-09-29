// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks source Hermite and component TBC admission without guessing boundary tangents or quaternion
///     interpolation.
/// </summary>
public sealed class SceneSourceCubicValidationTests
{
    private static readonly float[] OneTime = [0];
    private static readonly float[] Times = [0, 2];
    private static readonly float[] Vector = [1, 2, 3];
    private static readonly float[] Vectors = [1, 2, 3, 4, 5, 6];
    private static readonly float[] Weight = [.5f];
    private static readonly float[] Weights = [.25f, .75f];
    private static readonly float[] HermiteVector = [0, 0, 0, 1, 2, 3, 0, 0, 0];
    private static readonly float[] HermiteVectors = [0, 0, 0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 4, 5, 6, 0, 0, 0];
    private static readonly float[] HermiteWeight = [0, .5f, 0];
    private static readonly float[] HermiteWeights = [0, .25f, 0, 0, .75f, 0];
    private static readonly float[] QuaternionValues = [0, 0, 0, 1, 0, 0, 0, 1];
    private static readonly float[] QuaternionTangent = [0, 0, 0, 0];
    private static readonly SceneTbcParameters[] OneParameter = [new(.25f, -.5f, .75f)];
    private static readonly SceneTbcParameters[] Parameters = [OneParameter[0], new(-.25f, .5f, -.75f)];
    private static readonly SceneTbcParameters[] MissingEntry = [OneParameter[0], null!];
    private static readonly SceneTbcEndpointTangents VectorEnds = new(Vector, Vector);
    private static readonly SceneTbcEndpointTangents WeightEnds = new(Weight, Weight);
    private static readonly SceneTbcEndpointTangents QuaternionEnds = new(QuaternionTangent, QuaternionTangent);

    private static readonly SceneMesh MorphMesh = Triangle(targets:
        [new SceneMorphTarget("target", [Vector3.Zero, Vector3.Zero, Vector3.Zero])]);

    /// <summary>Source Hermite admits one complete key as well as multiple keys, retaining all three vectors per key.</summary>
    [Fact]
    public void HermiteAcceptsSingleAndMultipleCompleteKeys()
    {
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, OneTime, HermiteVector,
            SceneInterpolation.Hermite));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Scale, Times, HermiteVectors,
            SceneInterpolation.Hermite));
        Validate(new SceneMorphTrack(0, 1, OneTime, HermiteWeight, SceneInterpolation.Hermite));
        Validate(new SceneMorphTrack(0, 1, Times, HermiteWeights, SceneInterpolation.Hermite));
    }

    /// <summary>
    ///     Both track families require one original parameter set per TBC key rather than silently using default
    ///     coefficients.
    /// </summary>
    [Fact]
    public void TbcRejectsAbsentOrMismatchedParameterCounts()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors, SceneInterpolation.Tbc,
            tbcEndpoints: VectorEnds));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors, SceneInterpolation.Tbc,
            tbcParameters: OneParameter, tbcEndpoints: VectorEnds));
        Reject(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc, tbcEndpoints: WeightEnds));
        Reject(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc,
            tbcParameters: OneParameter, tbcEndpoints: WeightEnds));
    }

    /// <summary>
    ///     Immutable track construction rejects a null parameter entry before it can reach any downstream source
    ///     validator.
    /// </summary>
    [Fact]
    public void NullParameterEntriesAreRejectedDuringSnapshotConstruction()
    {
        Assert.Throws<ArgumentException>(() => new SceneTransformTrack(0, SceneTransformProperty.Translation,
            Times, Vectors, SceneInterpolation.Tbc, tbcParameters: MissingEntry, tbcEndpoints: VectorEnds));
        Assert.Throws<ArgumentException>(() => new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc,
            tbcParameters: MissingEntry, tbcEndpoints: WeightEnds));
    }

    /// <summary>Multi-key TBC needs explicit boundary vectors matching the transform or complete morph-target dimension.</summary>
    [Fact]
    public void TbcRequiresExplicitExactWidthEndpointsWhenAnIntervalExists()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors, SceneInterpolation.Tbc,
            tbcParameters: Parameters));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors, SceneInterpolation.Tbc,
            tbcParameters: Parameters, tbcEndpoints: WeightEnds));
        Reject(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc, tbcParameters: Parameters));
        Reject(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc,
            tbcParameters: Parameters, tbcEndpoints: VectorEnds));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors, SceneInterpolation.Tbc,
            tbcParameters: Parameters, tbcEndpoints: VectorEnds));
        Validate(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Tbc,
            tbcParameters: Parameters, tbcEndpoints: WeightEnds));
    }

    /// <summary>
    ///     A one-key TBC curve has no interval requiring endpoints, but any explicitly supplied vectors still need the
    ///     correct width.
    /// </summary>
    [Fact]
    public void SingleKeyTbcAllowsAbsentEndpointsWithoutRelaxingDeclaredWidths()
    {
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, OneTime, Vector, SceneInterpolation.Tbc,
            tbcParameters: OneParameter));
        Validate(new SceneMorphTrack(0, 1, OneTime, Weight, SceneInterpolation.Tbc, tbcParameters: OneParameter));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, OneTime, Vector, SceneInterpolation.Tbc,
            tbcParameters: OneParameter, tbcEndpoints: WeightEnds));
        Reject(new SceneMorphTrack(0, 1, OneTime, Weight, SceneInterpolation.Tbc,
            tbcParameters: OneParameter, tbcEndpoints: VectorEnds));
    }

    /// <summary>Otherwise valid ordinary and Hermite arrays cannot conceal TBC parameters or an endpoint convention.</summary>
    /// <param name="interpolation">A valid component policy whose payload does not include TBC fields.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Hermite)]
    public void OtherPoliciesRejectTbcPayloadsOnBothTrackFamilies(SceneInterpolation interpolation)
    {
        var vectors = interpolation == SceneInterpolation.Hermite ? HermiteVectors : Vectors;
        var weights = interpolation == SceneInterpolation.Hermite ? HermiteWeights : Weights;
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, vectors, interpolation,
            tbcParameters: Parameters));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, vectors, interpolation,
            tbcEndpoints: VectorEnds));
        Reject(new SceneMorphTrack(0, 1, Times, weights, interpolation, tbcParameters: Parameters));
        Reject(new SceneMorphTrack(0, 1, Times, weights, interpolation, tbcEndpoints: WeightEnds));
    }

    /// <summary>Unit quaternion keys and complete endpoints do not make component TBC a supported Squad interpretation.</summary>
    [Fact]
    public void QuaternionTbcIsExplicitlyRejectedWithOtherwiseCompletePayload()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, Times, QuaternionValues,
            SceneInterpolation.Tbc, tbcParameters: Parameters, tbcEndpoints: QuaternionEnds);
        var error = Assert.Throws<InvalidDataException>(() => Validate(track));
        Assert.Contains("quaternion", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Source cubic policies retain finite strictly increasing key-time and complete finite tangent requirements.</summary>
    [Fact]
    public void MalformedTimesAndHermiteTriplesRemainInvalid()
    {
        float[][] malformedTimes = [[], [0, 0], [2, 1], [0, float.NaN], [-1, 0]];
        foreach (var times in malformedTimes)
        {
            Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, times, HermiteVectors,
                SceneInterpolation.Hermite));
            Reject(new SceneMorphTrack(0, 1, times, HermiteWeights, SceneInterpolation.Hermite));
            var parameters = times.Length == 0 ? Array.Empty<SceneTbcParameters>() : Parameters;
            Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, times, Vectors,
                SceneInterpolation.Tbc,
                tbcParameters: parameters, tbcEndpoints: VectorEnds));
            Reject(new SceneMorphTrack(0, 1, times, Weights, SceneInterpolation.Tbc,
                tbcParameters: parameters, tbcEndpoints: WeightEnds));
        }

        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, Vectors,
            SceneInterpolation.Hermite));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, OneTime,
            [0, 0, 0, 1, 2, 3, 0, 0], SceneInterpolation.Hermite));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, OneTime,
            [float.NaN, 0, 0, 1, 2, 3, 0, 0, 0], SceneInterpolation.Hermite));
        Reject(new SceneMorphTrack(0, 1, Times, Weights, SceneInterpolation.Hermite));
        Reject(new SceneMorphTrack(0, 1, OneTime, [0, .5f], SceneInterpolation.Hermite));
        Reject(new SceneMorphTrack(0, 1, OneTime, [0, .5f, float.PositiveInfinity], SceneInterpolation.Hermite));
    }

    /// <summary>
    ///     Constant and undriven channels may retain an inert source label, but neither may carry unused cubic source
    ///     payloads.
    /// </summary>
    /// <param name="interpolation">The retained source label without active curve data.</param>
    /// <param name="state">An explicit non-keyed state.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite, SceneAnimationChannelState.NotDriven)]
    [InlineData(SceneInterpolation.Tbc, SceneAnimationChannelState.NotDriven)]
    [InlineData(SceneInterpolation.Hermite, SceneAnimationChannelState.Constant)]
    [InlineData(SceneInterpolation.Tbc, SceneAnimationChannelState.Constant)]
    public void NonKeyedLabelsRequireAbsentTbcPayloads(SceneInterpolation interpolation,
        SceneAnimationChannelState state)
    {
        var value = state == SceneAnimationChannelState.Constant ? Vector : null;
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], interpolation,
            state: state, staticValue: value));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], interpolation,
            state: state, staticValue: value, tbcParameters: Array.Empty<SceneTbcParameters>()));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], interpolation,
            state: state, staticValue: value, tbcEndpoints: VectorEnds));
    }

    /// <summary>Checks rejection through the public scene boundary with an otherwise valid TRS target.</summary>
    /// <param name="track">The malformed transform declaration.</param>
    private static void Reject(SceneTransformTrack track)
    {
        Assert.Throws<InvalidDataException>(() => Validate(track));
    }

    /// <summary>Checks rejection through the public scene boundary with a matching complete morph-target domain.</summary>
    /// <param name="track">The malformed morph declaration.</param>
    private static void Reject(SceneMorphTrack track)
    {
        Assert.Throws<InvalidDataException>(() => Validate(track));
    }

    /// <summary>Invokes structural validation without a renderer, exporter or repair step.</summary>
    /// <param name="track">The exact transform channel under test.</param>
    private static void Validate(SceneTransformTrack track)
    {
        SceneValidation.ValidateStructure(
            Single([new SceneAnimation("source", [], transformTracks: [track])]),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Exercises the morph integration of cubic validation on a valid mesh domain.</summary>
    /// <param name="track">The exact one-target morph channel under test.</param>
    private static void Validate(SceneMorphTrack track)
    {
        SceneValidation.ValidateStructure(
            Single([new SceneAnimation("source", [track])], MorphMesh), TestContext.Current.CancellationToken);
    }
}
