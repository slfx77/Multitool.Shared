// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit source-coordinate sampling without changing paired publication or non-coordinate admission.</summary>
public sealed class SceneSampleSourceSpaceTests
{
    /// <summary>Declared units and basis retain exact source identity while rest and animated samples keep source numbers.</summary>
    /// <param name="units">Whether the document declares centimeters.</param>
    /// <param name="basis">Whether the document declares negative-Z forward.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CoordinateDeclarationsRequireOptInAndPreserveNumericalSamples(bool units, bool basis)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(units, basis);
        Assert.Throws<InvalidDataException>(() => new SceneSampleEvaluator(source, cancellationToken: token));

        const double threshold = 0.125;
        var evaluator = SceneSampleEvaluator.CreateInSourceCoordinates(source, threshold, token);
        var sample = evaluator.CreateWorkspace(0, token);
        Assert.Same(source, evaluator.Document);
        Assert.Same(source, sample.Document);
        Assert.Same(source.Units, evaluator.Document.Units);
        Assert.Same(source.SourceBasis, evaluator.Document.SourceBasis);
        Assert.Equal(threshold, evaluator.MinimumReciprocalCondition);
        Assert.Equal(threshold, sample.MinimumReciprocalCondition);
        Assert.False(sample.HasSample);

        evaluator.EvaluateRest(sample, token);
        Assert.Same(source, sample.Pose.Document);
        Assert.Same(source, sample.Normals.Document);
        Assert.Equal(new ScenePoseInstance(0, 0, 0, null), Assert.Single(sample.Pose.Instances));
        Assert.Same(sample.Pose.Instances, sample.Normals.Instances);
        AssertSample(sample, false);
        Assert.Equal(1, sample.Revision);
        Assert.Null(sample.Pose.ClipIndex);
        Assert.Null(sample.Normals.ClipIndex);

        evaluator.EvaluateClip(sample, 0, 2, token);
        AssertSample(sample, true);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(0, sample.Pose.ClipIndex);
        Assert.Equal(0, sample.Normals.ClipIndex);
        Assert.Equal(2f, sample.Pose.SampleTimeSeconds);
        Assert.Equal(2f, sample.Normals.SampleTimeSeconds);
        Assert.Equal(new Vector3(1, 2, 3), source.Meshes[0].Primitives[0].Vertices[0].Position);
        Assert.Equal(Vector3.UnitZ, source.Meshes[0].Primitives[0].Vertices[0].Normal);
    }

    /// <summary>Precanceling sampling preserves the complete published pair, its clocks and revision, then permits recovery.</summary>
    [Fact]
    public void PrecancelPreservesPublishedPairAndAllowsLaterSampling()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, true);
        var evaluator = SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 2, 7.5, token);
        var pose = sample.Pose;
        var normals = sample.Normals;
        var positions = pose.GetWorldPositions(0);
        var directions = normals.GetWorldNormals(0);
        var diagnostic = normals.GetDiagnostic(0);
        var poseVersion = pose.Version;
        var normalVersion = normals.Version;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(0, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(sample, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(sample, 0, 0, canceled.Token));

        Assert.True(sample.HasSample);
        Assert.Equal(1, sample.Revision);
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(normalVersion, normals.Version);
        Assert.Equal(poseVersion, normals.PoseVersion);
        Assert.Equal(0, pose.ClipIndex);
        Assert.Equal(0, normals.ClipIndex);
        Assert.Equal(2f, pose.SampleTimeSeconds);
        Assert.Equal(2f, normals.SampleTimeSeconds);
        Assert.Equal(7.5, pose.PresentationTimeSeconds);
        Assert.Equal(new Vector3(12, 28, 6), positions.Span[0]);
        Assert.Equal(-Vector3.UnitZ, directions.Span[0]);
        Assert.Equal(diagnostic, normals.GetDiagnostic(0));
        AssertSample(sample, true);

        evaluator.EvaluateRest(sample, token);
        Assert.Equal(2, sample.Revision);
        AssertSample(sample, false);
        Assert.Equal(0d, sample.Pose.PresentationTimeSeconds);
    }

    /// <summary>Source-coordinate admission does not transfer write authority to another owner of the same document.</summary>
    [Fact]
    public void OnlyOriginalEvaluatorCanWriteTheWorkspaceOrItsComponents()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, true);
        var evaluator = SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: token);
        var other = SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        var pose = sample.Pose;
        var normals = sample.Normals;

        Assert.Throws<ArgumentException>(() => other.EvaluateClip(sample, 0, 2, token));
        var externalPose = ScenePoseEvaluator.CreateInSourceCoordinates(source, token);
        var externalNormals = new SceneNormalEvaluator(source, cancellationToken: token);
        Assert.Throws<ArgumentException>(() => externalPose.EvaluateRest(pose, token));
        Assert.Throws<ArgumentException>(() => externalNormals.Evaluate(pose, normals, token));
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(1, sample.Revision);
        AssertSample(sample, false);

        evaluator.EvaluateClip(sample, 0, 2, token);
        Assert.Equal(2, sample.Revision);
        AssertSample(sample, true);
    }

    /// <summary>The explicit coordinate mode retains the normal evaluator's finite threshold interval.</summary>
    /// <param name="threshold">A nonfinite value or value outside zero inclusive to one exclusive.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-0.01)]
    [InlineData(1)]
    public void InvalidNormalThresholdIsRejected(double threshold)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSampleEvaluator.CreateInSourceCoordinates(Fixture(true, true), threshold,
                TestContext.Current.CancellationToken));
        Assert.Equal("minimumReciprocalCondition", error.ParamName);
    }

    /// <summary>
    ///     Deferring coordinates alone does not admit source materials when no property track enables their
    ///     interpretation.
    /// </summary>
    [Fact]
    public void SourceMaterialWithoutPropertyTracksStillRequiresLowering()
    {
        var token = TestContext.Current.CancellationToken;
        var material = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert));
        var source = Fixture(true, true, material);
        SceneValidation.ValidateStructure(source, token);
        Assert.All(source.Animations, clip => Assert.Empty(clip.PropertyTracks));
        Assert.NotNull(source.Materials[0].Source);
        Assert.Throws<InvalidDataException>(() =>
            SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: token));
    }

    /// <summary>A valid visibility track preserves the existing numerical source-material exception in coordinate mode.</summary>
    [Fact]
    public void PropertyTrackRetainsSourceMaterialAdmissionAndSamplesVisibility()
    {
        var token = TestContext.Current.CancellationToken;
        var material = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert));
        var source = Fixture(true, true, material, true);
        SceneValidation.ValidateStructure(source, token);
        // The unchanged default constructor already accepts this material when coordinates need no interpretation.
        _ = new SceneSampleEvaluator(Fixture(false, false, material, true),
            cancellationToken: token);

        var evaluator = SceneSampleEvaluator.CreateInSourceCoordinates(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        Assert.Same(source, evaluator.Document);
        Assert.Same(material, evaluator.Document.Materials[0]);
        evaluator.EvaluateRest(sample, token);
        Assert.True(sample.Pose.IsNodeVisible(0));
        AssertSample(sample, false);

        evaluator.EvaluateClip(sample, 0, 2, token);
        Assert.False(sample.Pose.IsNodeVisible(0));
        Assert.Equal(2, sample.Revision);
        AssertSample(sample, true);
        Assert.Same(material.Source, sample.Document.Materials[0].Source);
    }

    /// <summary>Compares every vertex with hand-calculated source-coordinate outputs and coherent normal publication.</summary>
    /// <param name="sample">The complete published pair under test.</param>
    /// <param name="animated">Whether the authored Z scale has reached its negative endpoint.</param>
    private static void AssertSample(SceneSampleWorkspace sample, bool animated)
    {
        Vector3[] expectedPositions = animated
            ? [new Vector3(12, 28, 6), new Vector3(14, 28, 6), new Vector3(12, 32, 6)]
            : [new Vector3(12, 28, 54), new Vector3(14, 28, 54), new Vector3(12, 32, 54)];
        var expectedNormal = animated ? -Vector3.UnitZ : Vector3.UnitZ;
        Assert.Equal(expectedPositions, sample.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new[] { expectedNormal, expectedNormal, expectedNormal },
            sample.Normals.GetWorldNormals(0).ToArray());
        Assert.Equal(SceneNormalStatus.Defined, sample.Normals.GetStatus(0));
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
    }

    /// <summary>Creates a tiny lit triangle with exact translated scale samples and optional uninterpreted declarations.</summary>
    /// <param name="units">Whether centimeter units remain attached to the original document.</param>
    /// <param name="basis">Whether negative-Z forward remains attached to the original document.</param>
    /// <param name="material">An optional source material for the independent interpretation refusal.</param>
    /// <param name="visibilityTrack">Whether a valid visibility curve enables the existing source-material exception.</param>
    /// <returns>A three-vertex source with one scale clip and an optional visibility property track.</returns>
    private static ModelDocument Fixture(bool units, bool basis, SceneMaterial? material = null,
        bool visibilityTrack = false)
    {
        return new ModelDocument("fixture", "source-coordinate-samples", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("mesh", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity,
                    new Vector3(2, 4, 8)), meshIndex: 0)
            ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(new Vector3(1, 2, 3), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(new Vector3(2, 2, 3), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(new Vector3(1, 3, 3), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ],
            [material ?? new SceneMaterial("lit", Vector4.One, unlit: false)],
            animations:
            [
                new SceneAnimation("scale", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [2, 4, 8, 2, 4, -8])],
                    propertyTracks: visibilityTrack
                        ?
                        [
                            new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                                new SceneCurve(1, [0, 2], [1, 0], SceneInterpolation.Step))
                        ]
                        : null)
            ],
            units: units ? new SceneUnits(0.01, SceneValueProvenance.Authored) : null,
            sourceBasis: basis
                ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored, right: Vector3.UnitX)
                : null);
    }
}
