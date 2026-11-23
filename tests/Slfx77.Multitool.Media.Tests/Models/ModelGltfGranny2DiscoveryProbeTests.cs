// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

public sealed class ModelGltfGranny2DiscoveryProbeTests
{
    [Fact]
    public void AdjacentDiscoveryPointsRecheckTheRejectedVertexAndPassingPointsStillVisitAllGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        // Only the last of the six drawn vertices is bound to joint four.
        var fixture = Granny2WindowFixture.Prepare([255, 0, 0, 0, 255, 0, 0, 0, 0, 0, 0, 255], 1, token);
        var clips = fixture.Written.Animations.ToArray();
        var original = clips[0];
        var drift = new SceneTransformTrack(4, SceneTransformProperty.Translation,
            [0, .5f, 1], [0, 0, 0, .01f, 0, 0, 0, 0, 0]);
        clips[0] = new SceneAnimation(original.Name, [], transformTracks: original.TransformTracks.Append(drift),
            durationSeconds: original.DurationSeconds);
        var nodes = fixture.Written.Nodes.ToArray();
        nodes[4] = new SceneNode(nodes[4].Name, new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
            nodes[4].Children);
        var written = Granny2WindowFixture.Copy(fixture.Written, nodes, animations: clips);

        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, written, token);
        var candidate = new ModelGltfGranny2ClipMeasurements(evidence, written, fixture.Map, 1);
        Assert.Null(candidate.MeasureDiscoveryPoint(.5f, token));
        AssertVisits(evidence, 6, 6, 2);
        Assert.Null(candidate.MeasureDiscoveryPoint(.4f, token));
        AssertVisits(evidence, 7, 6, 2);

        var baseline = new ModelGltfGranny2StaticEvidence(fixture.Plan, written, token);
        var complete = baseline.MeasureWindow(written, fixture.Map, 1, 0, 0, token);
        Assert.Equal(complete, candidate.MeasureDiscoveryPoint(0, token));
        Assert.Equal(13L, Snapshot(evidence)["visitedVertices"]);

        // Ordinary subdivision and a replacement candidate both start in original traversal order.
        Assert.Null(candidate.Measure(.6f, .6f, 0, token));
        AssertVisits(evidence, 19, 6, 2);
        var replacement = new ModelGltfGranny2ClipMeasurements(evidence, written, fixture.Map, 1);
        Assert.Null(replacement.MeasureDiscoveryPoint(.4f, token));
        AssertVisits(evidence, 25, 6, 2);
    }

    [Fact]
    public void PrimitiveMappingAndTraversalPreserveEveryOriginalIndexOnce()
    {
        var hint = new ModelGltfGranny2DiscoveryProbe();
        hint.Remember((6, 1, 7), 2);
        Assert.Equal(1, hint.PrimitiveOrdinal(6, [2, 7, 9]));
        Assert.Equal(-1, hint.PrimitiveOrdinal(6, [2, 8, 9]));
        Assert.Equal(-1, hint.PrimitiveOrdinal(5, [2, 7, 9]));
        Assert.Equal(-1, hint.VertexIndex((6, 1, 8), 4));
        Assert.Equal(-1, hint.VertexIndex((6, 1, 7), 2));

        for (var preferred = -1; preferred < 5; preferred++)
        {
            var visited = Enumerable.Range(0, 5)
                .Select(index => ModelGltfGranny2DiscoveryProbe.VisitIndex(index, preferred)).ToArray();
            Assert.Equal(preferred < 0 ? 0 : preferred, visited[0]);
            Assert.Equal(Enumerable.Range(0, 5), visited.Order());
        }
    }

    private static void AssertVisits(ModelGltfGranny2StaticEvidence evidence, long visits, int node, int vertex)
    {
        var progress = Snapshot(evidence);
        Assert.Equal(visits, progress["visitedVertices"]);
        Assert.Equal(node, progress["node"]);
        Assert.Equal(0, progress["primitive"]);
        Assert.Equal(vertex, progress["vertex"]);
    }

    private static Dictionary<string, object?> Snapshot(ModelGltfGranny2StaticEvidence evidence)
    {
        var exception = new OperationCanceledException();
        evidence.Progress.Attach(exception);
        return Assert.IsType<Dictionary<string, object?>>(exception.Data[ModelGltfHierarchyProgress.DataKey]);
    }
}
