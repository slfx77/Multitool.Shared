// SPDX-License-Identifier: 0BSD

using System.Numerics;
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
        var (document, factors, tracks) = Prepare(token);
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
        Assert.Equal(4, tracks.Select(static track => track.Values).Distinct(ReferenceEqualityComparer.Instance).Count());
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

    /// <summary>The actual ordinary GLB writer preserves the same independent properties, key values and time bits.</summary>
    [Fact]
    public void SharedTimeChannelsRetainSerializedValues()
    {
        var token = TestContext.Current.CancellationToken;
        var (document, _, tracks) = Prepare(token);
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
            Assert.Equal(expected.Times.Select(BitConverter.SingleToInt32Bits), actual.Times.Select(BitConverter.SingleToInt32Bits));
            Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits), actual.Values.Select(BitConverter.SingleToInt32Bits));
        }
    }

    /// <summary>Creates real Granny factor channels with varying translation and a visible triangle for standard GLB readback.</summary>
    /// <param name="token">Cancels native preparation and factor-channel extraction.</param>
    /// <returns>The written helper topology, retained factor values and emitted ordinary channels.</returns>
    private static (ModelDocument Document, ModelGltfAnimatedAffineResult Factors, SceneTransformTrack[] Tracks)
        Prepare(CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 3, 4, 5]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var source = new ModelDocument("granny2", "shared times", [new SceneDefinition("scene", [0])],
            [new SceneNode("original", Matrix4x4.CreateTranslation(1, 2, 3))], [],
            animations: [new SceneAnimation("motion", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1)]);
        var limitations = new List<string>();
        var plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(), limitations, token);
        Assert.Empty(limitations);
        var factors = Assert.Single(plan.Tracks).Factors;
        var tracks = ModelGltfGrannySrtAnimation.Channels(source, 0, plan, [], token).ToArray();
        var primitive = new ScenePrimitive("triangle",
            [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2]);
        var document = new ModelDocument("fixture", "shared times", [new SceneDefinition("scene", [1])],
            [new SceneNode("original", factors.Children[0], meshIndex: 0),
                new SceneNode("helper", factors.Parents[0], [0])], [new SceneMesh("mesh", [primitive])],
            animations: [new SceneAnimation("motion", [], transformTracks: tracks, durationSeconds: 1)]);
        return (document, factors, tracks);
    }
}
