// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises actual factor-channel emission, immutable partition reuse and unchanged ordinary GLB values.</summary>
public sealed class ModelGltfGrannySrtChannelSharingTests
{
    /// <summary>Four emitted factor channels share one owned key sequence, so partition preparation visits it once.</summary>
    [Fact]
    public void FactorChannelsShareOnlyTimesAndAvoidRepeatedPartitionScans()
    {
        var token = TestContext.Current.CancellationToken;
        var (document, factors, tracks) = Prepare(token, true);
        Assert.Contains(factors.Children, static child => child.Rotation != Quaternion.Identity);
        Assert.Equal(4, tracks.Length);
        Assert.NotSame(factors.Times, tracks[0].Times);
        Assert.All(tracks, channel => Assert.Same(tracks[0].Times, channel.Times));
        Assert.Equal(factors.Times, tracks[0].Times);
        Assert.Equal(SceneTransformProperty.Rotation, tracks[0].Property);
        Assert.Equal(0, tracks[0].NodeIndex);
        Assert.Equal(SceneTransformProperty.Rotation, tracks[1].Property);
        Assert.Equal(SceneTransformProperty.Scale, tracks[2].Property);
        Assert.Equal(SceneTransformProperty.Translation, tracks[3].Property);
        Assert.All(tracks.Skip(1), channel => Assert.Equal(1, channel.NodeIndex));
        Assert.Equal(4,
            tracks.Select(static track => track.Values).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.Equal(factors.Parents[0].Translation.X, tracks[3].Values[0]);
        Assert.Equal(factors.Parents[^1].Translation.Z, tracks[3].Values[^1]);

        var independent = tracks.Select(static track => new SceneTransformTrack(track.NodeIndex, track.Property,
            track.Times, track.Values, track.Interpolation)).ToArray();
        var sharedVisits = 0;
        var copiedVisits = 0;
        var sharedPartition = ModelGltfGranny2AnimationPartition.Prepare(document.Animations[0], 1,
            count => sharedVisits += count, token);
        var copiedPartition = ModelGltfGranny2AnimationPartition.Prepare(
            new SceneAnimation("copied", [], transformTracks: independent, durationSeconds: 1), 1,
            count => copiedVisits += count, token);
        Assert.Equal(factors.Times.Count, sharedVisits);
        Assert.Equal(4 * factors.Times.Count, copiedVisits);
        Assert.Equal(copiedPartition.Windows(token), sharedPartition.Windows(token));
    }

    /// <summary>A single-TRS child retains an explicit reset while only its changing parent owns the complete key timeline.</summary>
    [Fact]
    public void IdentityChildCompactsWithoutLosingItsRestReset()
    {
        var token = TestContext.Current.CancellationToken;
        var (document, factors, tracks) = Prepare(token);
        Assert.True(factors.Times.Count > 1);
        Assert.Equal(4, tracks.Length);
        Assert.All(factors.Children, static child => Assert.Equal(Quaternion.Identity, child.Rotation));
        Assert.Equal(factors.Times[0], Assert.Single(tracks[0].Times));
        Assert.Equal(new float[] { 0, 0, 0, 1 }, tracks[0].Values);
        Assert.NotSame(tracks[0].Times, tracks[1].Times);
        Assert.NotSame(factors.Times, tracks[1].Times);
        Assert.Equal(factors.Times, tracks[1].Times);
        Assert.All(tracks.Skip(1), track => Assert.Same(tracks[1].Times, track.Times));

        var visits = 0;
        var partition = ModelGltfGranny2AnimationPartition.Prepare(document.Animations[0], 1,
            count => visits += count, token);
        var expanded = new SceneTransformTrack(0, SceneTransformProperty.Rotation, factors.Times,
            factors.Children.SelectMany(static child => new[]
                { child.Rotation.X, child.Rotation.Y, child.Rotation.Z, child.Rotation.W }).ToArray(),
            tracks[0].Interpolation);
        var priorPartition = ModelGltfGranny2AnimationPartition.Prepare(new SceneAnimation("expanded", [],
            transformTracks: new[] { expanded }.Concat(tracks.Skip(1)), durationSeconds: 1), 1, _ => { }, token);
        Assert.Equal(1 + factors.Times.Count, visits);
        Assert.Equal(priorPartition.Windows(token), partition.Windows(token));

        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var rest = pose.LocalMatrices.Span[0];
        Assert.NotEqual(Matrix4x4.Identity, rest);
        foreach (var seconds in new[] { 0, float.Epsilon, .25f, .5f, 1, 2 })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[0]);
        }

        evaluator.EvaluateRest(pose, token);
        Assert.Equal(rest, pose.LocalMatrices.Span[0]);
    }

    /// <summary>The actual GLB payload retains complete nonidentity keys and the compact child's explicit single-key reset.</summary>
    /// <param name="shear">Whether the native source requires a nonidentity child and the unchanged four-channel time owner.</param>
    /// <param name="keyCount">Native sample count, including a longer rotating fixture for measured file-size reduction.</param>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 65)]
    [InlineData(true, 2)]
    public void SharedTimeChannelsRetainSerializedValues(bool shear, int keyCount)
    {
        var token = TestContext.Current.CancellationToken;
        var (document, factors, tracks) = Prepare(token, shear, keyCount);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        var imported = SceneGlbImporter.Read(bytes, "shared-time-readback", cancellationToken: token);
        var clip = Assert.Single(imported.Animations);

        Assert.Empty(clip.MatrixTracks);
        Assert.Equal(tracks.Length, clip.TransformTracks.Count);
        foreach (var expected in tracks)
        {
            var actual = Assert.Single(clip.TransformTracks, track =>
                track.NodeIndex == expected.NodeIndex && track.Property == expected.Property);
            Assert.Equal(expected.Interpolation, actual.Interpolation);
            Assert.Equal(expected.Times.Select(BitConverter.SingleToInt32Bits),
                actual.Times.Select(BitConverter.SingleToInt32Bits));
            Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits),
                actual.Values.Select(BitConverter.SingleToInt32Bits));
        }

        var child = Assert.Single(clip.TransformTracks, static track => track.NodeIndex == 0);
        Assert.Equal(shear ? factors.Times.Count : 1, child.Times.Count);
        Assert.All(clip.TransformTracks.Where(static track => track.NodeIndex == 1),
            track => Assert.Equal(factors.Times.Count, track.Times.Count));
        Assert.Equal(document.Nodes[0].LocalTransform, imported.Nodes[0].LocalTransform);
        Assert.Equal(1f, clip.DurationSeconds);
        if (!shear)
        {
            var expandedRotation = new SceneTransformTrack(tracks[0].NodeIndex, tracks[0].Property, factors.Times,
                factors.Children.SelectMany(static value => new[]
                    { value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W }).ToArray(),
                tracks[0].Interpolation);
            var originalClip = document.Animations[0];
            var expandedDocument = new ModelDocument(document.SourceFormat, document.Name, document.Scenes,
                document.Nodes, document.Meshes,
                animations:
                [
                    new SceneAnimation(originalClip.Name, [], originalClip.ExtrasJson,
                        new[] { expandedRotation }.Concat(tracks.Skip(1)),
                        durationSeconds: originalClip.DurationSeconds)
                ]);
            var expandedBytes = GltfExporter.Encode(
                SceneGltfBuilder.Build(expandedDocument, GltfExportIntent.Interchange, token), token);
            TestContext.Current.TestOutputHelper!.WriteLine(
                $"Identity child with {factors.Times.Count} keys: compact GLB {bytes.Length} bytes; expanded GLB {expandedBytes.Length} bytes; saved {expandedBytes.Length - bytes.Length} bytes.");
            // At two keys, differing accessor reuse can cost more than the removed payload. The longer
            // fixture must demonstrate an actual file reduction, rather than inferred vector savings.
            if (keyCount > 2)
            {
                Assert.True(bytes.Length < expandedBytes.Length,
                    $"Compacting {factors.Times.Count} identity keys must reduce the encoded GLB: {bytes.Length} versus {expandedBytes.Length} bytes.");
            }

            var expandedClip = Assert.Single(SceneGlbImporter
                .Read(expandedBytes, "expanded-readback", cancellationToken: token).Animations);
            Assert.Equal(factors.Times.Count,
                Assert.Single(expandedClip.TransformTracks, static track => track.NodeIndex == 0).Times.Count);
            var graph = ModelRoot.ParseGLB(bytes);
            var animation = Assert.Single(graph.LogicalAnimations);
            foreach (var seconds in new[] { 0, float.Epsilon, .25f, .5f, 1, 2 })
            {
                Assert.Equal(Matrix4x4.Identity, graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Matrix);
            }

            Assert.NotEqual(Matrix4x4.Identity, graph.LogicalNodes[0].LocalMatrix);
        }
    }

    /// <summary>Creates real Granny factor channels with varying translation and a visible triangle for standard GLB readback.</summary>
    /// <param name="token">Cancels native preparation and factor-channel extraction.</param>
    /// <param name="shear">Preserves native shear so the candidate must keep its nonidentity child factor.</param>
    /// <param name="keyCount">Number of retained native samples; larger fixtures include changing parent rotation.</param>
    /// <returns>The written helper topology, retained factor values and emitted ordinary channels.</returns>
    private static (ModelDocument Document, ModelGltfAnimatedAffineResult Factors, SceneTransformTrack[] Tracks)
        Prepare(CancellationToken token, bool shear = false, int keyCount = 2)
    {
        var scaleShear = Matrix4x4.Identity;
        scaleShear.M12 = .25f;
        var bind = new SceneGrannySrt(Vector3.Zero, Quaternion.Identity, shear ? scaleShear : Matrix4x4.Identity);
        SceneGrannyCurve[]? scaleRows = shear
            ?
            [
                new SceneGrannyCurve(0, 3, [0], [1, .25f, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
            ]
            : null;
        var rotation = keyCount > 2
            ? new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, .6f, .8f])
            : null;
        var raw = new SceneGranny2SrtCurve(bind,
            new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 3, 4, 5]), rotation, scaleRows,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = new ModelDocument("granny2", "shared times", [new SceneDefinition("scene", [0])],
            [new SceneNode("original", scaleShear * Matrix4x4.CreateTranslation(1, 2, 3))], [],
            animations:
            [
                new SceneAnimation("motion", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1)
            ]);
        var limitations = new List<string>();
        var plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(), limitations,
            token);
        Assert.Empty(limitations);
        if (keyCount > 2)
        {
            plan = ModelGltfGrannySrtAnimation.Refine(plan, source, 0,
                Enumerable.Range(1, keyCount - 2).Select(index => (float)index / (keyCount - 1)).ToArray(), token);
        }

        var factors = Assert.Single(plan.Tracks).Factors;
        var tracks = ModelGltfGrannySrtAnimation.Channels(source, 0, plan, [], token).ToArray();
        var recipe = plan.Recipes[0];
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ], [0, 1, 2]);
        var document = new ModelDocument("fixture", "shared times", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("original", recipe.Child, meshIndex: 0),
                new SceneNode("helper", recipe.Parent, [0])
            ], [new SceneMesh("mesh", [primitive])],
            animations: [new SceneAnimation("motion", [], transformTracks: tracks, durationSeconds: 1)]);
        return (document, factors, tracks);
    }
}
