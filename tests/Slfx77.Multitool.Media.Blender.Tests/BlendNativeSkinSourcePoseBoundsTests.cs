// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source-pose ownership and native bind cancellation in the Blender position comparison consumer.</summary>
/// <remarks>The destination matrices are explicit synthetic inputs, not measured Blender runtime evidence.</remarks>
public sealed class BlendNativeSkinSourcePoseBoundsTests
{
    private static readonly Vector3 Point = new(256, -128, 32);
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly BlendMatrixEnvelope MeshWorld = BlendMatrixEnvelope.FromAffine(Identity);

    private static readonly Matrix4x4 First = new(
        1, .01f, 0, 0, -.02f, 1, .005f, 0, .003f, -.001f, 1, 0, 256, -128, 32, 1);

    private static readonly Matrix4x4 Last = new(
        1.002f, .012f, .001f, 0, -.018f, .999f, .006f, 0, .004f, -.002f, 1.001f, 0, 256, -128, 32, 1);

    /// <summary>
    ///     Both consumer entry points use retained native context to remove fictitious inverse-bind motion while
    ///     enclosing actual sampled skin execution.
    /// </summary>
    /// <param name="admission">Whether to invoke the allowance-aware consumer instead of the full comparison.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CoherentSourcePoseRefinesTheActualSourceOperand(bool admission)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Source();
        var sourcePose = EncloseSource(evaluator);
        var sourcePalette = sourcePose.SkinMatrices[0];
        var weights = Weights();
        var destination = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        var legacyDifferences = Sentinels();
        var legacy = BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point, sourcePalette, destination,
            Identity, MeshWorld, legacyDifferences, out var legacyDiagnostic, token);
        var differences = Sentinels();
        BlendNativePositionDiagnostic diagnostic;
        var refined = admission
            ? BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, Point, Point, sourcePalette, destination,
                Identity, MeshWorld, differences, .01, out diagnostic, token, sourcePose, 0)
            : BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point, sourcePalette, destination,
                Identity, MeshWorld, differences, out diagnostic, token, sourcePose, 0);

        Assert.True(legacy > .1,
            "Independent inverse-bind palette lanes must expose the cancellation this fixture exercises.");
        Assert.InRange(refined, 0, .01);
        Assert.True(refined < legacy * .05);
        Assert.True(diagnostic.Source.High - diagnostic.Source.Low <
                    (legacyDiagnostic.Source.High - legacyDiagnostic.Source.Low) * .05);
        Assert.False(diagnostic.ReferenceRelative);
        Assert.Equal(B.Exact(101), differences[3]);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(differences[axis].Low, legacyDifferences[axis].Low, legacyDifferences[axis].High);
            Assert.InRange(differences[axis].High, legacyDifferences[axis].Low, legacyDifferences[axis].High);
        }

        var workspace = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            evaluator.EvaluateClip(workspace, 0, sample / 16f, token);
            var actual =
                SceneGranny2SkinMath.TransformPosition(Point, Slots, Bytes, workspace.GetSkinMatrices(0).Span, token);
            double[] displacement =
                [(double)Point.X - actual.X, (double)Point.Y - actual.Y, (double)Point.Z - actual.Z];
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(displacement[axis], differences[axis].Low, differences[axis].High);
            }

            Assert.InRange(Math.Sqrt(displacement.Sum(static value => value * value)), 0, refined);
            float[] actualLanes = [actual.X, actual.Y, actual.Z];
            Assert.InRange(actualLanes[diagnostic.Axis], diagnostic.Source.Low, diagnostic.Source.High);
        }
    }

    /// <summary>
    ///     Equivalent palette values from a different owner or skin cannot authorize the context-specific contraction or
    ///     publish partial output.
    /// </summary>
    [Fact]
    public void MismatchedSourceContextIsRejectedAndAbsentContextKeepsTheExistingPath()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Source();
        var sourcePose = EncloseSource(evaluator);
        var otherPose = EncloseSource(evaluator);
        var sourcePalette = sourcePose.SkinMatrices[0];
        var weights = Weights();
        var destination = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        var expected = Sentinels();
        var legacy = BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point, sourcePalette, destination,
            Identity, MeshWorld, expected, out var expectedDiagnostic, token);
        var explicitDefault = Sentinels();
        var unchanged = BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point, sourcePalette, destination,
            Identity, MeshWorld, explicitDefault, out var defaultDiagnostic, token, null, 1);
        Assert.Equal(BitConverter.DoubleToInt64Bits(legacy), BitConverter.DoubleToInt64Bits(unchanged));
        Assert.Equal(expected, explicitDefault);
        Assert.Equal(expectedDiagnostic, defaultDiagnostic);

        var differences = Sentinels();
        var sentinel = new BlendNativePositionDiagnostic(71, 2, B.Exact(29), B.Exact(31), 37, true);
        var diagnostic = sentinel;
        Assert.Throws<ArgumentException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point,
            sourcePalette, destination, Identity, MeshWorld, differences, out diagnostic, token, otherPose, 0));
        Assert.Equal(Sentinels(), differences);
        Assert.Equal(sentinel, diagnostic);
        Assert.Throws<ArgumentException>(() => BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, Point,
            Point,
            sourcePalette, destination, Identity, MeshWorld, differences, .01, out diagnostic, token, sourcePose, 1));
        Assert.Equal(Sentinels(), differences);
        Assert.Equal(sentinel, diagnostic);
        Assert.Throws<ArgumentException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, Point, Point,
            sourcePalette.ToArray(), destination, Identity, MeshWorld, differences, out diagnostic, token, sourcePose,
            0));
        Assert.Equal(Sentinels(), differences);
        Assert.Equal(sentinel, diagnostic);
    }

    /// <summary>Creates a native SSE joint inheriting a varying parent, with two separately owned but numerically equal skins.</summary>
    /// <returns>The actual source evaluator used both for enclosure and independent stored matrix samples.</returns>
    private static ScenePoseEvaluator Source()
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53);
        var inverse = Matrix4x4.CreateTranslation(-Point);
        var source = new ModelDocument("fixture", "native source operand", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", First, [1]), new SceneNode("native joint", native)], [],
            skins: [new SceneSkin("selected", [1], [inverse]), new SceneSkin("other", [1], [inverse])],
            animations:
            [
                new SceneAnimation("parent", [], matrixTracks:
                    [new SceneMatrixTrack(0, [0, 1], [First, Last], SceneMatrixInterpolation.LinearClamped)])
            ]);
        return ScenePoseEvaluator.CreateSourceSpace(source, token);
    }

    /// <summary>Provides one complete source pose with deliberately visible parent-basis uncertainty and exact translation.</summary>
    /// <param name="evaluator">The original source owner.</param>
    /// <returns>The source-bound enclosure whose palette identity is passed to the Blender consumer.</returns>
    private static SceneSourcePoseEnclosure EncloseSource(ScenePoseEvaluator evaluator)
    {
        return SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, static (_, _, _) => ParentRange(),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Encloses every affine matrix-track sample without erasing the independent uncertainty needed by this
    ///     cancellation fixture.
    /// </summary>
    /// <returns>A finite source-basis range with unchanged homogeneous border and fixed translation.</returns>
    private static SceneAffineMatrixEnvelope ParentRange()
    {
        var first = SceneAffineMatrixEnvelope.FromMatrix(First);
        var last = SceneAffineMatrixEnvelope.FromMatrix(Last);
        var lanes = first.Components.ToArray();
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            var lane = row * 4 + column;
            lanes[lane] = B.FromBounds(Math.Min(first.Components[lane].Low, last.Components[lane].Low) - .005,
                Math.Max(first.Components[lane].High, last.Components[lane].High) + .005);
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Retains the actual four-slot source bytes and their emitted Blender group projection for one vertex.</summary>
    /// <returns>The prepared immutable source and emitted influence owner.</returns>
    private static BlendNativeSkinWeights Weights()
    {
        var source = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, Bytes);
        return BlendNativeSkinWeights.Prepare(source, source, 1, 1, TestContext.Current.CancellationToken);
    }

    /// <summary>Provides distinct output sentinels and a trailing lane that must remain untouched.</summary>
    /// <returns>Four fresh caller-owned intervals.</returns>
    private static B[] Sentinels()
    {
        return [B.Exact(17), B.Exact(19), B.Exact(23), B.Exact(101)];
    }
}
