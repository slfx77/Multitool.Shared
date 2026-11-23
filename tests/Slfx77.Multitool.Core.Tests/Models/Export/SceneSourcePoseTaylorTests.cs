// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks admitted source-pose Taylor propagation against native evaluation and independent motion polynomials.</summary>
public sealed class SceneSourcePoseTaylorTests
{
    /// <summary>Out-of-order parents, native roots, both rigid bind modes and ordinary children retain complete source worlds.</summary>
    /// <param name="precision">The original source arithmetic policy.</param>
    /// <param name="quadratic">The native translation degree.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void MixedForestPreservesActualMatricesAndAnalyticDerivatives(SceneGranny2Precision precision,
        bool quadratic)
    {
        var token = TestContext.Current.CancellationToken;
        var document = MixedDocument(precision, quadratic);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var source = SceneSourcePoseBounds.Enclose(evaluator, 0, .125f, .375f, cancellationToken: token);
        var originalWorld = source.WorldMatrices[1].Components.ToArray();
        var charged = 0;
        var result = SceneSourcePoseTaylor.TryCreate(source, 99, count => charged += count, token);
        Assert.NotNull(result);
        Assert.Same(source, result.Source);
        Assert.Same(document, result.Source.Document);
        // Includes one additional finalized-frame contraction for the single native track in each phase.
        Assert.Equal(99, charged);
        Assert.InRange(result.RetainedBytes, 1, SceneGranny2AnimationSampling.MaximumWorkingBytes);
        CheckSamples(evaluator, result);
        for (var phase = SceneSourcePoseTaylor.Start; phase <= SceneSourcePoseTaylor.End; phase++)
        {
            var t = phase == SceneSourcePoseTaylor.Start ? .125 : .375;
            var x = quadratic ? t * t : 2 * t;
            var y = quadratic ? .5 * t * t : t;
            var dx = quadratic ? 2 * t : 2;
            var dy = quadratic ? t : 1;
            // The first quadratic selector repeats P0; its P1 contribution is t^2/2.
            AssertReference(result.World(1, phase)[12], 10 + x, dx, quadratic ? 2 : 0);
            AssertReference(result.World(1, phase)[13], 20 + y, dy, quadratic ? 1 : 0);
            AssertReference(result.World(1, phase)[14], 30, 0, 0);
            AssertReference(result.Skin(0, 0, phase)[12], 9 + x, dx, quadratic ? 2 : 0);
            AssertReference(result.Skin(0, 0, phase)[13], 19.5 + y, dy, quadratic ? 1 : 0);
            AssertReference(result.World(5, phase)[13], 20.5 + y, dy, quadratic ? 1 : 0);
            AssertReference(result.Skin(2, 0, phase)[12], 9.5 + x, dx, quadratic ? 2 : 0);
            AssertContractedReference(result.Skin(0, 0, phase), result.World(2, phase));
            AssertContractedReference(result.Skin(1, 0, phase), result.World(4, phase));
            Assert.Equal(result.World(1, phase).ToArray(), result.Skin(1, 0, phase).ToArray());
        }

        Assert.Equal(originalWorld, source.WorldMatrices[1].Components);
        Assert.Empty(document.Skins[1].InverseBindMatrices);
    }

    /// <summary>Omission preserves unfinalized rest components while a present empty native source changes current flags.</summary>
    [Fact]
    public void RestMissingAndPresentEmptyTracksRemainDistinct()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(MixedDocument(SceneGranny2Precision.Pc53, false), token);
        var rest = Create(evaluator, null, 0, 2);
        var missing = Create(evaluator, 2, 0, 2);
        var empty = Create(evaluator, 1, 0, 2);
        Assert.Equal(SceneGranny2TransformComponents.Translation, rest.Source.NativeFrames[1]!.Components);
        Assert.Equal(SceneGranny2TransformComponents.Translation, missing.Source.NativeFrames[1]!.Components);
        Assert.Equal(SceneGranny2TransformComponents.None, empty.Source.NativeFrames[1]!.Components);
        for (var phase = SceneSourcePoseTaylor.Full; phase <= SceneSourcePoseTaylor.End; phase++)
        {
            AssertReference(rest.World(1, phase)[12], 12, 0, 0);
            AssertReference(empty.World(1, phase)[12], 10, 0, 0);
            for (var node = 0; node < evaluator.Document.Nodes.Count; node++)
            {
                Assert.Equal(rest.World(node, phase).ToArray(), missing.World(node, phase).ToArray());
            }
        }

        CheckSamples(evaluator, rest);
        CheckSamples(evaluator, missing);
        CheckSamples(evaluator, empty);
    }

    /// <summary>Explicit clip or track clocks cannot be silently treated as the original output-time parameter.</summary>
    /// <param name="clipClock">Whether the otherwise identical clock belongs to the clip or the native track.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClockMappingRemainsUnavailable(bool clipClock)
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var source = NativeSource(SceneGranny2Precision.Pc24, false);
        var clip = new SceneAnimation("clocked", [],
            matrixTracks: [new SceneMatrixTrack(0, source, clipClock ? null : clock)],
            clock: clipClock ? clock : null);
        var rest = new SceneGranny2Frame(source.BindFrame, SceneGranny2TransformComponents.Translation,
            source.SamplingPrecision);
        var document = new ModelDocument("fixture", "clock qualification", [new SceneDefinition("scene", [0])],
            [new SceneNode("native", rest)], [], animations: [clip]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var admitted = SceneSourcePoseBounds.Enclose(evaluator, 0, .125f, .375f, cancellationToken: token);
        Assert.Null(SceneSourcePoseTaylor.TryCreate(admitted, 100, null, token));
        Assert.Same(clip, admitted.Document.Animations[0]);
    }

    /// <summary>A complete ordinary callback does not invent time derivatives or cause that callback to run again.</summary>
    [Fact]
    public void OrdinaryDrivenLocalsAndChangingNativeSelectorsRemainUnavailable()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.CreateTranslation(1, 0, 0);
        var document = new ModelDocument("fixture", "ordinary input", [new SceneDefinition("scene", [0])],
            [new SceneNode("ordinary", Matrix4x4.Identity)], [], animations:
            [
                new SceneAnimation("ordinary", [], matrixTracks:
                    [new SceneMatrixTrack(0, [0], [matrix], SceneMatrixInterpolation.PreviousKey)])
            ]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var callbacks = 0;
        var ordinary = SceneSourcePoseBounds.Enclose(evaluator, 0, .125f, .375f, (_, _, _) =>
        {
            callbacks++;
            return SceneAffineMatrixEnvelope.FromMatrix(matrix);
        }, cancellationToken: token);
        Assert.Null(SceneSourcePoseTaylor.TryCreate(ordinary, 100, null, token));
        Assert.Equal(1, callbacks);

        var native = ScenePoseEvaluator.CreateSourceSpace(MixedDocument(SceneGranny2Precision.Pc24, false), token);
        var multipleCells = SceneSourcePoseBounds.Enclose(native, 0, .5f, 1.5f, cancellationToken: token);
        Assert.Null(SceneSourcePoseTaylor.TryCreate(multipleCells, 100, null, token));
        Assert.NotNull(Create(native, 0, .5f, .75f));
    }

    /// <summary>Budgets, external refusal and cancellation propagate without partial publication or changing a retained owner.</summary>
    [Fact]
    public void AccountingAndFailureIdentityRemainBoundedAndAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(MixedDocument(SceneGranny2Precision.Pc24, false), token);
        var prior = Create(evaluator, 0, .125f, .375f);
        var before = prior.World(1, SceneSourcePoseTaylor.Full).ToArray();
        SceneSourcePoseTaylor? published = null;
        var exhausted = Assert.Throws<NotSupportedException>(() => published =
            SceneSourcePoseTaylor.TryCreate(prior.Source, 98, null, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(exhausted));
        Assert.Null(published);
        var failure = new NotSupportedException("external persistent work refusal");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => published =
            SceneSourcePoseTaylor.TryCreate(prior.Source, 100, _ => throw failure, token)));
        Assert.Null(published);
        using var cancellation = new CancellationTokenSource();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() => published =
                SceneSourcePoseTaylor.TryCreate(prior.Source, 100, _ => cancellation.Cancel(), cancellation.Token))
            .CancellationToken);
        Assert.Null(published);
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneSourcePoseTaylor.TryCreate(prior.Source, 100, null, canceled)).CancellationToken);
        Assert.Throws<ArgumentNullException>(() => SceneSourcePoseTaylor.TryCreate(null!, 100, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseTaylor.TryCreate(prior.Source, 0, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseTaylor.TryCreate(prior.Source,
            SceneSourcePoseBounds.MaximumWorkItems + 1, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => prior.World(-1, SceneSourcePoseTaylor.Full));
        Assert.Throws<ArgumentOutOfRangeException>(() => prior.World(8, SceneSourcePoseTaylor.Full));
        Assert.Throws<ArgumentOutOfRangeException>(() => prior.World(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => prior.Skin(3, 0, SceneSourcePoseTaylor.Full));
        Assert.Throws<ArgumentOutOfRangeException>(() => prior.Skin(0, 1, SceneSourcePoseTaylor.Full));
        Assert.Equal(before, prior.World(1, SceneSourcePoseTaylor.Full).ToArray());
    }

    /// <summary>The reused admitted curve path is bit-identical to the existing independently admitting entry point.</summary>
    /// <param name="precision">The original arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ReusedCurveAdmissionPreservesEveryTaylorLane(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = NativeSource(precision, true);
        var curve = source.Translation!;
        var original = new Node[3];
        var reused = new Node[3];
        SceneGranny2CurveTaylor.Enclose(curve, .125f, .375f, precision, false, original, token);
        SceneGranny2CurveTaylor.EncloseAdmitted(curve, .125f, .375f, precision, false, reused, token);
        Assert.Equal(original, reused);
        var retained = reused.ToArray();
        Assert.Throws<NotSupportedException>(() => SceneGranny2CurveTaylor.EncloseAdmitted(curve, .5f, 1.5f,
            precision, false, reused, token));
        Assert.Equal(retained, reused);
    }

    /// <summary>Creates one complete source owner and then requires the optional graph to qualify.</summary>
    /// <param name="evaluator">The original validated evaluator.</param>
    /// <param name="animation">Original clip or rest.</param>
    /// <param name="start">Inclusive source time.</param>
    /// <param name="stop">Inclusive source end.</param>
    /// <returns>The exact source identity and all three completed Taylor phases.</returns>
    private static SceneSourcePoseTaylor Create(ScenePoseEvaluator evaluator, int? animation, float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var source = SceneSourcePoseBounds.Enclose(evaluator, animation, start, stop, cancellationToken: token);
        var result = SceneSourcePoseTaylor.TryCreate(source, 100, null, token);
        Assert.NotNull(result);
        return result;
    }

    /// <summary>Checks every original world and palette lane at seventeen dyadic samples and both dedicated endpoints.</summary>
    /// <param name="evaluator">The unchanged native source evaluator.</param>
    /// <param name="result">The completed graph owner.</param>
    private static void CheckSamples(ScenePoseEvaluator evaluator, SceneSourcePoseTaylor result)
    {
        var token = TestContext.Current.CancellationToken;
        var source = result.Source;
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds =
                (float)(source.StartSeconds + ((double)source.StopSeconds - source.StartSeconds) * sample / 16);
            if (source.AnimationIndex is { } animation)
            {
                evaluator.EvaluateClip(pose, animation, seconds, token);
            }
            else
            {
                evaluator.EvaluateRest(pose, token);
            }

            var endpoint = sample == 0 ? SceneSourcePoseTaylor.Start : SceneSourcePoseTaylor.End;
            for (var node = 0; node < source.Document.Nodes.Count; node++)
            {
                AssertMatrix(result.World(node, SceneSourcePoseTaylor.Full), pose.WorldMatrices.Span[node]);
                if (sample is 0 or 16)
                {
                    AssertMatrix(result.World(node, endpoint), pose.WorldMatrices.Span[node]);
                }
            }

            for (var skin = 0; skin < source.Document.Skins.Count; skin++)
            {
                var palette = pose.GetSkinMatrices(skin).Span;
                for (var joint = 0; joint < palette.Length; joint++)
                {
                    AssertMatrix(result.Skin(skin, joint, SceneSourcePoseTaylor.Full), palette[joint]);
                    if (sample is 0 or 16)
                    {
                        AssertMatrix(result.Skin(skin, joint, endpoint), palette[joint]);
                    }
                }
            }
        }
    }

    /// <summary>Checks every finite native result against its complete runtime-error enclosure.</summary>
    /// <param name="certificate">Sixteen complete Taylor lanes.</param>
    /// <param name="actual">The native stored matrix.</param>
    private static void AssertMatrix(ReadOnlySpan<Node> certificate, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.True(certificate[lane].IsFinite);
            Assert.InRange(actual[lane / 4, lane % 4], certificate[lane].LowInclusive, certificate[lane].HighInclusive);
        }
    }

    /// <summary>Allows a completed rigid-world image to tighten error without changing its palette reference or derivatives.</summary>
    /// <param name="expected">The original palette graph before independent world-image contraction.</param>
    /// <param name="actual">The corresponding rigid world after contraction.</param>
    private static void AssertContractedReference(ReadOnlySpan<Node> expected, ReadOnlySpan<Node> actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.Equal(expected[lane].Value, actual[lane].Value);
            Assert.Equal(expected[lane].First, actual[lane].First);
            Assert.Equal(expected[lane].Second, actual[lane].Second);
            Assert.InRange(actual[lane].Error, 0, expected[lane].Error);
        }
    }

    /// <summary>Requires independently expanded values and narrow derivatives, separately from runtime roundoff.</summary>
    /// <param name="node">One endpoint reference.</param>
    /// <param name="value">The independent value.</param>
    /// <param name="first">The independent slope.</param>
    /// <param name="second">The independent curvature.</param>
    private static void AssertReference(Node node, double value, double first, double second)
    {
        Assert.InRange(value, node.Value.Low, node.Value.High);
        Assert.InRange(first, node.First.Low, node.First.High);
        Assert.InRange(second, node.Second.Low, node.Second.High);
        Assert.InRange(node.First.High - node.First.Low, 0, 1e-9);
        Assert.InRange(node.Second.High - node.Second.Low, 0, 1e-9);
    }

    /// <summary>Creates a raw native source whose initial selector has independently known linear or quadratic translation.</summary>
    /// <param name="precision">The original native arithmetic policy.</param>
    /// <param name="quadratic">Whether to use degree two.</param>
    /// <returns>The unchanged source controls, nonunit rest quaternion and explicit identity rotation channel.</returns>
    private static SceneGranny2SrtCurve NativeSource(SceneGranny2Precision precision, bool quadratic)
    {
        var rest = new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(0, 0, .5f, .75f), Matrix4x4.Identity);
        return new SceneGranny2SrtCurve(rest,
            new SceneGrannyCurve(quadratic ? 2 : 1, 3, [0, 1, 2], [0, 0, 0, 2, 1, 0, 4, 2, 0], quadratic ? 2 : 0),
            new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 1]), null, precision, precision,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds eight out-of-order mixed nodes, three exact bind interpretations and three distinct native clip states.</summary>
    /// <param name="precision">The source policy retained in every native frame.</param>
    /// <param name="quadratic">The translation degree.</param>
    /// <returns>A validated-shape source with static ancestors, rigid descendants and a native root.</returns>
    private static ModelDocument MixedDocument(SceneGranny2Precision precision, bool quadratic)
    {
        var token = TestContext.Current.CancellationToken;
        var source = NativeSource(precision, quadratic);
        var rest = new SceneGranny2Frame(source.BindFrame, SceneGranny2TransformComponents.Translation, precision);
        var ancestor = new SceneGranny2Frame(source.BindFrame, SceneGranny2TransformComponents.None, precision);
        var root = new SceneGranny2Frame(source.BindFrame, SceneGranny2TransformComponents.Rotation, precision);
        var empty = new SceneGranny2SrtCurve(source.BindFrame, null, null, null, precision, precision, token);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "native Taylor forest", [new SceneDefinition("scene", [0, 6])],
            [
                new SceneNode("ordinary ancestor", Matrix4x4.CreateTranslation(10, 20, 30), [3, 7]),
                new SceneNode("animated native joint", rest, [2, 4]),
                new SceneNode("inverse-bind rigid", Matrix4x4.Identity, [5], 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
                new SceneNode("native copy ancestor", ancestor, [1]),
                new SceneNode("joint-local rigid", Matrix4x4.Identity, meshIndex: 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(1, 0) },
                new SceneNode("ordinary rigid child", Matrix4x4.CreateTranslation(0, 1, 0)),
                new SceneNode("native root", root),
                new SceneNode("static Granny1 child", Matrix4x4.CreateTranslation(1, 2, 3))
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ],
            [new SceneMesh("triangle", [primitive])],
            skins:
            [
                new SceneSkin("inverse bind", [1], [Matrix4x4.CreateTranslation(-1, -.5f, .25f)], 1),
                new SceneSkin("joint local", [1], [], 1) { BindMode = SceneSkinBindMode.JointLocalIdentity },
                new SceneSkin("ordinary descendant", [5], [Matrix4x4.CreateTranslation(.5f, .25f, 0)], 5)
            ],
            animations:
            [
                new SceneAnimation("native motion", [], matrixTracks: [new SceneMatrixTrack(1, source)],
                    durationSeconds: 2),
                new SceneAnimation("present empty", [], matrixTracks: [new SceneMatrixTrack(1, empty)],
                    durationSeconds: 2),
                new SceneAnimation("omitted source", [], durationSeconds: 2,
                    events: [new SceneAnimationEvent(0, "marker")])
            ]);
    }
}
