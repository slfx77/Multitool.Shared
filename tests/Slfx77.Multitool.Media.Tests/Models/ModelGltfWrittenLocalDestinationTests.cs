// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks destination-only local bounds against paired evidence and encoded GLB playback.</summary>
public sealed class ModelGltfWrittenLocalDestinationTests
{
    /// <summary>Small stored-time domains enclose every encoded pose without retaining a continuous interpolation floor.</summary>
    /// <param name="first">First playback time, including subnormal and ordinary domains.</param>
    /// <param name="count">Number of representable times, including the first interval above the enumeration cap.</param>
    [Theory]
    [InlineData(0f, 5)]
    [InlineData(0f, 8)]
    [InlineData(0f, 9)]
    [InlineData(.5f, 5)]
    [InlineData(.5f, 8)]
    [InlineData(.5f, 9)]
    public void CompleteStoredTimeDomainContainsEncodedInteriorPoses(float first, int count)
    {
        var token = TestContext.Current.CancellationToken;
        var times = new float[count];
        times[0] = first;
        for (var index = 1; index < count; index++)
        {
            times[index] = MathF.BitIncrement(times[index - 1]);
        }

        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .9f);
        var node = new SceneNode("written", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        SceneTransformTrack[] tracks =
        [
            new(0, SceneTransformProperty.Rotation, [0, 1],
                [0, 0, 0, 1, rotation.X, rotation.Y, rotation.Z, rotation.W])
        ];
        var document = new ModelDocument("fixture", "stored times", [new SceneDefinition("scene", [0])],
            [node], [], animations: [new SceneAnimation("rotation", [], transformTracks: tracks, durationSeconds: 1)]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var encoded = ModelRoot.ReadGLB(stream);
        var range = ModelGltfHierarchyTrsLocals.EncloseDestination(node, tracks, first, times[^1], token);
        var points = times
            .Select(time => ModelGltfHierarchyTrsLocals.EncloseDestination(node, tracks, time, time, token)).ToArray();
        for (var lane = 0; lane < 16; lane++)
        {
            foreach (var time in times)
            {
                var actual = encoded.LogicalNodes[0].GetLocalTransform(encoded.LogicalAnimations[0], time).Matrix;
                Assert.InRange(actual[lane / 4, lane % 4], range.Components[lane].Low, range.Components[lane].High);
            }

            if (count <= 8)
            {
                Assert.Equal(points.Min(point => point.Components[lane].Low), range.Components[lane].Low);
                Assert.Equal(points.Max(point => point.Components[lane].High), range.Components[lane].High);
            }
        }
    }

    /// <summary>Removing unused source comparisons preserves every destination lane and actual keyed playback.</summary>
    /// <param name="interpolation">The emitted held or continuous interpolation policy.</param>
    /// <param name="angle">Rotation separation exercising weighted and sine interpolation branches.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear, .01f)]
    [InlineData(SceneInterpolation.Linear, .9f)]
    [InlineData(SceneInterpolation.Step, .9f)]
    public void DestinationMatchesPairedBoundsAndEncodedPlayback(SceneInterpolation interpolation, float angle)
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(4096.125f, -8192.5f, float.Epsilon),
            Quaternion.Identity, new Vector3(-1.25f, .75f, 1.5f));
        var node = new SceneNode("written", rest);
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .1f) * 1.000025f;
        var last = -Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle + .1f) * 1.000025f;
        SceneTransformTrack[] tracks =
        [
            new(0, SceneTransformProperty.Rotation, [.125f, .875f],
                [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W], interpolation),
            new(0, SceneTransformProperty.Translation, [.25f, .75f],
                [4096.125f, -8192.5f, float.Epsilon, 4097.5f, -8193.125f, -float.Epsilon], interpolation),
            new(0, SceneTransformProperty.Scale, [.125f, .5f, .875f],
                [-1.25f, .75f, 1.5f, -1.5f, .9f, 1.25f, -1.1f, .7f, 1.75f], interpolation)
        ];
        var clip = new SceneAnimation("written", [], transformTracks: tracks, durationSeconds: 1);
        var document = new ModelDocument("fixture", "destination local", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var encoded = ModelRoot.ReadGLB(stream);
        (float First, float Last)[] windows =
        [
            (0, 1), (.125f, .875f), (.5f, .5f), (.5f, MathF.BitIncrement(.5f)),
            (MathF.BitDecrement(.5f), .5f), (.25f, .75f), (0, .1f), (.9f, 1)
        ];
        foreach (var window in windows)
        {
            var paired = ModelGltfHierarchyTrsLocals.Enclose(node, tracks, tracks, null,
                window.First, window.Last, token).DestinationFactors[0];
            var destination = ModelGltfHierarchyTrsLocals.EncloseDestination(node, tracks,
                window.First, window.Last, token);
            Assert.Equal(paired.Components, destination.Components);
            for (var sample = 0; sample <= 16; sample++)
            {
                var time = (float)(window.First + ((double)window.Last - window.First) * sample / 16);
                var actual = encoded.LogicalNodes[0].GetLocalTransform(encoded.LogicalAnimations[0], time).Matrix;
                for (var lane = 0; lane < 16; lane++)
                {
                    Assert.InRange(actual[lane / 4, lane % 4],
                        destination.Components[lane].Low, destination.Components[lane].High);
                }
            }
        }
    }

    /// <summary>The omitted optional source work cannot bypass the original finite-domain or cancellation checks.</summary>
    [Fact]
    public void DestinationRetainsFiniteAdmissionAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("overflow", new SceneTrs(Vector3.Zero, new Quaternion(0, 0, 1, 1),
            new Vector3(float.MaxValue, 1, 1)));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfHierarchyTrsLocals.Enclose(node, [], [], null, 0, 0, token));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfHierarchyTrsLocals.EncloseDestination(node, [], 0, 0, token));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfHierarchyTrsLocals.EncloseDestination(node, [], 0, 0, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }
}
