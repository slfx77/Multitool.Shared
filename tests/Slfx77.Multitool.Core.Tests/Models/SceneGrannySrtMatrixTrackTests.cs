// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained native SRT sources through the existing matrix pose, composition and dump paths.</summary>
public sealed class SceneGrannySrtMatrixTrackTests
{
    /// <summary>Typed channels preserve raw ownership and use the qualified sampler without fabricated keys.</summary>
    [Fact]
    public void TypedTrackSharesRawSourceAndSamplesTheCompleteAffineResult()
    {
        var token = TestContext.Current.CancellationToken;
        var position = new SceneGrannyCurve(1, 3, [-1, 2], [1, 2, 3, 7, 5, -3]);
        var rotation = new SceneGrannyCurve(0, 4, [-1, 2], [.1f, -.2f, .3f, -.9f, -.3f, .2f, -.1f, .8f]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, position, rotation, cancellationToken: token);
        var track = new SceneMatrixTrack(0, source);
        var sampler = new SceneMatrixCurve(track, token);
        Assert.Same(source, track.GrannySrt);
        Assert.Same(position, source.Translation);
        Assert.Same(rotation, source.Rotation);
        Assert.Empty(track.Times);
        Assert.Empty(track.Matrices);
        Assert.Equal(SceneMatrixInterpolation.Granny1Srt, track.Interpolation);
        foreach (var time in new[] { -2f, -1f, 0f, 1f, 2f, 3f })
        {
            Assert.Equal(source.Sample(time, token), sampler.Sample(time, token));
        }

        Assert.Equal(-.9f, rotation.ControlPoints[3]);
        Assert.Equal(.8f, rotation.ControlPoints[7]);
    }

    /// <summary>Positive typed channels select native parent arithmetic; ordinary clips and rest reset both banks.</summary>
    [Fact]
    public void PoseUsesNativeParentStoresAndResetsPolicyOnClipReplacementAndRest()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Position(Vector3.One);
        var ordinary = Matrix4x4.CreateTranslation(Vector3.One);
        var document = Document([
            new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(1, source)]),
            new SceneAnimation("ordinary", [],
                matrixTracks: [new SceneMatrixTrack(1, [0], [ordinary], SceneMatrixInterpolation.PreviousKey)])
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var nativeWorld = SceneGrannySrtMath.ComposeWorld(ordinary, Parent());
        Assert.Equal(1, nativeWorld.M41);
        Assert.NotEqual(nativeWorld, ordinary * Parent());
        for (var repetition = 0; repetition < 3; repetition++)
        {
            evaluator.EvaluateClip(pose, 0, 0, token);
            Assert.Equal(nativeWorld, pose.WorldMatrices.Span[1]);
            evaluator.EvaluateClip(pose, 1, 0, token);
            Assert.Equal(ordinary * Parent(), pose.WorldMatrices.Span[1]);
            evaluator.EvaluateRest(pose, token);
            Assert.Equal(ordinary * Parent(), pose.WorldMatrices.Span[1]);
        }
    }

    /// <summary>A failed source after a prior typed channel cannot publish or leave native flags in a reused bank.</summary>
    [Fact]
    public void FailedAndCanceledEvaluationPreservePublishedPoseAndPermitOrdinaryReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Position(Vector3.One);
        var invalidAtSample = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]), null, cancellationToken: token);
        var ordinary = Matrix4x4.CreateTranslation(Vector3.One);
        var document = Document([
            new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(1, source)]),
            new SceneAnimation("fails", [],
                matrixTracks: [new SceneMatrixTrack(1, source), new SceneMatrixTrack(2, invalidAtSample)])
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var published = pose.WorldMatrices.ToArray();
        var version = pose.Version;
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 1, 1, token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(published, pose.WorldMatrices.ToArray());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, cancellation.Token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(published, pose.WorldMatrices.ToArray());
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(ordinary * Parent(), pose.WorldMatrices.Span[1]);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(ordinary * Parent(), pose.WorldMatrices.Span[1]);
        var replacement = new ScenePoseEvaluator(document, token);
        Assert.Throws<ArgumentException>(() => replacement.EvaluateRest(pose, token));
        var newPose = replacement.CreateWorkspace(0, token);
        replacement.EvaluateRest(newPose, token);
        Assert.Equal(ordinary * Parent(), newPose.WorldMatrices.Span[1]);
    }

    /// <summary>Matrix layers retain declared Shared elementwise mixing; zero native weight does not select its policy.</summary>
    [Fact]
    public void LayerParticipationUsesDeclaredMatrixBlendingWithoutNativeLayerClaims()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Position(Vector3.One);
        var ordinary = Matrix4x4.CreateTranslation(3, 1, 1);
        var document = Document([
            new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(1, source)]),
            new SceneAnimation("ordinary", [],
                matrixTracks: [new SceneMatrixTrack(1, [0], [ordinary], SceneMatrixInterpolation.PreviousKey)])
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var mixed = Matrix4x4.CreateTranslation(2, 1, 1);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f), new SceneAnimationLayer(1, 0, .5f)], 0,
            token);
        Assert.Equal(mixed, pose.LocalMatrices.Span[1]);
        Assert.Equal(SceneGrannySrtMath.ComposeWorld(mixed, Parent()), pose.WorldMatrices.Span[1]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 0), new SceneAnimationLayer(1, 0)], 0, token);
        Assert.Equal(ordinary * Parent(), pose.WorldMatrices.Span[1]);
        evaluator.EvaluateLayers(pose, [], 0, token);
        Assert.Equal(Matrix4x4.CreateTranslation(Vector3.One) * Parent(), pose.WorldMatrices.Span[1]);
    }

    /// <summary>Clip and controller clocks map once, while source knots still determine unclocked extent.</summary>
    [Fact]
    public void ClocksMapSourceOnceAndTypedExtentDoesNotDependOnOrdinaryKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, 4], [-2, 0, 0, 4, 0, 0]), null, cancellationToken: token);
        var trackClock = new SceneAnimationClock(1, -3, -2, 4, SceneAnimationCycle.Clamp);
        var clipClock = new SceneAnimationClock(2, 1, 0, 8, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("clocks", [], matrixTracks: [new SceneMatrixTrack(1, source, trackClock)],
            clock: clipClock);
        var evaluator = new ScenePoseEvaluator(Document([clip]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(0, trackClock.Map(clipClock.Map(1)));
        Assert.Equal(source.Sample(trackClock.Map(clipClock.Map(1)), token), pose.LocalMatrices.Span[1]);
        var window = SceneClockConversion.PlaybackWindow(new SceneAnimation("extent", [],
            matrixTracks: [new SceneMatrixTrack(1, source)]), token);
        Assert.Equal(4, window.Seconds);
        Assert.False(window.Repeats);
    }

    /// <summary>Retargeting preserves the complete source object, controller and evidence across repeated placements.</summary>
    [Fact]
    public void SceneCompositionSharesSourceWithoutBakingOrChangingTargetIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Position(Vector3.One);
        var clock = new SceneAnimationClock(1, 0, -1, 3, SceneAnimationCycle.Clamp);
        var policy = new SceneAnimationTrackSourcePolicy(17, evidence: "source priority");
        var track = new SceneMatrixTrack(1, source, clock, policy);
        var document = Document([new SceneAnimation("clip", [], matrixTracks: [track])]);
        var composed = ModelSceneComposer.Compose("placements", [
            new ModelScenePlacement("first", document, Matrix4x4.Identity),
            new ModelScenePlacement("second", document, Matrix4x4.CreateTranslation(10, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        foreach (var placement in composed.Placements)
        {
            var mapped = Assert.Single(composed.Document.Animations[placement.AnimationOffset].MatrixTracks);
            Assert.Equal(placement.NodeOffset + 1, mapped.NodeIndex);
            Assert.Same(source, mapped.GrannySrt);
            Assert.Same(clock, mapped.Clock);
            Assert.Same(policy, mapped.SourcePolicy);
            Assert.Empty(mapped.Times);
            Assert.Empty(mapped.Matrices);
        }

        Assert.Equal(1, track.NodeIndex);
    }

    /// <summary>Native policy bytes participate in workspace admission; ordinary matrix workspaces keep their prior cost.</summary>
    [Fact]
    public void NativeWorldFlagsAreBudgetedBeforeWorkspaceAllocation()
    {
        var token = TestContext.Current.CancellationToken;
        var native = new ScenePoseEvaluator(Document([
            new SceneAnimation("clip", [],
                matrixTracks: [new SceneMatrixTrack(1, Position(Vector3.One))])
        ]), token);
        var ordinary = new ScenePoseEvaluator(Document([
            new SceneAnimation("clip", [],
                matrixTracks:
                [new SceneMatrixTrack(1, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)])
        ]), token);
        var ordinaryBytes = ordinary.CreateWorkspace(0, token).BufferByteCount;
        var expected = ordinaryBytes + 2 * native.Document.Nodes.Count;
        Assert.Throws<InvalidOperationException>(() => native.CreateWorkspace(0, expected - 1, token));
        Assert.Equal(expected, native.CreateWorkspace(0, expected, token).BufferByteCount);
    }

    /// <summary>Malformed discriminator-only tracks fail validation and old matrix lowering refuses typed native arithmetic.</summary>
    [Fact]
    public void AdmissionRejectsMissingTypedPayloadAndUnqualifiedPolynomialLowering()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => new SceneMatrixTrack(0, (SceneGranny1SrtCurve)null!));
        Assert.Throws<InvalidDataException>(() => new SceneMatrixCurve(new SceneMatrixTrack(0, [0],
            [Matrix4x4.Identity], SceneMatrixInterpolation.Granny1Srt), token));
        var track = new SceneMatrixTrack(0, Position(Vector3.One));
        Assert.Throws<NotSupportedException>(() => SceneMatrixComponentConversion.Lower(track, 1, token));
        Assert.Throws<NotSupportedException>(() => SceneMatrixComponentConversion.LowerWindow(track, -1, 1, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            new SceneMatrixCurve(track, token).Sample(0, cancellation.Token));
    }

    /// <summary>
    ///     The generated streaming dump retains raw rows, bind and mapping instead of presenting empty matrix keys as
    ///     source.
    /// </summary>
    [Fact]
    public void DumpCarriesTheTypedSourceAndRawControlValues()
    {
        var token = TestContext.Current.CancellationToken;
        var rows = new[]
        {
            new SceneGrannyCurve(0, 3, [0], [1, .25f, 0]),
            new SceneGrannyCurve(0, 3, [0], [0, -2, 0]),
            new SceneGrannyCurve(0, 3, [0], [0, 0, 3])
        };
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(0, 4, [0], [0, 0, 0, -.8f]), rows, token);
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
        using (var session = new ModelDumpJsonSession(token))
        {
            session.WriteValue(writer, new SceneMatrixTrack(0, source));
        }

        using var json = JsonDocument.Parse(output.ToArray());
        Assert.Equal("Granny1Srt", json.RootElement.GetProperty("interpolation").GetString());
        Assert.Equal(0, json.RootElement.GetProperty("times").GetArrayLength());
        var payload = json.RootElement.GetProperty("grannySrt");
        Assert.Equal(-.8f, payload.GetProperty("rotation").GetProperty("controlPoints")[3].GetSingle());
        Assert.Equal(3, payload.GetProperty("scaleRows").GetArrayLength());
        Assert.Equal(-2, payload.GetProperty("scaleRows")[1].GetProperty("controlPoints")[1].GetSingle());
        Assert.True(payload.TryGetProperty("bindFrame", out _));
        Assert.True(payload.TryGetProperty("mapping", out _));
    }

    /// <summary>Creates a constant typed translation while retaining the qualified partial-channel identity behavior.</summary>
    /// <param name="value">The exact source position.</param>
    /// <returns>A raw source with no invented orientation or scale curves.</returns>
    private static SceneGranny1SrtCurve Position(Vector3 value)
    {
        return new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [value.X, value.Y, value.Z]), null,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Provides an affine parent whose Float32 product reduction differs from native binary64 accumulation.</summary>
    /// <returns>A finite singular parent, admitted without decomposition.</returns>
    private static Matrix4x4 Parent()
    {
        return new Matrix4x4(16777216, 0, 0, 0, 1, 1, 0, 0, -16777216, 0, 1, 0, 0, 0, 0, 1);
    }

    /// <summary>Builds a small hierarchy with a separate later target for partial-failure tests.</summary>
    /// <param name="clips">Exact matrix clips to retain unchanged.</param>
    /// <returns>A geometry-free document using the complete production pose pipeline.</returns>
    private static ModelDocument Document(IEnumerable<SceneAnimation> clips)
    {
        return new ModelDocument("fixture", "typed-granny-srt",
            [new SceneDefinition("scene", [0])], [
                new SceneNode("parent", Parent(), [1, 2]),
                new SceneNode("target", Matrix4x4.CreateTranslation(Vector3.One)),
                new SceneNode("later", Matrix4x4.Identity)
            ], [],
            animations: clips);
    }
}
