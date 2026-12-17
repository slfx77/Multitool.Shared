// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained Granny 2 frames through production pose banks, layers and composition.</summary>
public sealed class SceneGranny2PoseIntegrationTests
{
    /// <summary>Root and parent world dispatch use original presence bits rather than the public local composite.</summary>
    /// <param name="precision">The retained native arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RestWorldDispatchRetainsFlagsAtRootsAndUnderParents(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var absent = new SceneGranny2Frame(Rest(), SceneGranny2TransformComponents.None, precision);
        var translated = new SceneGranny2Frame(Rest(), SceneGranny2TransformComponents.Translation, precision);
        var parent = new Matrix4x4(2, 0, 0, 0, 0, 3, 0, 0, 0, 0, 4, 0, 10, 20, 30, 1);
        var document = new ModelDocument("fixture", "granny2-rest", [new SceneDefinition("scene", [0, 2])],
        [
            new SceneNode("root", absent, [1]), new SceneNode("child", translated),
            new SceneNode("parent", parent, [3, 4]), new SceneNode("copy", absent),
            new SceneNode("translated", translated)
        ], []);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);

        // LcpNativeLocalMatrix01's synthetic T=(2,3,5), Q=(0,0,.5,.75) has this public composite.
        var local = new Matrix4x4(.5f, .75f, 0, 0, -.75f, .5f, 0, 0, 0, 0, 1, 0, 2, 3, 5, 1);
        Assert.Equal(local, pose.LocalMatrices.Span[0]);
        Assert.Equal(local, pose.LocalMatrices.Span[1]);
        Assert.Equal(Matrix4x4.Identity, pose.WorldMatrices.Span[0]);
        Assert.Equal(Matrix4x4.CreateTranslation(2, 3, 5), pose.WorldMatrices.Span[1]);
        Assert.Equal(parent, pose.WorldMatrices.Span[3]);
        Assert.Equal(new Matrix4x4(2, 0, 0, 0, 0, 3, 0, 0, 0, 0, 4, 0, 14, 29, 50, 1),
            pose.WorldMatrices.Span[4]);
    }

    /// <summary>Both banks restore rest for omitted tracks while a present empty track supplies identity.</summary>
    [Fact]
    public void ClipSwitchesAndRestResetDoNotRetainPreviousSampledFrames()
    {
        var token = TestContext.Current.CancellationToken;
        var empty = new SceneGranny2SrtCurve(Rest(), null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var document = Document([
            new SceneAnimation("animated", [], matrixTracks: [new SceneMatrixTrack(1, Position(7, 8, 9))]),
            new SceneAnimation("present empty", [], matrixTracks: [new SceneMatrixTrack(1, empty)]),
            new SceneAnimation("omitted", [], clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
        ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var repeat = 0; repeat < 2; repeat++)
        {
            evaluator.EvaluateClip(pose, 0, 0, token);
            Assert.Equal(Matrix4x4.CreateTranslation(7, 8, 9), pose.LocalMatrices.Span[1]);
            Assert.Equal(Matrix4x4.CreateTranslation(17, 8, 9), pose.WorldMatrices.Span[1]);
            evaluator.EvaluateClip(pose, 1, 0, token);
            Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[1]);
            Assert.Equal(Matrix4x4.CreateTranslation(10, 0, 0), pose.WorldMatrices.Span[1]);
            evaluator.EvaluateClip(pose, 2, 0, token);
            Assert.Equal(document.Nodes[1].LocalTransform, pose.LocalMatrices.Span[1]);
            Assert.Equal(Matrix4x4.CreateTranslation(12, 3, 5), pose.WorldMatrices.Span[1]);
            evaluator.EvaluateClip(pose, 0, 0, token);
            evaluator.EvaluateRest(pose, token);
            Assert.Equal(document.Nodes[1].LocalTransform, pose.LocalMatrices.Span[1]);
            Assert.Equal(Matrix4x4.CreateTranslation(12, 3, 5), pose.WorldMatrices.Span[1]);
            Assert.Null(pose.ClipIndex);
        }
    }

    /// <summary>A later source-domain failure and cancellation preserve every previously published matrix and version.</summary>
    [Fact]
    public void FailedEvaluationDoesNotPublishPartiallyUpdatedFrames()
    {
        var token = TestContext.Current.CancellationToken;
        var bounded = new SceneGranny2SrtCurve(Rest(), new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]),
            null, null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var evaluator = new ScenePoseEvaluator(Document([
            new SceneAnimation("good", [], matrixTracks: [new SceneMatrixTrack(1, Position(7, 8, 9))]),
            new SceneAnimation("late failure", [], matrixTracks:
                [new SceneMatrixTrack(1, Position(90, 80, 70)), new SceneMatrixTrack(2, bounded)])
        ]), token);
        var pose = evaluator.CreateWorkspace(0, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        for (var repeat = 0; repeat < 2; repeat++)
        {
            evaluator.EvaluateClip(pose, 0, 0, token);
            var local = pose.LocalMatrices.ToArray();
            var world = pose.WorldMatrices.ToArray();
            var version = pose.Version;
            Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.EvaluateClip(pose, 1, 2, token));
            Assert.Equal(version, pose.Version);
            Assert.Equal(local, pose.LocalMatrices.ToArray());
            Assert.Equal(world, pose.WorldMatrices.ToArray());
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 0, canceled.Token));
            Assert.Equal(version, pose.Version);
            Assert.Equal(local, pose.LocalMatrices.ToArray());
            Assert.Equal(world, pose.WorldMatrices.ToArray());
            Assert.Equal(0, pose.ClipIndex);
            evaluator.EvaluateRest(pose, token);
            Assert.Equal(Matrix4x4.CreateTranslation(12, 3, 5), pose.WorldMatrices.Span[1]);
        }
    }

    /// <summary>A full layer agrees with direct sampling; partial or repeated positive contributions cannot publish.</summary>
    [Fact]
    public void LayersRetainNativeFramesAndRejectUnqualifiedBlending()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document([
            new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(1, Position(7, 8, 9))])
        ]), token);
        var pose = evaluator.CreateWorkspace(0, long.MaxValue, token, 2);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var local = pose.LocalMatrices.ToArray();
        var world = pose.WorldMatrices.ToArray();
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(0, 0, 0)], 0, token);
        Assert.True(pose.IsLayeredPose);
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        var version = pose.Version;
        Assert.Throws<NotSupportedException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 0, token));
        Assert.Equal(version, pose.Version);
        Assert.Throws<NotSupportedException>(() =>
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(0, 0)], 0, token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(local, pose.LocalMatrices.ToArray());
        Assert.Equal(world, pose.WorldMatrices.ToArray());
        evaluator.EvaluateLayers(pose, [], 0, token);
        Assert.Equal(Matrix4x4.CreateTranslation(12, 3, 5), pose.WorldMatrices.Span[1]);
    }

    /// <summary>Typed source and typed rest ownership must agree before workspace evaluation begins.</summary>
    /// <param name="typedRest">Whether only the rest node carries a Granny 2 frame.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MatrixTracksCannotCrossTheTypedRestBoundary(bool typedRest)
    {
        var token = TestContext.Current.CancellationToken;
        var node = typedRest
            ? new SceneNode("target", new SceneGranny2Frame(Rest(), SceneGranny2TransformComponents.Translation,
                SceneGranny2Precision.Pc24))
            : new SceneNode("target", Matrix4x4.Identity);
        var track = typedRest
            ? new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)
            : new SceneMatrixTrack(0, Position(7, 8, 9));
        var document = new ModelDocument("fixture", "mismatch", [new SceneDefinition("scene", [0])], [node], [],
            animations: [new SceneAnimation("clip", [], matrixTracks: [track])]);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));
    }

    /// <summary>Repeated placements retain raw frame/source identity and remap channels without baking controls.</summary>
    [Fact]
    public void CompositionRetainsOriginalFramesSourcesClocksAndEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Position(7, 8, 9);
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var policy = new SceneAnimationTrackSourcePolicy(17, evidence: "retained source");
        var track = new SceneMatrixTrack(1, source, clock, policy);
        var document = Document([new SceneAnimation("clip", [], matrixTracks: [track])]);
        var composed = ModelSceneComposer.Compose("placements", [
            new ModelScenePlacement("first", document, Matrix4x4.Identity),
            new ModelScenePlacement("second", document, Matrix4x4.CreateTranslation(10, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        var evaluator = new ScenePoseEvaluator(composed.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var index = 0; index < composed.Placements.Count; index++)
        {
            var placement = composed.Placements[index];
            var mapped = Assert.Single(composed.Document.Animations[placement.AnimationOffset].MatrixTracks);
            Assert.Equal(placement.NodeOffset + 1, mapped.NodeIndex);
            Assert.Equal(document.Nodes[1].Granny2Transform,
                composed.Document.Nodes[mapped.NodeIndex].Granny2Transform);
            Assert.Same(source, mapped.Granny2Srt);
            Assert.Same(clock, mapped.Clock);
            Assert.Same(policy, mapped.SourcePolicy);
            Assert.Equal(SceneMatrixInterpolation.Granny2Srt, mapped.Interpolation);
            Assert.Empty(mapped.Times);
            Assert.Empty(mapped.Matrices);
            evaluator.EvaluateClip(pose, placement.AnimationOffset, 0, token);
            Assert.Equal(Matrix4x4.CreateTranslation(17 + index * 10, 8, 9), pose.WorldMatrices.Span[mapped.NodeIndex]);
        }

        Assert.Equal(1, track.NodeIndex);
    }

    /// <summary>Workspace admission counts both complete nullable-frame banks, including slots for ordinary nodes.</summary>
    [Fact]
    public void ResidentBudgetIncludesTwoNullableFrameArrays()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document([]);
        var ordinary = new ModelDocument("fixture", "ordinary", document.Scenes,
            document.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform, node.Children)), []);
        var typedEvaluator = new ScenePoseEvaluator(document, token);
        var ordinaryEvaluator = new ScenePoseEvaluator(ordinary, token);
        var baseline = ordinaryEvaluator.CreateWorkspace(0, token).BufferByteCount;
        var expected = baseline + 2L * document.Nodes.Count * Unsafe.SizeOf<SceneGranny2Frame?>();
        Assert.Throws<InvalidOperationException>(() => typedEvaluator.CreateWorkspace(0, expected - 1, token));
        Assert.Equal(expected, typedEvaluator.CreateWorkspace(0, expected, token).BufferByteCount);
    }

    /// <summary>Ordinary JSON omits absent native payloads while a typed dump retains original controls and precision.</summary>
    [Fact]
    public void DumpsPreserveTypedSourcesWithoutAddingNullFieldsToOrdinaryPayloads()
    {
        using var ordinaryNode = Dump(new SceneNode("ordinary", Matrix4x4.Identity));
        using var ordinaryTrack =
            Dump(new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey));
        Assert.False(ordinaryNode.RootElement.TryGetProperty("granny2Transform", out _));
        Assert.False(ordinaryTrack.RootElement.TryGetProperty("granny2Srt", out _));
        using var typed = Dump(new SceneMatrixTrack(1, Position(7, 8, 9)));
        var source = typed.RootElement.GetProperty("granny2Srt");
        Assert.Equal("Granny2Srt", typed.RootElement.GetProperty("interpolation").GetString());
        Assert.Equal(7, source.GetProperty("translation").GetProperty("controlPoints")[0].GetSingle());
        Assert.Equal("Pc53", source.GetProperty("bindingPrecision").GetString());
        Assert.Equal("Pc24", source.GetProperty("samplingPrecision").GetString());
        Assert.True(source.TryGetProperty("bindFrame", out _));
    }

    /// <summary>Supplies the independently captured nonunit synthetic rest components.</summary>
    /// <returns>A complete original SRT with deliberately nonidentity ignored fields.</returns>
    private static SceneGrannySrt Rest()
    {
        return new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(0, 0, .5f, .75f),
            Matrix4x4.CreateScale(2, 3, 4));
    }

    /// <summary>Creates a translation-only native track with independently declared binding and sampling precision.</summary>
    /// <param name="x">The source x coordinate.</param>
    /// <param name="y">The source y coordinate.</param>
    /// <param name="z">The source z coordinate.</param>
    /// <returns>An immutable singleton source valid at any finite time.</returns>
    private static SceneGranny2SrtCurve Position(float x, float y, float z)
    {
        return new SceneGranny2SrtCurve(Rest(),
            new SceneGrannyCurve(0, 3, [0], [x, y, z]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a parent and two typed siblings, allowing late failure after an earlier frame was written.</summary>
    /// <param name="clips">The exact source clips.</param>
    /// <returns>A geometry-free scene exercising the production pose pipeline.</returns>
    private static ModelDocument Document(IEnumerable<SceneAnimation> clips)
    {
        var rest = new SceneGranny2Frame(Rest(), SceneGranny2TransformComponents.Translation,
            SceneGranny2Precision.Pc24);
        return new ModelDocument("fixture", "granny2-pose", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("parent", Matrix4x4.CreateTranslation(10, 0, 0), [1, 2]),
            new SceneNode("target", rest), new SceneNode("later", rest)
        ], [], animations: clips);
    }

    /// <summary>Writes the same generated streaming JSON contract used by model inspection.</summary>
    /// <typeparam name="T">The concrete generated source type used to select JSON metadata.</typeparam>
    /// <param name="value">The exact public model payload.</param>
    /// <returns>A caller-owned parsed dump.</returns>
    private static JsonDocument Dump<T>(T value)
    {
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
        using (var session = new ModelDumpJsonSession(TestContext.Current.CancellationToken))
        {
            session.WriteValue(writer, value);
        }

        return JsonDocument.Parse(output.ToArray());
    }
}
